using System.Collections;
using CarMatch.Core;
using UnityEngine;

namespace CarMatch.UnityView
{
    /// <summary>
    /// Visual representation and smooth motion controller for a single 3D car on the board or in the tray.
    /// Uses a single shared low-poly car mesh (Low_Poly_Vehicles_car01) for all cars to keep the build lightweight.
    /// </summary>
    public class CarView : MonoBehaviour
    {
        public int CarId { get; private set; }
        public CarColor CarColor { get; private set; }
        public Direction Dir { get; private set; }
        public bool IsMystery { get; private set; }
        public bool IsRevealed { get; private set; }
        public bool IsBusy { get; set; }

        private static GameObject _sharedCarPrefab;
        private static Texture2D _sharedCarTex;
        private static bool _prefabSearched;

        private Renderer[] _renderers;
        private TextMesh _label;
        private Color _baseColor;
        private Vector3 _restPos;
        private Coroutine _animCoroutine;

        private bool _isLocked;

        private static readonly Color MysteryColor = new Color(0.24f, 0.27f, 0.33f);

        public void Init(CarRuntime data, Vector3 worldPos, float cellSize)
        {
            CarId = data.Id;
            CarColor = data.Color;
            Dir = data.Dir;
            IsMystery = data.IsMystery;
            IsRevealed = data.IsRevealed;
            _baseColor = GetUnityColor(data.Color);
            _restPos = worldPos;
            transform.position = worldPos;

            BuildMesh(data, cellSize);
            ApplyColorVisual();
        }

        public void SetRevealed(bool revealed)
        {
            if (IsRevealed == revealed) return;
            IsRevealed = revealed;
            ApplyColorVisual();
        }

        public void SetLocked(bool locked)
        {
            if (_isLocked == locked) return;
            bool unlockedNow = _isLocked && !locked;
            _isLocked = locked;
            ApplyColorVisual();
            if (unlockedNow && gameObject.activeInHierarchy)
            {
                if (_animCoroutine != null) StopCoroutine(_animCoroutine);
                _animCoroutine = StartCoroutine(UnlockHopRoutine());
            }
        }

        public void PlayBlockedFeedback()
        {
            if (_animCoroutine != null) StopCoroutine(_animCoroutine);
            _animCoroutine = StartCoroutine(BlockedRoutine());
        }

        public void DriveToTray(float roadZ, Vector3 trayPoint, float trayScale, System.Action onArrived)
        {
            IsBusy = true;
            if (_animCoroutine != null) StopCoroutine(_animCoroutine);
            _animCoroutine = StartCoroutine(DriveToTrayRoutine(roadZ, trayPoint, trayScale, onArrived));
        }

        public void MoveInTray(Vector3 targetPos, float duration = 0.20f)
        {
            if (_animCoroutine != null) StopCoroutine(_animCoroutine);
            _animCoroutine = StartCoroutine(MoveRoutine(targetPos, duration));
        }

        public void MergeAndVanish(Vector3 mergeTarget, bool spawnBurst)
        {
            IsBusy = true;
            if (_animCoroutine != null) StopCoroutine(_animCoroutine);
            _animCoroutine = StartCoroutine(MergeVanishRoutine(mergeTarget, spawnBurst));
        }

