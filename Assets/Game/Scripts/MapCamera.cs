using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game
{
    /// <summary>Drag to pan, wheel or pinch to zoom, tap to pick. Works with mouse and touch.</summary>
    [RequireComponent(typeof(Camera))]
    public class MapCamera : MonoBehaviour
    {
        [SerializeField] MapView map;
        [SerializeField] float minZoom = 2.2f;
        [SerializeField] float maxZoom = 24f;
        [SerializeField, Tooltip("Parmak bu kadar (inç) kayarsa dokunma değil sürükleme sayılır")] float dragInches = .08f;

        Camera cam;
        Vector2 last, start, velocity;
        float pinch, targetZoom;
        int fingers;
        bool dragging, blocked;
        float heldSince;

        public event Action<Vector2> Tapped;
        public Func<Vector2, bool> IsOverUI;

        /// <summary>Asked where a drag begins on the map: true when something there is taken along instead of the map.</summary>
        public Func<Vector2, bool> Grab;
        /// <summary>The finger let go of what it held, at this place on the screen.</summary>
        public event Action<Vector2> Dropped;
        /// <summary>A second finger came down: the player wants to move the map after all.</summary>
        public event Action Released;
        /// <summary>Something is dragged over the map.</summary>
        public bool Holding { get; private set; }
        /// <summary>A finger is on the screen.</summary>
        public bool Busy => fingers > 0;
        /// <summary>The finger on the screen.</summary>
        public Vector2 Finger => last;
        public Vector2 PointAt(Vector2 screen) => cam.ScreenToWorldPoint(screen);
        public float Zoom => cam.orthographicSize;
        const float EdgeShare = .075f, EdgeSpeed = 1.5f;

        void Awake()
        {
            cam = GetComponent<Camera>();
            targetZoom = cam.orthographicSize;
        }

        void Update()
        {
            int count = 0;
            Vector2 a = default, b = default;
            if (Touchscreen.current != null)
                foreach (var touch in Touchscreen.current.touches)
                {
                    if (!touch.press.isPressed) continue;
                    if (count == 0) a = touch.position.ReadValue(); else if (count == 1) b = touch.position.ReadValue();
                    count++;
                }
            var mouse = Mouse.current;
            if (count == 0 && mouse != null)
            {
                if (mouse.leftButton.isPressed) { a = mouse.position.ReadValue(); count = 1; }
                float wheel = mouse.scroll.ReadValue().y;
                Vector2 at = mouse.position.ReadValue();
                if (wheel != 0 && !OverUI(at)) targetZoom = ClampZoom(targetZoom * Mathf.Pow(.85f, Mathf.Clamp(wheel, -3, 3)));
                if (!Mathf.Approximately(targetZoom, cam.orthographicSize))
                    ZoomAt(at, Mathf.Lerp(cam.orthographicSize, targetZoom, 1 - Mathf.Exp(-14 * Time.unscaledDeltaTime)));
            }
            count = Mathf.Min(count, 2);
            Vector2 center = count == 2 ? (a + b) / 2 : a;

            if (count != fingers)
            {
                if (Holding)
                {
                    Holding = false;
                    if (count == 0) Dropped?.Invoke(last); else Released?.Invoke();
                }
                if (fingers == 0)
                {
                    blocked = OverUI(center);
                    dragging = false;
                    start = center;
                    velocity = Vector2.zero;
                }
                if (count == 2) dragging = true;
                if (count == 0 && !dragging && !blocked) Tapped?.Invoke(cam.ScreenToWorldPoint(last));
                pinch = count == 2 ? Vector2.Distance(a, b) : 0;
                fingers = count;
                last = count > 0 ? center : last;
            }
            else if (count > 0 && !blocked)
            {
                float dpi = Screen.dpi > 0 ? Screen.dpi : 160;
                if (!dragging && (center - start).magnitude > dpi * dragInches)
                {
                    dragging = true;
                    Holding = count == 1 && Grab != null && Grab(cam.ScreenToWorldPoint(start));
                    heldSince = Time.unscaledTime;
                }
                if (Holding)
                {
                    last = center;
                    transform.position += (Vector3)EdgeMove(center);
                }
                else if (dragging)
                {
                    Vector2 move = ((Vector2)cam.ScreenToWorldPoint(last)) - (Vector2)cam.ScreenToWorldPoint(center);
                    transform.position += (Vector3)move;
                    velocity = Vector2.Lerp(velocity, move / Mathf.Max(Time.unscaledDeltaTime, .001f), .35f);
                    last = center;
                }
                if (count == 2)
                {
                    float d = Vector2.Distance(a, b);
                    if (d > 1 && pinch > 1) { ZoomAt(center, ClampZoom(cam.orthographicSize * pinch / d)); targetZoom = cam.orthographicSize; }
                    pinch = d;
                }
            }
            else if (count == 0 && velocity.sqrMagnitude > .0001f)
            {
                transform.position += (Vector3)(velocity * Time.unscaledDeltaTime);
                velocity *= Mathf.Exp(-5 * Time.unscaledDeltaTime);
            }
            ClampPosition();
        }

        /// <summary>For something dragged from outside the map since this time: the map runs on below it, too.</summary>
        public void Drift(Vector2 at, float since)
        {
            heldSince = since;
            transform.position += (Vector3)EdgeMove(at);
            ClampPosition();
        }

        /// <summary>Near the edge of the screen the map runs on, so far targets can be reached.</summary>
        Vector2 EdgeMove(Vector2 at)
        {
            Rect r = Screen.safeArea;
            float edge = Mathf.Min(r.width, r.height) * EdgeShare;
            float Push(float v, float min, float max) => Mathf.Clamp01((v - max + edge) / edge) - Mathf.Clamp01((min + edge - v) / edge);
            // Not at once: the army may stand at the edge.
            float ease = Mathf.Clamp01((Time.unscaledTime - heldSince - .3f) * 2);
            return new Vector2(Push(at.x, r.xMin, r.xMax), Push(at.y, r.yMin, r.yMax)) * (cam.orthographicSize * EdgeSpeed * ease * Mathf.Min(Time.unscaledDeltaTime, .05f));
        }

        public void LookAt(Vector2 point, float zoom)
        {
            transform.position = new Vector3(point.x, point.y, transform.position.z);
            cam.orthographicSize = targetZoom = ClampZoom(zoom);
            velocity = Vector2.zero;
            ClampPosition();
        }

        bool OverUI(Vector2 screen) => IsOverUI != null && IsOverUI(screen);
        float ClampZoom(float value) => Mathf.Clamp(value, minZoom, maxZoom);

        void ZoomAt(Vector2 screen, float zoom)
        {
            Vector2 before = cam.ScreenToWorldPoint(screen);
            cam.orthographicSize = zoom;
            transform.position += (Vector3)(before - (Vector2)cam.ScreenToWorldPoint(screen));
        }

        void ClampPosition()
        {
            Rect r = map.Area;
            Vector3 p = transform.position;
            p.x = Limit(p.x, r.xMin, r.xMax, cam.orthographicSize * cam.aspect);
            p.y = Limit(p.y, r.yMin, r.yMax, cam.orthographicSize);
            transform.position = p;
        }

        static float Limit(float v, float min, float max, float half) =>
            max - min <= half * 2 ? (min + max) / 2 : Mathf.Clamp(v, min + half, max - half);
    }
}
