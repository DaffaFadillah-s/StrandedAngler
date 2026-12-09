using UnityEngine;
using UnityEngine.UI;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Fisch-inspired top-corner 3-line (Hamburger) menu button that smoothly slides
    /// a vertical dropdown tray downward (SHOP, JOURNAL, SETTINGS) and retracts upward when closed.
    /// </summary>
    public class HamburgerDropdownUI : MonoBehaviour
    {
        [Header("Dropdown Tray")]
        [SerializeField] private RectTransform dropdownTray;
        [SerializeField] private CanvasGroup dropdownCanvasGroup;
        [SerializeField] private float openAnchoredY = -86f;
        [SerializeField] private float closedAnchoredY = -54f;
        [SerializeField] private float slideSpeed = 10f;

        [Header("Hamburger 3-Bar Icon Tint")]
        [SerializeField] private Image[] iconBars;
        [SerializeField] private Color closedBarColor = new Color(0.96f, 0.94f, 0.90f, 1f);
        [SerializeField] private Color openBarColor = new Color(0.29f, 0.89f, 0.60f, 1f);

        private bool _isOpen;
        private float _progress;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            SetOpen(false, true);
        }

        public void ToggleDropdown()
        {
            SetOpen(!_isOpen, false);
        }

        public void SetOpen(bool open, bool instant = false)
        {
            _isOpen = open;
            if (instant)
            {
                _progress = open ? 1f : 0f;
                ApplyVisuals(_progress);
            }
        }

        private void Update()
        {
            float target = _isOpen ? 1f : 0f;
            if (Mathf.Approximately(_progress, target)) return;

            _progress = Mathf.MoveTowards(_progress, target, Time.unscaledDeltaTime * slideSpeed);
            ApplyVisuals(_progress);
        }

        private void ApplyVisuals(float t)
        {
            float eased = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);

            if (dropdownCanvasGroup != null)
            {
                dropdownCanvasGroup.alpha = eased;
                bool active = _isOpen && t > 0.4f;
                dropdownCanvasGroup.interactable = active;
                dropdownCanvasGroup.blocksRaycasts = active;
            }

            if (dropdownTray != null)
            {
                Vector2 pos = dropdownTray.anchoredPosition;
                pos.y = Mathf.Lerp(closedAnchoredY, openAnchoredY, eased);
                dropdownTray.anchoredPosition = pos;
                dropdownTray.localScale = new Vector3(1f, Mathf.Lerp(0.76f, 1f, eased), 1f);
            }

            if (iconBars != null)
            {
                Color c = Color.Lerp(closedBarColor, openBarColor, eased);
                for (int i = 0; i < iconBars.Length; i++)
                {
                    if (iconBars[i] != null) iconBars[i].color = c;
                }
            }
        }
    }
}