        private void BuildMesh(CarRuntime data, float cellSize)
        {
            if (!_prefabSearched)
            {
                _prefabSearched = true;
                _sharedCarPrefab = Resources.Load<GameObject>("Models/Low_Poly_Vehicles_car01");
                _sharedCarTex = Resources.Load<Texture2D>("Models/car01_white");
            }

            float targetSize = cellSize * 0.88f;
            float labelY = cellSize * 0.62f;

            // Keep visualPivot unrotated while measuring local bounds, then apply yaw
            float yaw = GetYawForDirection(data.Dir);
            var visualPivot = new GameObject("VisualPivot");
            visualPivot.transform.SetParent(transform, false);

            if (_sharedCarPrefab != null)
            {
                var model = Instantiate(_sharedCarPrefab, visualPivot.transform, false);
                model.name = "CarModel";
                // Remove any colliders inside the FBX so raycasts hit our clean root BoxCollider
                foreach (var c in model.GetComponentsInChildren<Collider>())
                    Destroy(c);

                _renderers = model.GetComponentsInChildren<Renderer>();
                if (_renderers.Length > 0)
                {
                    Bounds b = _renderers[0].bounds;
                    for (int i = 1; i < _renderers.Length; i++)
                        b.Encapsulate(_renderers[i].bounds);

                    float maxHoriz = Mathf.Max(b.size.x, b.size.z);
                    float uniformScale = maxHoriz > 0.001f ? targetSize / maxHoriz : 1f;
                    model.transform.localScale = Vector3.one * uniformScale;

                    // Re-center horizontally and sit cleanly on Y = 0
                    Bounds scaledBounds = _renderers[0].bounds;
                    for (int i = 1; i < _renderers.Length; i++)
                        scaledBounds.Encapsulate(_renderers[i].bounds);

                    Vector3 offset = transform.position - scaledBounds.center;
                    offset.y = -scaledBounds.min.y + transform.position.y;
                    model.transform.position += offset;
                    labelY = scaledBounds.size.y + 0.16f;
                }
            }
            else
            {
                // Fallback primitive if model asset is missing
                var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                body.transform.SetParent(visualPivot.transform, false);
                body.transform.localPosition = new Vector3(0f, cellSize * 0.2f, 0f);
                body.transform.localScale = new Vector3(cellSize * 0.72f, cellSize * 0.38f, targetSize);
                Destroy(body.GetComponent<Collider>());
                _renderers = new[] { body.GetComponent<Renderer>() };
            }

            visualPivot.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            // Root BoxCollider aligned in world axes for reliable raycasting
            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, cellSize * 0.32f, 0f);
            col.size = new Vector3(cellSize * 0.88f, cellSize * 0.7f, cellSize * 0.88f);

            // Mystery "?" label (hidden once revealed; no 4-way arrows)
            var labelGo = new GameObject("MysteryLabel");
            labelGo.transform.SetParent(transform, false);
            labelGo.transform.localPosition = new Vector3(0f, labelY, 0f);
            labelGo.transform.localRotation = Quaternion.Euler(60f, 0f, 0f);
            _label = labelGo.AddComponent<TextMesh>();
            _label.alignment = TextAlignment.Center;
            _label.anchor = TextAnchor.MiddleCenter;
            _label.fontSize = 38;
            _label.characterSize = 0.14f;
            _label.fontStyle = FontStyle.Bold;
            _label.color = Color.white;
        }

        private void ApplyColorVisual()
        {
            Color c = IsRevealed ? _baseColor : MysteryColor;
            if (_isLocked && IsRevealed)
                c = Color.Lerp(c, new Color(0.12f, 0.13f, 0.16f), 0.38f);

            if (_renderers != null)
            {
                foreach (var r in _renderers)
                {
                    if (r == null) continue;
                    bool isWheel = r.gameObject.name.ToLowerInvariant().Contains("wheel");
                    foreach (var mat in r.materials)
                    {
                        if (_sharedCarTex != null) mat.mainTexture = _sharedCarTex;
                        mat.color = isWheel ? Color.white : c;
                    }
                }
            }
            if (_label != null)
            {
                _label.text = !IsRevealed ? "?" : "";
            }
        }

