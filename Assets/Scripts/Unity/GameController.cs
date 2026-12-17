using System.Collections.Generic;
using CarMatch.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace CarMatch.UnityView
{
    /// <summary>
    /// Self-contained game bootstrapper & controller. Loads JSON levels from Resources/Levels,
    /// renders the board, walls, cars, 7-slot reserve tray, and HUD without manual scene wiring.
    /// </summary>
    public class GameController : MonoBehaviour
    {
        private const float CellSize = 1.15f;
        private const float TraySlotSpacing = 0.92f;
        private const float TrayCarScale = 0.68f;

        private readonly List<LevelData> _levels = new List<LevelData>();
        private int _currentLevelIndex;
        private PuzzleState _state;

        private Transform _boardRoot;
        private Transform _trayRoot;
        private readonly Dictionary<int, CarView> _boardCars = new Dictionary<int, CarView>();
        private readonly List<CarView> _trayCars = new List<CarView>();
        private readonly List<Vector3> _traySlotPositions = new List<Vector3>();
        private float _roadCenterZ;
        private int _inFlightCount;

        private Camera _cam;
        private Text _titleText;
        private Text _hintText;
        private Text _trayText;
        private GameObject _resultPanel;
        private Text _resultTitle;
        private Text _resultSub;
        private Button _retryBtn;
        private Button _nextBtn;
        private readonly List<Button> _levelButtons = new List<Button>();
        private int _moves;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (FindFirstObjectByType<GameController>() != null) return;
            var go = new GameObject("CarMatch_GameController");
            go.AddComponent<GameController>();
        }

        private void Start()
        {
            ProceduralAudio.EnsureInitialized();
            SetupCameraAndLight();
            SetupUI();
            LoadAllLevels();
            if (_levels.Count > 0)
                LoadLevel(0);
        }

        private void Update()
        {
            if (_state == null || _state.Outcome != GameOutcome.Playing) return;
            if (IsPointerOverUI()) return;

            if (TryGetPointerDown(out Vector2 screenPos))
            {
                Ray ray = _cam.ScreenPointToRay(screenPos);
                if (Physics.Raycast(ray, out RaycastHit hit, 100f))
                {
                    var carView = hit.collider.GetComponentInParent<CarView>();
                    if (carView != null && !carView.IsBusy && _boardCars.ContainsKey(carView.CarId))
                    {
                        HandleCarTapped(carView);
                    }
                }
            }
        }

        private void HandleCarTapped(CarView carView)
        {
            var res = _state.TryPickCar(carView.CarId);
            if (!res.Accepted)
            {
                ProceduralAudio.PlayBlocked();
                carView.PlayBlockedFeedback();
                return;
            }

            ProceduralAudio.PlayTap();
            _moves++;
            UpdateTrayHUD();
            _boardCars.Remove(carView.CarId);

            // Refresh mystery reveals and front-of-lane unlock state on remaining board cars
            foreach (var c in _state.Cars)
            {
                if (_boardCars.TryGetValue(c.Id, out var view))
                {
                    view.SetRevealed(c.IsRevealed);
                    view.SetLocked(!_state.CanCarExit(c.Id, out _));
                }
            }

            // Insert into visual tray list at the same grouped index
            int insertIdx = Mathf.Clamp(res.InsertedTrayIndex, 0, _trayCars.Count);
            _trayCars.Insert(insertIdx, carView);

            // Reposition existing tray cars (clamped so fast taps before match-3 clears never exceed 7 slots)
            for (int i = 0; i < _trayCars.Count; i++)
            {
                if (_trayCars[i] == carView || _trayCars[i].IsBusy) continue;
                int slotIdx = Mathf.Min(i, _traySlotPositions.Count - 1);
                _trayCars[i].MoveInTray(_traySlotPositions[slotIdx]);
            }

            // Drive along exit road (3-segment grounded path) into target tray slot
            Vector3 targetTrayPos = _traySlotPositions[Mathf.Min(insertIdx, _traySlotPositions.Count - 1)];

            _inFlightCount++;
            GameOutcome outcomeAfterMove = res.Outcome;

            carView.DriveToTray(_roadCenterZ, targetTrayPos, TrayCarScale, () =>
            {
                _inFlightCount--;
                bool clearedAny = false;
                while (TryClearArrivedTrios())
                    clearedAny = true;

                if (clearedAny)
                {
                    UpdateTrayHUD();
                    // Shift remaining arrived tray cars left
                    for (int i = 0; i < _trayCars.Count; i++)
                    {
                        if (!_trayCars[i].IsBusy)
                        {
                            int slotIdx = Mathf.Min(i, _traySlotPositions.Count - 1);
                            _trayCars[i].MoveInTray(_traySlotPositions[slotIdx]);
                        }
                    }
                }

                if (_inFlightCount == 0 && outcomeAfterMove != GameOutcome.Playing)
                {
                    ShowOutcome(outcomeAfterMove);
                }
            });
        }

        private bool TryClearArrivedTrios()
        {
            var counts = new Dictionary<CarColor, List<CarView>>();
            foreach (var v in _trayCars)
            {
                if (v.IsBusy) continue;
                if (!counts.TryGetValue(v.CarColor, out var list))
                {
                    list = new List<CarView>(3);
                    counts[v.CarColor] = list;
                }
                list.Add(v);
                if (list.Count == 3)
                {
                    ProceduralAudio.PlayMatch();
                    Vector3 mergeCenter = list[1].transform.position;
                    for (int k = 0; k < 3; k++)
                    {
                        _trayCars.Remove(list[k]);
                        list[k].MergeAndVanish(mergeCenter, k == 1);
                    }
                    return true;
                }
            }
            return false;
        }

        private void UpdateTrayHUD()
        {
            if (_trayText == null || _state == null) return;
            int count = _state.Tray.Count;
            int cap = _state.TrayCapacity;
            _trayText.text = $"Tray: {count}/{cap}";
            _trayText.color = count >= cap - 1
                ? new Color(0.96f, 0.35f, 0.30f)
                : (count >= cap - 2 ? new Color(0.98f, 0.78f, 0.24f) : Color.white);
        }

        private void ShowOutcome(GameOutcome outcome)
        {
            _resultPanel.SetActive(true);
            bool showNext = outcome == GameOutcome.Won && _currentLevelIndex + 1 < _levels.Count;
            _nextBtn.gameObject.SetActive(showNext);
            _retryBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(showNext ? -72f : 0f, -50f);

            if (outcome == GameOutcome.Won)
            {
                ProceduralAudio.PlayWin();
                _resultTitle.text = "LEVEL COMPLETE!";
                _resultTitle.color = new Color(0.20f, 0.82f, 0.44f);
                _resultSub.text = $"Cleared in {_moves} moves.";
            }
            else
            {
                ProceduralAudio.PlayLose();
                _resultTitle.text = outcome == GameOutcome.LostDeadlock ? "NO MOVES LEFT!" : "TRAY FULL!";
                _resultTitle.color = new Color(0.92f, 0.28f, 0.28f);
                _resultSub.text = outcome == GameOutcome.LostDeadlock
                    ? "All remaining cars are blocked."
                    : "7-slot tray jammed without a match-3.";
            }
        }

        private void LoadAllLevels()
        {
            _levels.Clear();
            var assets = Resources.LoadAll<TextAsset>("Levels");
            System.Array.Sort(assets, (a, b) => string.CompareOrdinal(a.name, b.name));
            foreach (var ta in assets)
            {
                var data = JsonUtility.FromJson<LevelData>(ta.text);
                if (data != null) _levels.Add(data);
            }

            // Build level selector buttons
            if (_levelButtons.Count == 0 && _levels.Count > 0)
            {
                var bar = GameObject.Find("LevelBar").transform;
                for (int i = 0; i < _levels.Count; i++)
                {
                    int idx = i;
                    var btn = CreateUIButton(bar, $"{_levels[i].levelId}", new Vector2(42, 34), new Color(0.22f, 0.26f, 0.34f));
                    btn.onClick.AddListener(() => LoadLevel(idx));
                    _levelButtons.Add(btn);
                }
            }
        }

        public void LoadLevel(int index)
        {
            if (index < 0 || index >= _levels.Count) return;
            _currentLevelIndex = index;
            var data = _levels[index];
            _state = new PuzzleState(data);
            _moves = 0;
            _inFlightCount = 0;

            _titleText.text = $"Level {data.levelId}";
            _hintText.text = data.hint;
            UpdateTrayHUD();
            _resultPanel.SetActive(false);

            for (int i = 0; i < _levelButtons.Count; i++)
            {
                var img = _levelButtons[i].GetComponent<Image>();
                img.color = i == index ? new Color(0.20f, 0.56f, 0.95f) : new Color(0.22f, 0.26f, 0.34f);
            }

            RebuildBoardVisuals(data);
        }

        private void RebuildBoardVisuals(LevelData data)
        {
            if (_boardRoot != null) Destroy(_boardRoot.gameObject);
            if (_trayRoot != null) Destroy(_trayRoot.gameObject);
            _boardCars.Clear();
            _trayCars.Clear();
            _traySlotPositions.Clear();

            _boardRoot = new GameObject("BoardRoot").transform;
            _trayRoot = new GameObject("TrayRoot").transform;

            float halfW = (data.gridWidth - 1) * CellSize * 0.5f;
            float halfH = (data.gridHeight - 1) * CellSize * 0.5f;
            Vector3 boardOffset = new Vector3(-halfW, 0f, -halfH + 1.1f);
            float lotWidth = data.gridWidth * CellSize + 0.36f;
            float lotDepth = data.gridHeight * CellSize + 0.36f;
            float lotCenterZ = 1.1f;
            float trayZ = -halfH - 0.95f;

            // Grass surroundings & Asphalt parking lot surface
            CreateBox(_boardRoot, "GrassGround", new Vector3(0f, -0.25f, 0f), new Vector3(40f, 0.1f, 40f), new Color(0.24f, 0.44f, 0.30f));
            CreateBox(_boardRoot, "AsphaltLot", new Vector3(0f, -0.06f, lotCenterZ), new Vector3(lotWidth, 0.12f, lotDepth), new Color(0.18f, 0.20f, 0.24f));

            // Concrete curbs on Left, Top, Right (bottom stays open as exit)
            float curbThick = 0.28f;
            float curbHeight = 0.22f;
            Color curbColor = new Color(0.74f, 0.76f, 0.80f);
            CreateBox(_boardRoot, "Curb_Left", new Vector3(-lotWidth * 0.5f - curbThick * 0.5f, curbHeight * 0.5f - 0.06f, lotCenterZ), new Vector3(curbThick, curbHeight, lotDepth + curbThick), curbColor);
            CreateBox(_boardRoot, "Curb_Right", new Vector3(lotWidth * 0.5f + curbThick * 0.5f, curbHeight * 0.5f - 0.06f, lotCenterZ), new Vector3(curbThick, curbHeight, lotDepth + curbThick), curbColor);
            CreateBox(_boardRoot, "Curb_Top", new Vector3(0f, curbHeight * 0.5f - 0.06f, lotCenterZ + lotDepth * 0.5f + curbThick * 0.5f), new Vector3(lotWidth + curbThick * 2f, curbHeight, curbThick), curbColor);

            // White parking lane lines between columns + stall dividers
            Color lineWhite = new Color(0.90f, 0.92f, 0.94f);
            for (int x = 0; x <= data.gridWidth; x++)
            {
                float lx = -halfW - CellSize * 0.5f + x * CellSize;
                CreateBox(_boardRoot, $"LaneLine_{x}", new Vector3(lx, 0.005f, lotCenterZ), new Vector3(0.05f, 0.01f, data.gridHeight * CellSize), lineWhite);
            }
            for (int y = 1; y < data.gridHeight; y++)
            {
                float lz = boardOffset.z + (y - 0.5f) * CellSize;
                for (int x = 0; x < data.gridWidth; x++)
                {
                    float cx = boardOffset.x + x * CellSize;
                    CreateBox(_boardRoot, $"StallTick_{x}_{y}", new Vector3(cx, 0.004f, lz), new Vector3(CellSize * 0.45f, 0.008f, 0.04f), new Color(0.55f, 0.58f, 0.62f));
                }
            }

            // Yellow exit threshold line at bottom of lot
            float exitZ = lotCenterZ - lotDepth * 0.5f;
            CreateBox(_boardRoot, "ExitLine", new Vector3(0f, 0.006f, exitZ + 0.06f), new Vector3(lotWidth - 0.1f, 0.01f, 0.08f), new Color(0.94f, 0.76f, 0.16f));

            // Forma 3D props: wheel stops at top row & traffic cones at exit corners
            var wheelStopPrefab = Resources.Load<GameObject>("Models/wheel_stop");
            if (wheelStopPrefab != null)
            {
                for (int x = 0; x < data.gridWidth; x++)
                {
                    var ws = Instantiate(wheelStopPrefab, _boardRoot, false);
                    ws.transform.position = boardOffset + new Vector3(x * CellSize, 0f, (data.gridHeight - 1) * CellSize + CellSize * 0.44f);
                    foreach (var r in ws.GetComponentsInChildren<Renderer>())
                        r.material.color = new Color(0.92f, 0.74f, 0.18f);
                }
            }
            var conePrefab = Resources.Load<GameObject>("Models/traffic_cone");
            if (conePrefab != null)
            {
                float coneX = lotWidth * 0.5f + curbThick * 0.5f;
                for (int side = -1; side <= 1; side += 2)
                {
                    var cone = Instantiate(conePrefab, _boardRoot, false);
                    cone.transform.position = new Vector3(side * coneX, 0f, exitZ + 0.05f);
                    foreach (var r in cone.GetComponentsInChildren<Renderer>())
                        r.material.color = new Color(0.96f, 0.42f, 0.10f);
                }
            }

            // Exit road connecting parking lot to tray
            float roadCenterZ = (exitZ + trayZ) * 0.5f;
            _roadCenterZ = roadCenterZ;
            float roadDepth = Mathf.Abs(exitZ - trayZ) + 1.2f;
            CreateBox(_boardRoot, "ExitRoad", new Vector3(0f, -0.07f, roadCenterZ), new Vector3(lotWidth + 1.4f, 0.10f, roadDepth), new Color(0.15f, 0.17f, 0.21f));
            for (int d = -2; d <= 2; d++)
            {
                CreateBox(_boardRoot, $"RoadDash_{d}", new Vector3(d * 1.15f, -0.015f, (exitZ + trayZ) * 0.5f + 0.15f), new Vector3(0.55f, 0.01f, 0.07f), lineWhite);
            }

            // Walls (if any)
            foreach (var wall in _state.Walls)
            {
                CreateBox(_boardRoot, $"Wall_{wall.x}_{wall.y}", boardOffset + new Vector3(wall.x * CellSize, 0.3f, wall.y * CellSize), new Vector3(CellSize * 0.84f, 0.56f, CellSize * 0.84f), new Color(0.42f, 0.44f, 0.48f));
            }

            // Cars
            foreach (var car in _state.Cars)
            {
                Vector3 pos = boardOffset + new Vector3(car.X * CellSize, 0f, car.Y * CellSize);
                var go = new GameObject($"Car_{car.Id}_{car.Color}");
                go.transform.SetParent(_boardRoot, false);
                var view = go.AddComponent<CarView>();
                view.Init(car, pos, CellSize);
                view.SetLocked(!_state.CanCarExit(car.Id, out _));
                _boardCars[car.Id] = view;
            }

            // Tray (7 VIP parking slots on concrete platform)
            int cap = _state.TrayCapacity;
            float trayWidth = cap * TraySlotSpacing + 0.42f;
            CreateBox(_trayRoot, "TrayBase", new Vector3(0f, -0.06f, trayZ), new Vector3(trayWidth, 0.14f, 1.12f), new Color(0.68f, 0.71f, 0.76f));

            float startX = -(cap - 1) * TraySlotSpacing * 0.5f;
            for (int i = 0; i < cap; i++)
            {
                Vector3 slotPos = new Vector3(startX + i * TraySlotSpacing, 0.02f, trayZ);
                _traySlotPositions.Add(slotPos);
                CreateBox(_trayRoot, $"TraySlot_{i}", slotPos - new Vector3(0f, 0.005f, 0f), new Vector3(TraySlotSpacing * 0.84f, 0.03f, 0.86f), new Color(0.20f, 0.22f, 0.27f));
            }

            // Keep fixed user-tuned camera framing across all levels
        }

        private void SetupCameraAndLight()
        {
            _cam = Camera.main;
            if (_cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                _cam = camGo.AddComponent<Camera>();
            }
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.24f, 0.44f, 0.30f);
            _cam.fieldOfView = 40f;
            _cam.transform.position = new Vector3(0f, 10.2f, -5.99f);
            _cam.transform.rotation = Quaternion.Euler(60.593f, 0f, 0f);

            if (FindFirstObjectByType<Light>() == null)
            {
                var lightGo = new GameObject("Directional Light");
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.15f;
                lightGo.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
            }
        }

        private void SetupUI()
        {
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
                es.AddComponent<InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }

            var canvasGo = new GameObject("HUD_Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            canvasGo.AddComponent<GraphicRaycaster>();

            // Minimal high-contrast top bar (52px)
            var topBar = CreatePanel(canvasGo.transform, "TopBar", new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 52), new Color(0.06f, 0.09f, 0.16f, 0.80f));
            topBar.offsetMin = new Vector2(0, -52);
            topBar.offsetMax = new Vector2(0, 0);

            _titleText = CreateUIText(topBar, "Level 1", 20, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(180, 36));
            _titleText.fontStyle = FontStyle.Bold;
            _titleText.rectTransform.anchorMin = new Vector2(0, 0.5f);
            _titleText.rectTransform.anchorMax = new Vector2(0, 0.5f);
            _titleText.rectTransform.anchoredPosition = new Vector2(110, 0);

            _trayText = CreateUIText(topBar, "Tray: 0/7", 17, TextAnchor.MiddleRight, Vector2.zero, new Vector2(110, 36));
            _trayText.fontStyle = FontStyle.Bold;
            _trayText.rectTransform.anchorMin = new Vector2(1, 0.5f);
            _trayText.rectTransform.anchorMax = new Vector2(1, 0.5f);
            _trayText.rectTransform.anchoredPosition = new Vector2(-178, 0);

            var restartBtn = CreateUIButton(topBar, "Restart", new Vector2(92, 34), new Color(0.86f, 0.15f, 0.15f));
            var rRect = restartBtn.GetComponent<RectTransform>();
            rRect.anchorMin = new Vector2(1, 0.5f);
            rRect.anchorMax = new Vector2(1, 0.5f);
            rRect.anchoredPosition = new Vector2(-60, 0);
            restartBtn.onClick.AddListener(() => LoadLevel(_currentLevelIndex));

            // Level selector bar
            var levelBarGo = new GameObject("LevelBar");
            levelBarGo.transform.SetParent(topBar, false);
            var lbRect = levelBarGo.AddComponent<RectTransform>();
            lbRect.anchorMin = new Vector2(0.5f, 0.5f);
            lbRect.anchorMax = new Vector2(0.5f, 0.5f);
            lbRect.sizeDelta = new Vector2(280, 36);
            lbRect.anchoredPosition = Vector2.zero;
            var hlg = levelBarGo.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;

            // Subtle bottom hint bar (keeps top/center 100% open for 3D board)
            var hintPill = CreatePanel(canvasGo.transform, "HintPill", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 22), new Vector2(680, 28), new Color(0.06f, 0.09f, 0.16f, 0.65f));
            _hintText = CreateUIText(hintPill, "", 14, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(660, 26));
            _hintText.color = new Color(0.92f, 0.95f, 0.98f);

            // Minimal Win/Lose modal
            _resultPanel = CreatePanel(canvasGo.transform, "ResultPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360, 190), new Color(0.06f, 0.09f, 0.16f, 0.95f)).gameObject;
            _resultTitle = CreateUIText(_resultPanel.transform, "LEVEL COMPLETE!", 24, TextAnchor.MiddleCenter, new Vector2(0, 44), new Vector2(320, 40));
            _resultTitle.fontStyle = FontStyle.Bold;
            _resultSub = CreateUIText(_resultPanel.transform, "", 16, TextAnchor.MiddleCenter, new Vector2(0, 6), new Vector2(320, 32));

            _retryBtn = CreateUIButton(_resultPanel.transform, "Replay", new Vector2(120, 44), new Color(0.28f, 0.33f, 0.41f));
            _retryBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-72, -50);
            _retryBtn.onClick.AddListener(() => LoadLevel(_currentLevelIndex));

            _nextBtn = CreateUIButton(_resultPanel.transform, "Next", new Vector2(120, 44), new Color(0.09f, 0.64f, 0.29f));
            _nextBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(72, -50);
            _nextBtn.onClick.AddListener(() => LoadLevel(_currentLevelIndex + 1));

            _resultPanel.SetActive(false);
        }

        private static bool TryGetPointerDown(out Vector2 screenPos)
        {
#if ENABLE_INPUT_SYSTEM
            if (Pointer.current != null && Pointer.current.press.wasPressedThisFrame)
            {
                screenPos = Pointer.current.position.ReadValue();
                return true;
            }
            screenPos = default;
            return false;
#else
            if (Input.GetMouseButtonDown(0))
            {
                screenPos = Input.mousePosition;
                return true;
            }
            screenPos = default;
            return false;
#endif
        }

        private static bool IsPointerOverUI()
        {
            if (EventSystem.current == null) return false;
#if ENABLE_INPUT_SYSTEM
            return EventSystem.current.IsPointerOverGameObject();
#else
            return EventSystem.current.IsPointerOverGameObject();
#endif
        }

        private static Shader _sharedLitShader;

        private static Shader GetSharedLitShader()
        {
            if (_sharedLitShader != null) return _sharedLitShader;
            var cone = Resources.Load<GameObject>("Models/traffic_cone");
            if (cone != null)
            {
                var r = cone.GetComponentInChildren<Renderer>();
                if (r != null && r.sharedMaterial != null)
                    _sharedLitShader = r.sharedMaterial.shader;
            }
            if (_sharedLitShader == null)
                _sharedLitShader = Shader.Find("Universal Render Pipeline/Lit")
                    ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                    ?? Shader.Find("Standard");
            return _sharedLitShader;
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            var shader = GetSharedLitShader();
            if (shader != null) r.material = new Material(shader);
            r.material.color = color;
            if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", color);
            Destroy(go.GetComponent<Collider>());
            return go;
        }

        private static RectTransform CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.sizeDelta = size;
            rect.anchoredPosition = pos;
            var img = go.AddComponent<Image>();
            img.color = color;
            return rect;
        }

        private static Text CreateUIText(Transform parent, string content, int fontSize, TextAnchor align, Vector2 pos, Vector2 size)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.sizeDelta = size;
            rect.anchoredPosition = pos;
            var txt = go.AddComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.text = content;
            txt.fontSize = fontSize;
            txt.alignment = align;
            txt.color = Color.white;
            return txt;
        }

        private static Button CreateUIButton(Transform parent, string label, Vector2 size, Color bgColor)
        {
            var go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = bgColor;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var txt = CreateUIText(go.transform, label, 16, TextAnchor.MiddleCenter, Vector2.zero, size);
            txt.fontStyle = FontStyle.Bold;
            return btn;
        }
    }
}
