using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Redesigned Mysterious Wanderer interaction UI combining:
    ///   1) Bottom-center sleek rounded matte-black dialogue bubble with The Wanderer's bust portrait
    ///      popping up cleanly on the LEFT side (Reference Image 1 style).
    ///   2) Vertical stacked dialogue choice strips right above the dialogue text with a left category tag
    ///      and right action line that highlights into a warm cream-gold bar with bold black text on
    ///      mouse hover or [W]/[S] / [Up]/[Down] selection (Reference Image 2 style).
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(CanvasGroup))]
    public class NpcSpeechBubbleUI : MonoBehaviour
    {
        [Header("Tracking & Auto-Close")]
        [SerializeField] private Transform npcTarget;
        [SerializeField] private Vector3 headWorldOffset = new Vector3(0f, 3.65f, 0f);
        [SerializeField] private float autoCloseDistanceX = 7.5f;
        [SerializeField] private Vector2 screenMargin = new Vector2(260f, 150f);

        [Header("Animation & Typewriter")]
        [SerializeField] private float popSpeed = 9.5f;
        [SerializeField] private float charsPerSecond = 58f;

        [Header("Legacy Scene References (Preserved for Serialization Safety)")]
        [SerializeField] private TMP_Text speakerText;
        [SerializeField] private TMP_Text bucketBadgeText;
        [SerializeField] private TMP_Text speechLineText;

        private struct ChoiceSpec
        {
            public string tag;
            public string text;
            public UnityAction action;
        }

        private class ChoiceRowView
        {
            public GameObject root;
            public Image bgImage;
            public TMP_Text tagText;
            public TMP_Text bodyText;
            public Button button;
            public ChoiceRowHoverRelay hoverRelay;
            public UnityAction action;
        }

        private class ChoiceRowHoverRelay : MonoBehaviour, IPointerEnterHandler
        {
            public int rowIndex;
            public System.Action<int> onHover;
            public void OnPointerEnter(PointerEventData eventData) => onHover?.Invoke(rowIndex);
        }

        private RectTransform _rect;
        private CanvasGroup _group;
        private Transform _player;

        private bool _builtNewUi;
        private bool _isOpen;
        private float _openProgress;
        private string _fullLine = string.Empty;
        private float _visibleChars;
        private string _bucketSummary = "";

        // New Portrait-Left Dialogue Panel
        private TMP_Text _newSpeakerText;
        private TMP_Text _newBucketText;
        private TMP_Text _newSpeechText;
        private RectTransform _choiceStackRoot;
        private readonly List<ChoiceRowView> _choiceRows = new List<ChoiceRowView>();
        private int _selectedIndex;

        // Choice state
        private UnityAction _onSellAction;
        private UnityAction _onAskFogAction;
        private UnityAction _onLeaveAction;
        private bool _showCh2Identity;
        private UnityAction _onAskIdentityAction;
        private bool _showMissionChoice;
        private string _missionChoiceLine = "";
        private bool _missionCanClaim;
        private UnityAction _onClaimMissionAction;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
            _group = GetComponent<CanvasGroup>();
            CaptureLegacyButtonCallbacks();
            BuildPortraitAndChoiceLayout();
            ApplyInstantClosed();
        }

        private void Start()
        {
            var playerCtrl = FindAnyObjectByType<StrandedAngler.Player.PlayerController2D>();
            if (playerCtrl != null) _player = playerCtrl.transform;
        }

        public void SetPrimaryCallbacks(UnityAction onSell, UnityAction onAskFog, UnityAction onLeave)
        {
            _onSellAction = onSell;
            _onAskFogAction = onAskFog;
            _onLeaveAction = onLeave;
            if (_isOpen) RebuildChoiceRows();
        }

        public void OpenBubble(string speaker, string line, string bucketSummary)
        {
            BuildPortraitAndChoiceLayout();
            _isOpen = true;
            _selectedIndex = 0;
            _bucketSummary = bucketSummary ?? "";

            if (_newSpeakerText != null && !string.IsNullOrEmpty(speaker))
                _newSpeakerText.text = speaker.ToUpperInvariant();
            UpdateBucketSummary(_bucketSummary);
            PlayLine(line);
            RebuildChoiceRows();
            transform.SetAsLastSibling();
        }

        public void PlayLine(string line)
        {
            _fullLine = line ?? string.Empty;
            _visibleChars = 0f;
            if (_newSpeechText != null)
            {
                _newSpeechText.text = _fullLine;
                _newSpeechText.maxVisibleCharacters = 0;
            }
        }

        public void UpdateBucketSummary(string summary)
        {
            _bucketSummary = summary ?? "";
            if (_newBucketText != null) _newBucketText.text = _bucketSummary;
            if (_isOpen) RebuildChoiceRows();
        }

        public void CloseBubble()
        {
            _isOpen = false;
        }

        public void ConfigureChapter2IdentityButton(bool show, UnityAction onClickIdentity)
        {
            _showCh2Identity = show;
            _onAskIdentityAction = onClickIdentity;
            if (_isOpen) RebuildChoiceRows();
        }

        public void ConfigureWandererMissionStrip(bool show, string summaryText, bool canClaim, string claimLabel, UnityAction onClickClaim)
        {
            _showMissionChoice = show;
            _missionChoiceLine = StripRichTextTags(summaryText);
            _missionCanClaim = canClaim;
            _onClaimMissionAction = onClickClaim;
            if (_isOpen) RebuildChoiceRows();
        }

        private void CaptureLegacyButtonCallbacks()
        {
            Transform inner = transform.Find("BubbleInner");
            if (inner == null) return;
            GameHUDController hud = FindAnyObjectByType<GameHUDController>();
            if (hud != null)
            {
                _onSellAction = hud.OnClickSellBucket;
                _onAskFogAction = hud.OnClickAskWandererLore;
                _onLeaveAction = hud.OnClickCloseWanderer;
            }
        }

        private void BuildPortraitAndChoiceLayout()
        {
            if (_builtNewUi) return;
            _builtNewUi = true;

            // Hide legacy overhead bubble children without breaking scene serialization
            Transform oldInner = transform.Find("BubbleInner");
            if (oldInner != null) oldInner.gameObject.SetActive(false);
            Transform oldTail = transform.Find("BubbleTail");
            if (oldTail != null) oldTail.gameObject.SetActive(false);

            // Re-anchor cleanly at bottom-center (Reference Image 1 + 2 layout!)
            if (_rect != null)
            {
                _rect.anchorMin = new Vector2(0.5f, 0f);
                _rect.anchorMax = new Vector2(0.5f, 0f);
                _rect.pivot = new Vector2(0.5f, 0f);
                _rect.anchoredPosition = new Vector2(0f, 26f);
                _rect.sizeDelta = new Vector2(960f, 166f);
            }

            Image outerBg = GetComponent<Image>();
            if (outerBg != null)
            {
                WildDriftDialogTheme.ApplyRoundedBlackBubble(outerBg);
            }

            // 1. Character Bust Portrait on the LEFT side popping ABOVE the black dialogue bubble!
            GameObject portObj = new GameObject("WandererBustPortrait", typeof(RectTransform), typeof(Image));
            portObj.transform.SetParent(transform, false);
            RectTransform pRt = portObj.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0f, 0f);
            pRt.anchorMax = new Vector2(0f, 0f);
            pRt.pivot = new Vector2(0.5f, 0f);
            pRt.anchoredPosition = new Vector2(138f, 0f);
            pRt.sizeDelta = new Vector2(262f, 312f);
            Image pImg = portObj.GetComponent<Image>();
            pImg.sprite = WildDriftDialogTheme.WandererPortrait;
            pImg.preserveAspect = true;
            pImg.color = pImg.sprite != null ? Color.white : Color.clear;
            pImg.raycastTarget = false;

            // 2. Speaker Name (Top-Left of text area) + Inventory Trade Summary (Top-Right)
            _newSpeakerText = CreateTmp(transform, "NewSpeakerName",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(276f, -24f), new Vector2(360f, 24f),
                "THE MYSTERIOUS WANDERER", 14.5f, TextAlignmentOptions.Left);
            _newSpeakerText.rectTransform.pivot = new Vector2(0f, 0.5f);
            _newSpeakerText.fontStyle = FontStyles.Bold;
            _newSpeakerText.color = WildDriftDialogTheme.GoldAccent;

            _newBucketText = CreateTmp(transform, "NewBucketSummary",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -24f), new Vector2(310f, 24f),
                "", 14f, TextAlignmentOptions.Right);
            _newBucketText.rectTransform.pivot = new Vector2(1f, 0.5f);
            _newBucketText.fontStyle = FontStyles.Bold;
            _newBucketText.color = WildDriftDialogTheme.ChampagneAccent;

            // 3. Crisp White Dialogue Line to the right of the portrait
            _newSpeechText = CreateTmp(transform, "NewSpeechLine",
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(124f, -10f), new Vector2(-304f, -56f),
                "", 20.5f, TextAlignmentOptions.TopLeft);
            _newSpeechText.color = WildDriftDialogTheme.IvoryText;

            // 4. Vertical Stacked Choice List (Reference Image 2!) sitting right ABOVE the right side of the dialogue box
            GameObject stackObj = new GameObject("WandererChoiceStack", typeof(RectTransform));
            stackObj.transform.SetParent(transform, false);
            _choiceStackRoot = stackObj.GetComponent<RectTransform>();
            _choiceStackRoot.anchorMin = new Vector2(1f, 1f);
            _choiceStackRoot.anchorMax = new Vector2(1f, 1f);
            _choiceStackRoot.pivot = new Vector2(1f, 0f);
            _choiceStackRoot.anchoredPosition = new Vector2(-12f, 14f);
            _choiceStackRoot.sizeDelta = new Vector2(676f, 220f);

            VerticalLayoutGroup vlg = stackObj.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 2f;
            vlg.childAlignment = TextAnchor.LowerRight;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = stackObj.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        private void RebuildChoiceRows()
        {
            if (_choiceStackRoot == null) return;

            var specs = new List<ChoiceSpec>(5);

            // 1. Trade / Sell Unlocked Catches
            string tradeLine = string.IsNullOrEmpty(_bucketSummary)
                ? "Sell my unlocked catches from the inventory."
                : $"Sell my unlocked catches.  [{_bucketSummary}]";
            specs.Add(new ChoiceSpec
            {
                tag = "Trade",
                text = tradeLine,
                action = () => _onSellAction?.Invoke()
            });

            // 2. Story Mode Wanderer Mission Row (Claimable or Active Reminder)
            if (_showMissionChoice && !string.IsNullOrEmpty(_missionChoiceLine))
            {
                specs.Add(new ChoiceSpec
                {
                    tag = _missionCanClaim ? "Claim" : "Mission",
                    text = _missionCanClaim
                        ? $"Hand over my mission catches — {_missionChoiceLine}"
                        : _missionChoiceLine,
                    action = () =>
                    {
                        if (_missionCanClaim && _onClaimMissionAction != null)
                        {
                            _onClaimMissionAction.Invoke();
                        }
                        else
                        {
                            PlayLine("Bring me the fish I asked for, angler... sell them to me and I will reward you handsomely.");
                        }
                    }
                });
            }

            // 3. Ask About the Fog / Lake Lore
            specs.Add(new ChoiceSpec
            {
                tag = "Inquire",
                text = "What is happening to the fog and the fish in this lake?",
                action = () => _onAskFogAction?.Invoke()
            });

            // 4. Chapter 2 One-Time Identity Confrontation
            if (_showCh2Identity && _onAskIdentityAction != null)
            {
                specs.Add(new ChoiceSpec
                {
                    tag = "Confront",
                    text = "Who are you, really? Why are you out here in this valley?",
                    action = () => _onAskIdentityAction?.Invoke()
                });
            }

            // 5. Leave Conversation
            specs.Add(new ChoiceSpec
            {
                tag = "Leave",
                text = "I should get back to the pier for now.",
                action = () => _onLeaveAction?.Invoke()
            });

            // Ensure enough row views exist
            while (_choiceRows.Count < specs.Count)
            {
                _choiceRows.Add(CreateChoiceRowView(_choiceRows.Count));
            }

            for (int i = 0; i < _choiceRows.Count; i++)
            {
                ChoiceRowView row = _choiceRows[i];
                if (i < specs.Count)
                {
                    row.root.SetActive(true);
                    row.tagText.text = specs[i].tag;
                    row.bodyText.text = specs[i].text;
                    row.action = specs[i].action;
                    int captured = i;
                    row.button.onClick.RemoveAllListeners();
                    row.button.onClick.AddListener(() => TriggerChoice(captured));
                }
                else
                {
                    row.root.SetActive(false);
                }
            }

            if (_selectedIndex >= specs.Count) _selectedIndex = Mathf.Max(0, specs.Count - 1);
            RefreshRowSelectionVisuals(specs.Count);
        }

        private ChoiceRowView CreateChoiceRowView(int index)
        {
            GameObject go = new GameObject($"ChoiceRow_{index}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(_choiceStackRoot, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.preferredHeight = 46f;
            le.minHeight = 46f;

            Button btn = go.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;

            // Left Category Tag Column (matches Reference Image 2: "Helpful" / "Blunt" / "Bargaining")
            TMP_Text tagTmp = CreateTmp(go.transform, "Tag",
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(18f, 0f), new Vector2(124f, 0f),
                "Option", 17.5f, TextAlignmentOptions.MidlineLeft);
            tagTmp.rectTransform.pivot = new Vector2(0f, 0.5f);

            // Right Dialogue Choice Text Column
            TMP_Text bodyTmp = CreateTmp(go.transform, "Line",
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(72f, 0f), new Vector2(-176f, -6f),
                "", 16.5f, TextAlignmentOptions.MidlineLeft);

            ChoiceRowHoverRelay relay = go.AddComponent<ChoiceRowHoverRelay>();
            relay.rowIndex = index;
            relay.onHover = SetSelectedIndex;

            return new ChoiceRowView
            {
                root = go,
                bgImage = go.GetComponent<Image>(),
                tagText = tagTmp,
                bodyText = bodyTmp,
                button = btn,
                hoverRelay = relay
            };
        }

        private void SetSelectedIndex(int idx)
        {
            int activeCount = GetActiveChoiceCount();
            if (activeCount <= 0) return;
            _selectedIndex = Mathf.Clamp(idx, 0, activeCount - 1);
            RefreshRowSelectionVisuals(activeCount);
        }

        private void RefreshRowSelectionVisuals(int activeCount)
        {
            for (int i = 0; i < activeCount && i < _choiceRows.Count; i++)
            {
                ChoiceRowView row = _choiceRows[i];
                WildDriftDialogTheme.ApplyChoiceRowVisual(row.bgImage, row.tagText, row.bodyText, i == _selectedIndex);
            }
        }

        private void TriggerChoice(int idx)
        {
            if (!_isOpen || idx < 0 || idx >= _choiceRows.Count) return;
            if (!_choiceRows[idx].root.activeSelf) return;
            _selectedIndex = idx;
            RefreshRowSelectionVisuals(GetActiveChoiceCount());
            _choiceRows[idx].action?.Invoke();
        }

        private int GetActiveChoiceCount()
        {
            int count = 0;
            for (int i = 0; i < _choiceRows.Count; i++)
                if (_choiceRows[i].root.activeSelf) count++;
            return count;
        }

        private void Update()
        {
            if (!_isOpen) return;

            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            int count = GetActiveChoiceCount();
            if (count > 0)
            {
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)
                {
                    _selectedIndex = (_selectedIndex - 1 + count) % count;
                    RefreshRowSelectionVisuals(count);
                }
                else if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)
                {
                    _selectedIndex = (_selectedIndex + 1) % count;
                    RefreshRowSelectionVisuals(count);
                }
                else if (kb.enterKey.wasPressedThisFrame)
                {
                    TriggerChoice(_selectedIndex);
                }
            }
        }

        private void LateUpdate()
        {
            if (_isOpen && _player != null && npcTarget != null)
            {
                float dist = Mathf.Abs(_player.position.x - npcTarget.position.x);
                if (dist > autoCloseDistanceX)
                {
                    _isOpen = false;
                }
            }

            float target = _isOpen ? 1f : 0f;
            _openProgress = Mathf.MoveTowards(_openProgress, target, Time.unscaledDeltaTime * popSpeed);

            _group.alpha = Mathf.SmoothStep(0f, 1f, _openProgress);
            bool interactive = _isOpen && _openProgress > 0.5f;
            _group.interactable = interactive;
            _group.blocksRaycasts = interactive;

            if (_rect != null)
            {
                float slideY = Mathf.Lerp(-28f, 26f, Mathf.SmoothStep(0f, 1f, _openProgress));
                _rect.anchoredPosition = new Vector2(0f, slideY);
                _rect.localScale = Vector3.one;
            }

            if (_openProgress <= 0.001f) return;

            // Smooth typewriter text reveal
            if (_newSpeechText != null && _visibleChars < _fullLine.Length)
            {
                _visibleChars = Mathf.Min(_fullLine.Length, _visibleChars + Time.unscaledDeltaTime * charsPerSecond);
                _newSpeechText.maxVisibleCharacters = Mathf.FloorToInt(_visibleChars);
            }
        }

        private void ApplyInstantClosed()
        {
            _isOpen = false;
            _openProgress = 0f;
            if (_group != null)
            {
                _group.alpha = 0f;
                _group.interactable = false;
                _group.blocksRaycasts = false;
            }
        }

        private static string StripRichTextTags(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder(s.Length);
            bool inTag = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '<') { inTag = true; continue; }
                if (c == '>') { inTag = false; continue; }
                if (!inTag) sb.Append(c);
            }
            return sb.ToString();
        }

        private static TMP_Text CreateTmp(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size,
            string text, float fontSize, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            TMP_Text tmp = go.GetComponent<TextMeshProUGUI>();
            if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
                tmp.font = TMP_Settings.defaultFontAsset;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = WildDriftDialogTheme.IvoryText;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
