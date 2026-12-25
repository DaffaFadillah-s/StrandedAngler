using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Animated floating interaction prompt ("[E] Cast Fishing Line", "[E] Talk & Sell Fish", etc.)
    /// positioned in screen-space canvas coordinates for crisp pixel-clean typography.
    /// Supports Smart Player-Side Offset mode (left or right of the angler at chest level with
    /// automatic screen-edge flip & margin clamping) so prompts NEVER cover the character's face!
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

        [Header("Smart Side-Offset Mode (Anti-Face-Overlap)")]
        [SerializeField] private bool attachToPlayerSide;
        [SerializeField] private bool preferRightSide = true;
        [SerializeField] private float sideHorizontalOffset = 2.45f;
        [SerializeField] private float sideChestHeightOffset = 1.25f;
        [SerializeField] private float screenEdgePadding = 28f;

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
        private float _smoothedSideSign = 1f;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
            _group = GetComponent<CanvasGroup>();
            ApplyHandcraftedPromptSkin();
            _group.alpha = 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;
            _rect.localScale = Vector3.one * 0.6f;
            _phaseSeed = Random.Range(0f, Mathf.PI * 2f);
            _smoothedSideSign = preferRightSide ? 1f : -1f;
        }

        private void ApplyHandcraftedPromptSkin()
        {
            Image bg = GetComponent<Image>();
            if (bg != null)
            {
                WildDriftDialogTheme.ApplyPromptFrame(bg);
            }
            if (_rect != null && _rect.sizeDelta.y < 48f)
            {
                _rect.sizeDelta = new Vector2(Mathf.Max(_rect.sizeDelta.x, 286f), 50f);
            }
            Transform accentBar = transform.Find("AccentBar");
            if (accentBar != null) accentBar.gameObject.SetActive(false);

            if (labelText != null)
            {
                labelText.color = WildDriftDialogTheme.IvoryText;
                labelText.fontSize = 17.5f;
                RectTransform lRt = labelText.rectTransform;
                lRt.anchoredPosition = Vector2.zero;
                lRt.sizeDelta = new Vector2(-34f, 0f);
            }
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

            Vector3 anchorWorld;
            if (attachToPlayerSide)
            {
                float desiredSign = ChooseBestSideSign();
                _smoothedSideSign = Mathf.MoveTowards(_smoothedSideSign, desiredSign, Time.unscaledDeltaTime * 9f);
                anchorWorld = new Vector3(
                    _player.position.x + _smoothedSideSign * sideHorizontalOffset,
                    _player.position.y + sideChestHeightOffset,
                    0f);
            }
            else
            {
                anchorWorld = targetTransform != null
                    ? targetTransform.position + worldOffset
                    : worldPosition + worldOffset;
            }

            Vector3 screenPt = _cam.WorldToScreenPoint(anchorWorld);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPt, null, out Vector2 localPt))
            {
                float bob = Mathf.Sin(Time.unscaledTime * bobSpeed + _phaseSeed) * bobAmplitudePixels * _animProgress;
                Vector2 finalPos = localPt + new Vector2(0f, bob);

                // Clamp cleanly inside canvas screen margins so the badge is never clipped off-screen
                Rect cRect = _canvasRect.rect;
                float halfW = _rect.rect.width * 0.5f;
                float halfH = _rect.rect.height * 0.5f;
                finalPos.x = Mathf.Clamp(finalPos.x, cRect.xMin + halfW + screenEdgePadding, cRect.xMax - halfW - screenEdgePadding);
                finalPos.y = Mathf.Clamp(finalPos.y, cRect.yMin + halfH + screenEdgePadding, cRect.yMax - halfH - screenEdgePadding);

                _rect.anchoredPosition = finalPos;
            }
        }

        private float ChooseBestSideSign()
        {
            float preferred = preferRightSide ? 1f : -1f;
            Vector3 testWorld = new Vector3(
                _player.position.x + preferred * sideHorizontalOffset,
                _player.position.y + sideChestHeightOffset,
                0f);
            Vector3 testScreen = _cam.WorldToScreenPoint(testWorld);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, testScreen, null, out Vector2 localTest))
            {
                Rect cRect = _canvasRect.rect;
                float halfW = _rect.rect.width * 0.5f;
                if (preferred > 0f && localTest.x + halfW + screenEdgePadding > cRect.xMax)
                {
                    return -1f; // Flip cleanly to left side of character if right screen edge is tight
                }
                if (preferred < 0f && localTest.x - halfW - screenEdgePadding < cRect.xMin)
                {
                    return 1f;
                }
            }
            return preferred;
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
