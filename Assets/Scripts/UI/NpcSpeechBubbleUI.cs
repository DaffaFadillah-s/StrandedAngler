using TMPro;
using UnityEngine;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Floating overhead speech bubble for The Mysterious Wanderer.
    /// Tracks the NPC's head in screen space, animates in/out with a spring pop,
    /// types dialogue lines smoothly (typewriter effect), and auto-closes if the player walks away.
    /// Focused strictly on lore conversation and selling caught fish.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(CanvasGroup))]
    public class NpcSpeechBubbleUI : MonoBehaviour
    {
        [Header("Tracking")]
        [SerializeField] private Transform npcTarget;
        [SerializeField] private Vector3 headWorldOffset = new Vector3(0f, 3.65f, 0f);
        [SerializeField] private float autoCloseDistanceX = 7.5f;
        [SerializeField] private Vector2 screenMargin = new Vector2(260f, 150f);

        [Header("Animation & Typewriter")]
        [SerializeField] private float popSpeed = 8.5f;
        [SerializeField] private float charsPerSecond = 52f;

        [Header("UI Elements")]
        [SerializeField] private TMP_Text speakerText;
        [SerializeField] private TMP_Text bucketBadgeText;
        [SerializeField] private TMP_Text speechLineText;

        private RectTransform _rect;
        private RectTransform _canvasRect;
        private CanvasGroup _group;
        private Camera _cam;
        private Transform _player;

        private bool _isOpen;
        private float _openProgress;
        private string _fullLine = string.Empty;
        private float _visibleChars;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
            _group = GetComponent<CanvasGroup>();
            ApplyInstantClosed();
        }

        private void Start()
        {
            Canvas rootCanvas = GetComponentInParent<Canvas>();
            if (rootCanvas != null) _canvasRect = rootCanvas.GetComponent<RectTransform>();
            _cam = Camera.main;

            var playerCtrl = FindAnyObjectByType<StrandedAngler.Player.PlayerController2D>();
            if (playerCtrl != null) _player = playerCtrl.transform;
        }

        public void OpenBubble(string speaker, string line, string bucketSummary)
        {
            _isOpen = true;
            if (speakerText != null && !string.IsNullOrEmpty(speaker)) speakerText.text = speaker;
            UpdateBucketSummary(bucketSummary);
            PlayLine(line);
        }

        public void PlayLine(string line)
        {
            _fullLine = line ?? string.Empty;
            _visibleChars = 0f;
            if (speechLineText != null)
            {
                speechLineText.text = _fullLine;
                speechLineText.maxVisibleCharacters = 0;
            }
        }

        public void UpdateBucketSummary(string summary)
        {
            if (bucketBadgeText != null) bucketBadgeText.text = summary;
        }

        public void CloseBubble()
        {
            _isOpen = false;
        }

        private void ApplyInstantClosed()
        {
            _isOpen = false;
            _openProgress = 0f;
            _group.alpha = 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;
            _rect.localScale = Vector3.one * 0.55f;
        }

        private void LateUpdate()
        {
            if (_cam == null) _cam = Camera.main;

            if (_isOpen && _player != null && npcTarget != null)
            {
                float dist = Mathf.Abs(_player.position.x - npcTarget.position.x);
                if (dist > autoCloseDistanceX)
                {
                    CloseBubble();
                }
            }

            float target = _isOpen ? 1f : 0f;
            _openProgress = Mathf.MoveTowards(_openProgress, target, Time.unscaledDeltaTime * popSpeed);

            _group.alpha = Mathf.SmoothStep(0f, 1f, _openProgress);
            bool interactive = _isOpen && _openProgress > 0.5f;
            _group.interactable = interactive;
            _group.blocksRaycasts = interactive;

            float scale = _isOpen
                ? EvaluateOutBack(_openProgress)
                : Mathf.Lerp(0.55f, 1f, _openProgress);
            _rect.localScale = new Vector3(scale, scale, 1f);

            if (_openProgress <= 0.001f) return;

            // Advance typewriter smoothly
            if (speechLineText != null && !string.IsNullOrEmpty(_fullLine))
            {
                int total = _fullLine.Length;
                if (speechLineText.maxVisibleCharacters < total)
                {
                    _visibleChars += Time.unscaledDeltaTime * charsPerSecond;
                    speechLineText.maxVisibleCharacters = Mathf.Clamp(Mathf.FloorToInt(_visibleChars), 0, total);
                }
            }

            // Track overhead position in canvas coordinates
            if (_cam != null && _canvasRect != null && npcTarget != null)
            {
                Vector3 worldPos = npcTarget.position + headWorldOffset;
                Vector3 screenPt = _cam.WorldToScreenPoint(worldPos);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPt, null, out Vector2 localPt))
                {
                    Vector2 halfCanvas = _canvasRect.rect.size * 0.5f;
                    float maxX = Mathf.Max(0f, halfCanvas.x - screenMargin.x);
                    float maxY = Mathf.Max(0f, halfCanvas.y - screenMargin.y);
                    localPt.x = Mathf.Clamp(localPt.x, -maxX, maxX);
                    localPt.y = Mathf.Clamp(localPt.y, -maxY, maxY);
                    _rect.anchoredPosition = localPt;
                }
            }
        }

        private static float EvaluateOutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.65f;
            const float c3 = c1 + 1f;
            float p = t - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }
    }
}
