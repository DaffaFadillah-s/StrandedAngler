using UnityEngine;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Lightweight procedural scale + fade animator for modal windows (Shop, Journal, Settings).
    /// Keeps GameObject active while animating out, then disables raycasts cleanly when closed.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(CanvasGroup))]
    public class ModalPopAnimator : MonoBehaviour
    {
        [SerializeField] private float speed = 11f;

        private RectTransform _rect;
        private CanvasGroup _group;
        private bool _isOpen;
        private float _progress;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
            _group = GetComponent<CanvasGroup>();
            SetOpen(false, true);
        }

        public void SetOpen(bool open, bool instant = false)
        {
            _isOpen = open;
            if (open && !gameObject.activeSelf) gameObject.SetActive(true);

            if (instant)
            {
                _progress = open ? 1f : 0f;
                Apply(_progress);
            }
        }

        private void Update()
        {
            float target = _isOpen ? 1f : 0f;
            if (Mathf.Approximately(_progress, target)) return;

            _progress = Mathf.MoveTowards(_progress, target, Time.unscaledDeltaTime * speed);
            Apply(_progress);
        }

        private void Apply(float t)
        {
            if (_rect == null) _rect = GetComponent<RectTransform>();
            if (_group == null) _group = GetComponent<CanvasGroup>();

            float eased = Mathf.SmoothStep(0f, 1f, t);
            _group.alpha = eased;
            bool interactive = _isOpen && t > 0.45f;
            _group.interactable = interactive;
            _group.blocksRaycasts = interactive;

            float scale = _isOpen
                ? EvaluateOutBack(t)
                : Mathf.Lerp(0.86f, 1f, eased);
            _rect.localScale = new Vector3(scale, scale, 1f);
        }

        private static float EvaluateOutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.35f;
            const float c3 = c1 + 1f;
            float p = t - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }
    }
}
