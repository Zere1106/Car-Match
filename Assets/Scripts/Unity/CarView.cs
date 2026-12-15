using System.Collections;
using CarMatch.Core;
using UnityEngine;

namespace CarMatch.UnityView
{
    /// <summary>
    /// Visual representation and smooth motion controller for a single car on the board or in the tray.
    /// </summary>
    public class CarView : MonoBehaviour
    {
        public int CarId { get; private set; }
        public CarColor CarColor { get; private set; }
        public Direction Dir { get; private set; }
        public bool IsMystery { get; private set; }
        public bool IsRevealed { get; private set; }
        public bool IsBusy { get; set; }

        private Renderer _bodyRenderer;
        private Renderer _cabinRenderer;
        private TextMesh _label;
        private Color _baseColor;
        private Vector3 _restPos;
        private Coroutine _animCoroutine;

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

        public void PlayBlockedFeedback()
        {
            if (_animCoroutine != null) StopCoroutine(_animCoroutine);
            _animCoroutine = StartCoroutine(BlockedRoutine());
        }

        public void DriveToTray(Vector3 exitPoint, Vector3 trayPoint, float trayScale, System.Action onArrived)
        {
            IsBusy = true;
            if (_animCoroutine != null) StopCoroutine(_animCoroutine);
            _animCoroutine = StartCoroutine(DriveToTrayRoutine(exitPoint, trayPoint, trayScale, onArrived));
        }

        public void MoveInTray(Vector3 targetPos, float duration = 0.14f)
        {
            if (_animCoroutine != null) StopCoroutine(_animCoroutine);
            _animCoroutine = StartCoroutine(MoveRoutine(targetPos, duration));
        }

        public void PopAndDestroy()
        {
            if (_animCoroutine != null) StopCoroutine(_animCoroutine);
            _animCoroutine = StartCoroutine(PopDestroyRoutine());
        }

        private void BuildMesh(CarRuntime data, float cellSize)
        {
            bool vertical = data.Dir == Direction.Up || data.Dir == Direction.Down;
            float w = vertical ? cellSize * 0.68f : cellSize * (data.Length > 1 ? 1.68f : 0.78f);
            float d = vertical ? cellSize * (data.Length > 1 ? 1.68f : 0.78f) : cellSize * 0.68f;
            float h = cellSize * 0.36f;

            // Body
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(transform, false);
            body.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
            body.transform.localScale = new Vector3(w, h, d);
            _bodyRenderer = body.GetComponent<Renderer>();

            // Collider on root for raycast
            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, h * 0.6f, 0f);
            col.size = new Vector3(Mathf.Max(w, cellSize * 0.85f), h * 1.6f, Mathf.Max(d, cellSize * 0.85f));
            Destroy(body.GetComponent<Collider>());

            // Cabin
            var cabin = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cabin.name = "Cabin";
            cabin.transform.SetParent(transform, false);
            cabin.transform.localPosition = new Vector3(0f, h + h * 0.25f, 0f);
            cabin.transform.localScale = new Vector3(w * 0.74f, h * 0.5f, d * 0.62f);
            Destroy(cabin.GetComponent<Collider>());
            _cabinRenderer = cabin.GetComponent<Renderer>();

            // Direction Arrow / Mystery "?" text on top
            var labelGo = new GameObject("ArrowLabel");
            labelGo.transform.SetParent(transform, false);
            labelGo.transform.localPosition = new Vector3(0f, h * 1.55f, 0f);
            labelGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _label = labelGo.AddComponent<TextMesh>();
            _label.alignment = TextAlignment.Center;
            _label.anchor = TextAnchor.MiddleCenter;
            _label.fontSize = 36;
            _label.characterSize = 0.14f;
            _label.fontStyle = FontStyle.Bold;
            _label.color = Color.white;
        }

        private void ApplyColorVisual()
        {
            Color c = IsRevealed ? _baseColor : MysteryColor;
            if (_bodyRenderer != null) _bodyRenderer.material.color = c;
            if (_cabinRenderer != null) _cabinRenderer.material.color = Color.Lerp(c, Color.white, 0.28f);
            if (_label != null)
            {
                _label.text = IsRevealed ? GetArrowGlyph(Dir) : "?";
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

        private IEnumerator DriveToTrayRoutine(Vector3 exitPoint, Vector3 trayPoint, float trayScale, System.Action onArrived)
        {
            // Phase 1: drive out to board edge
            Vector3 start = transform.position;
            float dist = Vector3.Distance(start, exitPoint);
            float driveDur = Mathf.Clamp(dist * 0.06f, 0.10f, 0.24f);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / driveDur;
                transform.position = Vector3.Lerp(start, exitPoint, t * t);
                yield return null;
            }

            // Phase 2: arc into tray slot
            Vector3 arcStart = transform.position;
            Vector3 startScale = transform.localScale;
            Vector3 endScale = Vector3.one * trayScale;
            float arcDur = 0.20f;
            t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / arcDur;
                float smooth = Mathf.SmoothStep(0f, 1f, t);
                Vector3 pos = Vector3.Lerp(arcStart, trayPoint, smooth);
                pos.y += Mathf.Sin(smooth * Mathf.PI) * 1.1f;
                transform.position = pos;
                transform.localScale = Vector3.Lerp(startScale, endScale, smooth);
                yield return null;
            }
            transform.position = trayPoint;
            transform.localScale = endScale;
            IsBusy = false;
            onArrived?.Invoke();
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

        private IEnumerator PopDestroyRoutine()
        {
            Vector3 startScale = transform.localScale;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.16f;
                float s = t < 0.35f ? Mathf.Lerp(1f, 1.25f, t / 0.35f) : Mathf.Lerp(1.25f, 0f, (t - 0.35f) / 0.65f);
                transform.localScale = startScale * s;
                yield return null;
            }
            Destroy(gameObject);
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
}
