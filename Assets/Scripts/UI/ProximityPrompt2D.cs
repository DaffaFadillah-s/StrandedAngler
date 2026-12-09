using TMPro;
using UnityEngine;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Animated floating interaction prompt ("[E] Talk & Sell Fish", etc.) positioned above
    /// world objects in screen-space canvas coordinates for crisp pixel-clean typography.
    /// Fades + scale-bounces in when player enters range, bobs gently while active,
    /// and shrinks + fades out when leaving range or when an active UI/minigame blocks interaction.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(CanvasGroup))]
    public class ProximityPrompt2D : MonoBehaviour
    {
        [Header("World Anchor & Range")]
        [SerializeField] private Transform targetTransform;
        [SerializeField] private Vector3 worldPosition;
        [SerializeField] private Vector3 worldOffset = new Vector3(0f, 2.5f, 0f);
        [SerializeField] private float triggerMinX = -2f;
        [SerializeField] private float triggerMaxX = 2f;

        [Header("Animation Tuning")]
        [SerializeField] private float transitionSpeed = 7.5f;
        [SerializeField] private float bobAmplitudePixels = 5.5f;
        [SerializeField] private float bobSpeed = 2.8f;

        [Header("References")]
        [SerializeField] private TMP_Text labelText;

        private RectTransform _rect;
        private RectTransform _canvasRect;
        private CanvasGroup _group;
        private Camera _cam;
        private Transform _player;
        private GameHUDController _hud;
        private float _animProgress;
        private float _phaseSeed;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
            _group = GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;
            _rect.localScale = Vector3.one * 0.6f;
            _phaseSeed = Random.Range(0f, Mathf.PI * 2f);
        }

        private void Start()
        {
            Canvas rootCanvas = GetComponentInParent<Canvas>();
            if (rootCanvas != null) _canvasRect = rootCanvas.GetComponent<RectTransform>();
            _cam = Camera.main;
            _hud = GetComponentInParent<GameHUDController>();

            var playerCtrl = FindAnyObjectByType<StrandedAngler.Player.PlayerController2D>();
            if (playerCtrl != null) _player = playerCtrl.transform;
        }

        public void SetPromptLabel(string text)
        {
            if (labelText != null) labelText.text = text;
        }

        private void LateUpdate()
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam == null || _canvasRect == null || _player == null) return;

            float px = _player.position.x;
            bool inZone = px >= triggerMinX && px <= triggerMaxX;
            bool blocked = _hud != null && _hud.IsWorldPromptSuppressed;
            bool shouldShow = inZone && !blocked;

            float target = shouldShow ? 1f : 0f;
            _animProgress = Mathf.MoveTowards(_animProgress, target, Time.unscaledDeltaTime * transitionSpeed);

            _group.alpha = Mathf.SmoothStep(0f, 1f, _animProgress);

            float scale = shouldShow
                ? EvaluateOutBack(_animProgress)
                : Mathf.Lerp(0.65f, 1f, _animProgress);
            _rect.localScale = new Vector3(scale, scale, 1f);

            if (_animProgress <= 0.001f) return;

            Vector3 anchorWorld = targetTransform != null
                ? targetTransform.position + worldOffset
                : worldPosition + worldOffset;

            Vector3 screenPt = _cam.WorldToScreenPoint(anchorWorld);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPt, null, out Vector2 localPt))
            {
                float bob = Mathf.Sin(Time.unscaledTime * bobSpeed + _phaseSeed) * bobAmplitudePixels * _animProgress;
                _rect.anchoredPosition = localPt + new Vector2(0f, bob);
            }
        }

        private static float EvaluateOutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float p = t - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }
    }
}