        private IEnumerator BlockedRoutine()
        {
            var (dx, dy) = PuzzleState.DirVector(Dir);
            Vector3 bump = new Vector3(dx, 0f, dy) * 0.16f;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.18f;
                float s = Mathf.Sin(t * Mathf.PI * 2f) * (1f - t);
                transform.position = _restPos + bump * Mathf.Abs(s) + new Vector3(s * 0.06f, 0f, 0f);
                yield return null;
            }
            transform.position = _restPos;
        }

        private IEnumerator DriveToTrayRoutine(float roadZ, Vector3 trayPoint, float trayScale, System.Action onArrived)
        {
            Vector3 p0 = transform.position;
            Vector3 p1 = new Vector3(p0.x, 0f, roadZ);
            Vector3 p2 = new Vector3(trayPoint.x, 0f, roadZ);
            Vector3 p3 = new Vector3(trayPoint.x, trayPoint.y, trayPoint.z);

            Vector3[] pts = { p0, p1, p2, p3 };
            float[] segLens = new float[3];
            float totalLen = 0f;
            for (int i = 0; i < 3; i++)
            {
                segLens[i] = Vector3.Distance(pts[i], pts[i + 1]);
                totalLen += segLens[i];
            }

            Vector3 startScale = transform.localScale;
            Vector3 endScale = Vector3.one * trayScale;
            float speed = 4.6f; // chill, smooth driving speed
            float duration = Mathf.Max(0.45f, totalLen / speed);
            float elapsed = 0f;
            float smokeTimer = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / duration);
                // Smooth ease-in-out along entire 3-segment road path
                float smoothU = Mathf.SmoothStep(0f, 1f, u);
                float targetDist = smoothU * totalLen;

                int seg = 0;
                float d = targetDist;
                while (seg < 2 && d > segLens[seg])
                {
                    d -= segLens[seg];
                    seg++;
                }

                float segT = segLens[seg] > 0.001f ? Mathf.Clamp01(d / segLens[seg]) : 1f;
                Vector3 pos = Vector3.Lerp(pts[seg], pts[seg + 1], segT);

                // Gentle chill suspension bounce while driving
                pos.y += Mathf.Abs(Mathf.Sin(elapsed * 16f)) * 0.045f;
                transform.position = pos;

                // Smooth steering toward current road segment direction
                Vector3 dir = pts[seg + 1] - pts[seg];
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.0001f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(-dir.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 14f);
                }

                // Smoothly scale down during final pull-in segment (seg == 2)
                if (seg == 2)
                    transform.localScale = Vector3.Lerp(startScale, endScale, segT);

                // Exhaust smoke puffs behind the car
                smokeTimer += Time.deltaTime;
                if (smokeTimer >= 0.085f)
                {
                    smokeTimer = 0f;
                    SpawnExhaustSmoke(transform.position + transform.forward * 0.34f + new Vector3(0f, 0.12f, 0f));
                }

                yield return null;
            }

            transform.position = trayPoint;
            transform.rotation = Quaternion.identity;

            // Gentle suspension settle on park
            float b = 0f;
            while (b < 1f)
            {
                b += Time.deltaTime / 0.12f;
                float pulse = 1f + Mathf.Sin(b * Mathf.PI) * 0.08f;
                transform.localScale = endScale * pulse;
                yield return null;
            }
            transform.localScale = endScale;
            IsBusy = false;
            onArrived?.Invoke();
        }

        private void SpawnExhaustSmoke(Vector3 pos)
        {
            Shader shader = (_renderers != null && _renderers.Length > 0 && _renderers[0] != null)
                ? _renderers[0].sharedMaterial.shader
                : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));

            var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            puff.name = "ExhaustSmoke";
            Destroy(puff.GetComponent<Collider>());
            puff.transform.position = pos + new Vector3(Random.Range(-0.05f, 0.05f), 0f, Random.Range(-0.05f, 0.05f));
            puff.transform.localScale = Vector3.one * 0.16f;
            var r = puff.GetComponent<Renderer>();
            if (shader != null) r.material = new Material(shader);
            Color smokeCol = new Color(0.86f, 0.88f, 0.90f);
            r.material.color = smokeCol;
            if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", smokeCol);
            puff.AddComponent<SmokePuff>();
        }

        private IEnumerator UnlockHopRoutine()
        {
            Vector3 baseScale = transform.localScale;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.18f;
                float arc = Mathf.Sin(t * Mathf.PI);
                transform.position = _restPos + new Vector3(0f, arc * 0.18f, 0f);
                transform.localScale = baseScale * (1f + arc * 0.10f);
                yield return null;
            }
            transform.position = _restPos;
            transform.localScale = baseScale;
        }

        private IEnumerator MoveRoutine(Vector3 targetPos, float duration)
        {
            Vector3 start = transform.position;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / duration;
                transform.position = Vector3.Lerp(start, targetPos, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            transform.position = targetPos;
        }

        private IEnumerator MergeVanishRoutine(Vector3 mergeTarget, bool spawnBurst)
        {
            Vector3 startPos = transform.position;
            Vector3 startScale = transform.localScale;
            float mergeDur = 0.22f;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / mergeDur;
                float smooth = Mathf.SmoothStep(0f, 1f, t);
                Vector3 pos = Vector3.Lerp(startPos, mergeTarget, smooth);
                pos.y += Mathf.Sin(smooth * Mathf.PI) * 0.26f;
                transform.position = pos;
                transform.localScale = startScale * Mathf.Lerp(1f, 1.20f, smooth);
                yield return null;
            }

            if (spawnBurst)
                SpawnMatchBurst(mergeTarget + new Vector3(0f, 0.25f, 0f), _baseColor);

            float popDur = 0.12f;
            t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / popDur;
                transform.localScale = startScale * Mathf.Lerp(1.18f, 0f, t * t);
                yield return null;
            }
            Destroy(gameObject);
        }

        private void SpawnMatchBurst(Vector3 center, Color color)
        {
            Shader shader = (_renderers != null && _renderers.Length > 0 && _renderers[0] != null)
                ? _renderers[0].sharedMaterial.shader
                : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));

            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI * 2f / 6f;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0.9f, Mathf.Sin(angle));
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = "MatchSpark";
                Destroy(p.GetComponent<Collider>());
                p.transform.position = center;
                p.transform.localScale = Vector3.one * 0.14f;
                var r = p.GetComponent<Renderer>();
                if (shader != null) r.material = new Material(shader);
                Color sc = i % 2 == 0 ? color : Color.white;
                r.material.color = sc;
                if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", sc);
                p.AddComponent<SparkParticle>().Launch(dir * 2.2f);
            }
        }

        private static float GetYawForDirection(Direction dir)
        {
            switch (dir)
            {
                case Direction.Up: return 0f;
                case Direction.Right: return 90f;
                case Direction.Down: return 180f;
                case Direction.Left: return -90f;
                default: return 0f;
            }
        }

        private static string GetArrowGlyph(Direction dir)
        {
            switch (dir)
            {
                case Direction.Up: return "▲";
                case Direction.Down: return "▼";
                case Direction.Left: return "◀";
                case Direction.Right: return "▶";
                default: return "▲";
            }
        }

        public static Color GetUnityColor(CarColor c)
        {
            switch (c)
            {
                case CarColor.Red: return new Color(0.91f, 0.24f, 0.24f);
                case CarColor.Blue: return new Color(0.18f, 0.52f, 0.94f);
                case CarColor.Green: return new Color(0.18f, 0.76f, 0.38f);
                case CarColor.Yellow: return new Color(0.96f, 0.76f, 0.12f);
                case CarColor.Purple: return new Color(0.62f, 0.31f, 0.88f);
                case CarColor.Orange: return new Color(0.96f, 0.49f, 0.14f);
                default: return Color.gray;
            }
        }
    }

    public class SmokePuff : MonoBehaviour
    {
        private float _life;

        private void Update()
        {
            _life += Time.deltaTime / 0.42f;
            if (_life >= 1f) { Destroy(gameObject); return; }
            transform.position += new Vector3(0f, 0.45f * Time.deltaTime, 0f);
            float s = Mathf.Lerp(0.14f, 0.28f, _life) * (1f - _life * 0.85f);
            transform.localScale = Vector3.one * s;
        }
    }

    public class SparkParticle : MonoBehaviour
    {
        private Vector3 _vel;
        private float _life;

        public void Launch(Vector3 velocity) => _vel = velocity;

        private void Update()
        {
            _life += Time.deltaTime / 0.35f;
            if (_life >= 1f) { Destroy(gameObject); return; }
            _vel.y -= 8f * Time.deltaTime;
            transform.position += _vel * Time.deltaTime;
            transform.Rotate(360f * Time.deltaTime, 240f * Time.deltaTime, 0f);
            transform.localScale = Vector3.one * (0.14f * (1f - _life));
        }
    }
}
