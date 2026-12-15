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
        private int _inFlightCount;

        private Camera _cam;
        private Text _titleText;
        private Text _hintText;
        private Text _movesText;
        private GameObject _resultPanel;
        private Text _resultTitle;
        private Text _resultSub;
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
            _movesText.text = $"Moves: {_moves}";
            _boardCars.Remove(carView.CarId);

            // Refresh mystery reveals on remaining board cars
            foreach (var c in _state.Cars)
            {
                if (_boardCars.TryGetValue(c.Id, out var view))
                    view.SetRevealed(c.IsRevealed);
            }

            // Insert into visual tray list at the same grouped index
            int insertIdx = Mathf.Clamp(res.InsertedTrayIndex, 0, _trayCars.Count);
            _trayCars.Insert(insertIdx, carView);

            // Reposition existing tray cars (except the one currently flying)
            for (int i = 0; i < _trayCars.Count; i++)
            {
                if (_trayCars[i] == carView || _trayCars[i].IsBusy) continue;
                _trayCars[i].MoveInTray(_traySlotPositions[i]);
            }

            // Compute exit point just outside the grid along car direction
            var (dx, dy) = PuzzleState.DirVector(carView.Dir);
            Vector3 exitPos = carView.transform.position + new Vector3(dx, 0f, dy) * (res.ExitSteps * CellSize + 0.5f);
            Vector3 targetTrayPos = _traySlotPositions[insertIdx];

            _inFlightCount++;
            bool didMatch = res.Matched;
            int matchStart = res.MatchedStartIndex;
            GameOutcome outcomeAfterMove = res.Outcome;

            carView.DriveToTray(exitPos, targetTrayPos, TrayCarScale, () =>
            {
                _inFlightCount--;
                if (didMatch && matchStart >= 0 && matchStart + 2 < _trayCars.Count)
                {
                    ProceduralAudio.PlayMatch();
                    for (int k = 0; k < 3; k++)
                    {
                        var matchedCar = _trayCars[matchStart];
                        _trayCars.RemoveAt(matchStart);
                        matchedCar.PopAndDestroy();
                    }
                    // Shift remaining tray cars left
                    for (int i = 0; i < _trayCars.Count; i++)
                    {
                        if (!_trayCars[i].IsBusy)
                            _trayCars[i].MoveInTray(_traySlotPositions[i]);
                    }
                }

                if (_inFlightCount == 0 && outcomeAfterMove != GameOutcome.Playing)
                {
                    ShowOutcome(outcomeAfterMove);
                }
            });
        }

        private void ShowOutcome(GameOutcome outcome)
        {
            _resultPanel.SetActive(true);
            if (outcome == GameOutcome.Won)
            {
                ProceduralAudio.PlayWin();
                _resultTitle.text = "LEVEL COMPLETE!";
                _resultTitle.color = new Color(0.20f, 0.82f, 0.44f);
                _resultSub.text = $"Cleared in {_moves} moves.";
                _nextBtn.gameObject.SetActive(_currentLevelIndex + 1 < _levels.Count);
            }
            else
            {
                ProceduralAudio.PlayLose();
                _resultTitle.text = outcome == GameOutcome.LostDeadlock ? "NO MOVES LEFT!" : "TRAY FULL!";
                _resultTitle.color = new Color(0.92f, 0.28f, 0.28f);
                _resultSub.text = outcome == GameOutcome.LostDeadlock
                    ? "All remaining cars are blocked."
                    : "7-slot tray jammed without a match-3.";
                _nextBtn.gameObject.SetActive(false);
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

            _titleText.text = $"Level {data.levelId}: {data.title}";
            _hintText.text = data.hint;
            _movesText.text = "Moves: 0";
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

            // Board base
            var basePlate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            basePlate.name = "BoardBase";
            basePlate.transform.SetParent(_boardRoot, false);
            basePlate.transform.position = new Vector3(0f, -0.15f, 1.1f);
            basePlate.transform.localScale = new Vector3(data.gridWidth * CellSize + 0.4f, 0.2f, data.gridHeight * CellSize + 0.4f);
            basePlate.GetComponent<Renderer>().material.color = new Color(0.16f, 0.18f, 0.22f);
            Destroy(basePlate.GetComponent<Collider>());

            // Grid tiles
            for (int x = 0; x < data.gridWidth; x++)
            {
                for (int y = 0; y < data.gridHeight; y++)
                {
                    var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tile.transform.SetParent(_boardRoot, false);
                    tile.transform.position = boardOffset + new Vector3(x * CellSize, -0.02f, y * CellSize);
                    tile.transform.localScale = new Vector3(CellSize * 0.92f, 0.04f, CellSize * 0.92f);
                    bool dark = (x + y) % 2 == 0;
                    tile.GetComponent<Renderer>().material.color = dark ? new Color(0.22f, 0.25f, 0.30f) : new Color(0.26f, 0.29f, 0.35f);
                    Destroy(tile.GetComponent<Collider>());
                }
            }

            // Walls
            foreach (var wall in _state.Walls)
            {
                var wGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wGo.name = $"Wall_{wall.x}_{wall.y}";
                wGo.transform.SetParent(_boardRoot, false);
                wGo.transform.position = boardOffset + new Vector3(wall.x * CellSize, 0.3f, wall.y * CellSize);
                wGo.transform.localScale = new Vector3(CellSize * 0.84f, 0.56f, CellSize * 0.84f);
                wGo.GetComponent<Renderer>().material.color = new Color(0.42f, 0.44f, 0.48f);
            }

            // Cars
            foreach (var car in _state.Cars)
            {
                Vector3 pos = boardOffset + new Vector3(car.X * CellSize, 0f, car.Y * CellSize);
                if (car.Length > 1)
                {
                    if (car.Dir == Direction.Up || car.Dir == Direction.Down)
                        pos.z += CellSize * 0.5f;
                    else
                        pos.x += CellSize * 0.5f;
                }

                var go = new GameObject($"Car_{car.Id}_{car.Color}");
                go.transform.SetParent(_boardRoot, false);
                var view = go.AddComponent<CarView>();
                view.Init(car, pos, CellSize);
                _boardCars[car.Id] = view;
            }

            // Tray (7 slots at bottom)
            int cap = _state.TrayCapacity;
            float trayZ = -halfH - 0.85f;
            float trayWidth = cap * TraySlotSpacing + 0.35f;

            var trayBase = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trayBase.name = "TrayBase";
            trayBase.transform.SetParent(_trayRoot, false);
            trayBase.transform.position = new Vector3(0f, -0.1f, trayZ);
            trayBase.transform.localScale = new Vector3(trayWidth, 0.16f, 1.05f);
            trayBase.GetComponent<Renderer>().material.color = new Color(0.13f, 0.15f, 0.19f);
            Destroy(trayBase.GetComponent<Collider>());

            float startX = -(cap - 1) * TraySlotSpacing * 0.5f;
            for (int i = 0; i < cap; i++)
            {
                Vector3 slotPos = new Vector3(startX + i * TraySlotSpacing, 0.02f, trayZ);
                _traySlotPositions.Add(slotPos);

                var slot = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slot.name = $"TraySlot_{i}";
                slot.transform.SetParent(_trayRoot, false);
                slot.transform.position = slotPos - new Vector3(0f, 0.01f, 0f);
                slot.transform.localScale = new Vector3(TraySlotSpacing * 0.84f, 0.04f, 0.82f);
                slot.GetComponent<Renderer>().material.color = new Color(0.28f, 0.31f, 0.38f);
                Destroy(slot.GetComponent<Collider>());
            }

            // Adjust camera framing cleanly for any grid size
            float span = Mathf.Max(data.gridWidth, data.gridHeight + 2.2f) * CellSize;
            _cam.transform.position = new Vector3(0f, span * 1.15f, -span * 0.32f);
            _cam.transform.LookAt(new Vector3(0f, 0f, 0.1f));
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
            _cam.backgroundColor = new Color(0.09f, 0.11f, 0.14f);
            _cam.fieldOfView = 45f;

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
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            canvasGo.AddComponent<GraphicRaycaster>();

            // Top bar
            var topBar = CreatePanel(canvasGo.transform, "TopBar", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -64), new Vector2(0, 64), new Color(0.07f, 0.08f, 0.11f, 0.85f));
            topBar.anchoredPosition = new Vector2(0, -32);

            _titleText = CreateUIText(topBar, "Level 1", 22, TextAnchor.MiddleLeft, new Vector2(20, 0), new Vector2(360, 40));
            _titleText.rectTransform.anchorMin = new Vector2(0, 0.5f);
            _titleText.rectTransform.anchorMax = new Vector2(0, 0.5f);
            _titleText.rectTransform.anchoredPosition = new Vector2(200, 0);

            _movesText = CreateUIText(topBar, "Moves: 0", 18, TextAnchor.MiddleRight, Vector2.zero, new Vector2(140, 40));
            _movesText.rectTransform.anchorMin = new Vector2(1, 0.5f);
            _movesText.rectTransform.anchorMax = new Vector2(1, 0.5f);
            _movesText.rectTransform.anchoredPosition = new Vector2(-190, 0);

            var restartBtn = CreateUIButton(topBar, "Restart", new Vector2(100, 36), new Color(0.84f, 0.34f, 0.24f));
            var rRect = restartBtn.GetComponent<RectTransform>();
            rRect.anchorMin = new Vector2(1, 0.5f);
            rRect.anchorMax = new Vector2(1, 0.5f);
            rRect.anchoredPosition = new Vector2(-64, 0);
            restartBtn.onClick.AddListener(() => LoadLevel(_currentLevelIndex));

            // Level selector bar
            var levelBarGo = new GameObject("LevelBar");
            levelBarGo.transform.SetParent(topBar, false);
            var lbRect = levelBarGo.AddComponent<RectTransform>();
            lbRect.anchorMin = new Vector2(0.5f, 0.5f);
            lbRect.anchorMax = new Vector2(0.5f, 0.5f);
            lbRect.sizeDelta = new Vector2(320, 40);
            lbRect.anchoredPosition = new Vector2(20, 0);
            var hlg = levelBarGo.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;

            // Hint bar
            _hintText = CreateUIText(canvasGo.transform, "", 16, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(900, 34));
            _hintText.color = new Color(0.82f, 0.86f, 0.92f);
            _hintText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _hintText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _hintText.rectTransform.anchoredPosition = new Vector2(0, -84);

            // Win/Lose modal
            _resultPanel = CreatePanel(canvasGo.transform, "ResultPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420, 230), new Color(0.11f, 0.13f, 0.17f, 0.96f)).gameObject;
            _resultTitle = CreateUIText(_resultPanel.transform, "LEVEL COMPLETE!", 28, TextAnchor.MiddleCenter, new Vector2(0, 52), new Vector2(380, 50));
            _resultSub = CreateUIText(_resultPanel.transform, "", 18, TextAnchor.MiddleCenter, new Vector2(0, 8), new Vector2(360, 40));

            var retryBtn = CreateUIButton(_resultPanel.transform, "Replay", new Vector2(130, 42), new Color(0.32f, 0.36f, 0.44f));
            retryBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-78, -62);
            retryBtn.onClick.AddListener(() => LoadLevel(_currentLevelIndex));

            _nextBtn = CreateUIButton(_resultPanel.transform, "Next Level", new Vector2(140, 42), new Color(0.18f, 0.68f, 0.38f));
            _nextBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(78, -62);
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
