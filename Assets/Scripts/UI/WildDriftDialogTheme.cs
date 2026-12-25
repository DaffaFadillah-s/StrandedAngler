using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Shared indie RPG dialogue & choice UI theme:
    ///   - Sleek rounded matte-black dialogue bubble with large character bust portrait
    ///     popping up cleanly on the LEFT side (Reference Image 1 style) + white bottom caret.
    ///   - Vertical stacked choice rows with left category tag + right dialogue option line,
    ///     lighting up into a warm cream-gold bar with bold black text on hover/select (Reference Image 2 style).
    ///   - Cozy handcrafted parchment field-guide card for tutorials & carved wood prompts.
    /// </summary>
    public static class WildDriftDialogTheme
    {
        private static Sprite _roundedBlackBubble;
        private static Sprite _downCaret;
        private static Sprite _choiceRowSelected;
        private static Sprite _choiceRowNormal;
        private static Sprite _travelerPortrait;
        private static Sprite _wandererPortrait;

        private static Sprite _travelerFrame;
        private static Sprite _wandererFrame;
        private static Sprite _narrativeFrame;
        private static Sprite _instructionFrame;
        private static Sprite _promptFrame;
        private static Sprite _craftedButton;
        private static Sprite _wandererTail;

        // Clean Cohesive Palette (Zero Muddy/Dirty Green!)
        public static readonly Color IvoryText          = new Color(0.98f, 0.98f, 0.99f, 1f);
        public static readonly Color NarrativeIvory     = new Color(0.95f, 0.95f, 0.97f, 1f);
        public static readonly Color WandererIvory      = new Color(0.96f, 0.96f, 0.98f, 1f);
        public static readonly Color ParchmentInk       = new Color(0.16f, 0.11f, 0.08f, 1f);
        public static readonly Color ParchmentSubInk    = new Color(0.38f, 0.27f, 0.19f, 1f);

        public static readonly Color GoldAccent         = new Color(0.95f, 0.80f, 0.44f, 1f);
        public static readonly Color LavenderAccent     = new Color(0.86f, 0.80f, 0.95f, 1f);
        public static readonly Color ChampagneAccent    = new Color(0.88f, 0.78f, 0.56f, 1f);

        // Reference Image 2 Choice Row Colors
        public static readonly Color ChoiceTagUnselected  = new Color(0.76f, 0.86f, 0.48f, 1f); // Soft readable sage-gold tag on dark row
        public static readonly Color ChoiceTextUnselected = new Color(0.93f, 0.93f, 0.95f, 1f);
        public static readonly Color ChoiceTagSelected    = new Color(0.06f, 0.06f, 0.07f, 1f); // Bold pitch-black on warm cream bar
        public static readonly Color ChoiceTextSelected   = new Color(0.06f, 0.06f, 0.07f, 1f);

        public static readonly Color BtnGoldFill        = new Color(0.92f, 0.74f, 0.34f, 1f);
        public static readonly Color BtnGoldText        = new Color(0.10f, 0.08f, 0.06f, 1f);

        public static readonly Color BtnWoodFill        = new Color(0.42f, 0.29f, 0.21f, 1f);
        public static readonly Color BtnWoodText        = new Color(0.98f, 0.95f, 0.88f, 1f);

        public static readonly Color BtnTwilightFill    = new Color(0.36f, 0.28f, 0.54f, 1f);
        public static readonly Color BtnTwilightText    = new Color(0.98f, 0.96f, 0.92f, 1f);

        public static readonly Color BtnSlateFill       = new Color(0.20f, 0.22f, 0.30f, 1f);
        public static readonly Color BtnSlateText       = new Color(0.95f, 0.95f, 0.97f, 1f);

        public static readonly Color BtnCrimsonFill     = new Color(0.76f, 0.24f, 0.28f, 1f);
        public static readonly Color BtnCrimsonText     = new Color(0.99f, 0.97f, 0.94f, 1f);

        public static Sprite RoundedBlackBubble => _roundedBlackBubble != null ? _roundedBlackBubble : (_roundedBlackBubble = Resources.Load<Sprite>("UI/UI_SpeechBubble_Black"));
        public static Sprite DownCaret          => _downCaret          != null ? _downCaret          : (_downCaret          = Resources.Load<Sprite>("UI/UI_Caret_Down"));
        public static Sprite ChoiceRowSelected  => _choiceRowSelected  != null ? _choiceRowSelected  : (_choiceRowSelected  = Resources.Load<Sprite>("UI/UI_ChoiceRow_Selected"));
        public static Sprite ChoiceRowNormal    => _choiceRowNormal    != null ? _choiceRowNormal    : (_choiceRowNormal    = Resources.Load<Sprite>("UI/UI_ChoiceRow_Normal"));
        public static Sprite TravelerPortrait   => _travelerPortrait   != null ? _travelerPortrait   : (_travelerPortrait   = Resources.Load<Sprite>("UI/Portrait_Traveler_Bust"));
        public static Sprite WandererPortrait   => _wandererPortrait   != null ? _wandererPortrait   : (_wandererPortrait   = Resources.Load<Sprite>("UI/Portrait_Wanderer_Bust"));

        public static Sprite TravelerFrame      => _travelerFrame      != null ? _travelerFrame      : (_travelerFrame      = Resources.Load<Sprite>("UI/UI_Frame_Traveler"));
        public static Sprite WandererFrame      => _wandererFrame      != null ? _wandererFrame      : (_wandererFrame      = Resources.Load<Sprite>("UI/UI_Frame_Wanderer"));
        public static Sprite NarrativeFrame     => _narrativeFrame     != null ? _narrativeFrame     : (_narrativeFrame     = Resources.Load<Sprite>("UI/UI_Frame_Narrative"));
        public static Sprite InstructionFrame   => _instructionFrame   != null ? _instructionFrame   : (_instructionFrame   = Resources.Load<Sprite>("UI/UI_Frame_Instruction"));
        public static Sprite PromptFrame        => _promptFrame        != null ? _promptFrame        : (_promptFrame        = Resources.Load<Sprite>("UI/UI_Frame_Prompt"));
        public static Sprite CraftedButton      => _craftedButton      != null ? _craftedButton      : (_craftedButton      = Resources.Load<Sprite>("UI/UI_Btn_Crafted"));
        public static Sprite WandererTail       => _wandererTail       != null ? _wandererTail       : (_wandererTail       = Resources.Load<Sprite>("UI/UI_Bubble_Tail_Wanderer"));

        public static void ApplyRoundedBlackBubble(Image img) => ApplySliced(img, RoundedBlackBubble, new Color(0.04f, 0.05f, 0.07f, 0.96f));
        public static void ApplyTravelerFrame(Image img)      => ApplyRoundedBlackBubble(img);
        public static void ApplyWandererFrame(Image img)      => ApplyRoundedBlackBubble(img);
        public static void ApplyNarrativeFrame(Image img)     => ApplyRoundedBlackBubble(img);
        public static void ApplyInstructionFrame(Image img)   => ApplySliced(img, InstructionFrame, new Color(0.96f, 0.91f, 0.81f, 0.99f));
        public static void ApplyPromptFrame(Image img)        => ApplySliced(img, PromptFrame,      new Color(0.13f, 0.09f, 0.07f, 0.95f));

        public static void ApplyCraftedButton(Image img, Color tint)
        {
            if (img == null) return;
            Sprite sp = CraftedButton;
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
            }
            img.color = tint;
        }

        public static void ApplyChoiceRowVisual(Image bgImg, TMP_Text tagTmp, TMP_Text bodyTmp, bool selected)
        {
            if (bgImg != null)
            {
                Sprite sp = selected ? ChoiceRowSelected : ChoiceRowNormal;
                if (sp != null)
                {
                    bgImg.sprite = sp;
                    bgImg.type = Image.Type.Sliced;
                    bgImg.pixelsPerUnitMultiplier = 1f;
                    bgImg.color = Color.white;
                }
                else
                {
                    bgImg.color = selected
                        ? new Color(0.96f, 0.86f, 0.62f, 0.98f)
                        : new Color(0.06f, 0.07f, 0.09f, 0.86f);
                }
            }

            if (tagTmp != null)
            {
                tagTmp.color = selected ? ChoiceTagSelected : ChoiceTagUnselected;
                tagTmp.fontStyle = selected ? FontStyles.Bold : FontStyles.Normal;
            }

            if (bodyTmp != null)
            {
                bodyTmp.color = selected ? ChoiceTextSelected : ChoiceTextUnselected;
                bodyTmp.fontStyle = selected ? FontStyles.Bold : FontStyles.Normal;
            }
        }

        /// <summary>
        /// Builds the sleek rounded-black character dialogue bubble with the character bust portrait
        /// popping cleanly above the left side of the box (Reference Image 1 style) and a crisp white ▼ caret.
        /// </summary>
        public static CanvasGroup BuildPortraitDialogueBox(
            Transform parent,
            string boxName,
            string speakerName,
            Sprite portraitSprite,
            Color speakerAccentColor,
            UnityAction onAdvance,
            out TMP_Text bodyTextOut,
            out Button continueBtnOut,
            out TMP_Text continueHintOut,
            out TMP_Text speakerLabelOut,
            float bottomOffsetY = 26f)
        {
            GameObject box = new GameObject(boxName, typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            box.transform.SetParent(parent, false);
            RectTransform rt = box.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, bottomOffsetY);
            rt.sizeDelta = new Vector2(960f, 162f);
            ApplyRoundedBlackBubble(box.GetComponent<Image>());

            CanvasGroup grp = box.GetComponent<CanvasGroup>();
            Button clickCatcher = box.AddComponent<Button>();
            clickCatcher.transition = Selectable.Transition.None;
            if (onAdvance != null) clickCatcher.onClick.AddListener(onAdvance);

            // Character Bust Portrait on the LEFT side — torso flush with bottom edge, head popping ABOVE the black bubble!
            GameObject portObj = new GameObject("CharacterPortrait", typeof(RectTransform), typeof(Image));
            portObj.transform.SetParent(box.transform, false);
            RectTransform pRt = portObj.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0f, 0f);
            pRt.anchorMax = new Vector2(0f, 0f);
            pRt.pivot = new Vector2(0.5f, 0f);
            pRt.anchoredPosition = new Vector2(138f, 0f);
            pRt.sizeDelta = new Vector2(260f, 304f);
            Image pImg = portObj.GetComponent<Image>();
            pImg.sprite = portraitSprite;
            pImg.preserveAspect = true;
            pImg.color = portraitSprite != null ? Color.white : Color.clear;
            pImg.raycastTarget = false;

            // Subtle clean speaker name above the text on the right
            speakerLabelOut = CreateTmp(box.transform, "SpeakerName",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(124f, -24f), new Vector2(-310f, 24f),
                speakerName, 14f, TextAlignmentOptions.Left);
            speakerLabelOut.fontStyle = FontStyles.Bold;
            speakerLabelOut.color = speakerAccentColor;

            // Main Crisp White Dialogue Text to the right of the portrait
            bodyTextOut = CreateTmp(box.transform, "DialogueLine",
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(124f, -4f), new Vector2(-310f, -66f),
                "", 21.5f, TextAlignmentOptions.MidlineLeft);
            bodyTextOut.color = IvoryText;

            // Minimal white ▼ Continue Caret centered along the bottom edge (just like Reference Image 1!)
            GameObject contObj = new GameObject("ContinueCaretBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            contObj.transform.SetParent(box.transform, false);
            RectTransform cRt = contObj.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0f);
            cRt.anchorMax = new Vector2(0.5f, 0f);
            cRt.pivot = new Vector2(0.5f, 0f);
            cRt.anchoredPosition = new Vector2(118f, 10f);
            cRt.sizeDelta = new Vector2(150f, 26f);
            contObj.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.004f); // Invisible generous click target

            GameObject caretIcon = new GameObject("CaretIcon", typeof(RectTransform), typeof(Image));
            caretIcon.transform.SetParent(contObj.transform, false);
            RectTransform ciRt = caretIcon.GetComponent<RectTransform>();
            ciRt.anchorMin = new Vector2(0.5f, 0.5f);
            ciRt.anchorMax = new Vector2(0.5f, 0.5f);
            ciRt.anchoredPosition = new Vector2(0f, -1f);
            ciRt.sizeDelta = new Vector2(20f, 13f);
            Image ciImg = caretIcon.GetComponent<Image>();
            ciImg.sprite = DownCaret;
            ciImg.preserveAspect = true;
            ciImg.color = Color.white;
            ciImg.raycastTarget = false;

            continueHintOut = CreateTmp(contObj.transform, "CaretHint",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(16f, 0f), new Vector2(96f, 20f),
                "[Space]", 12f, TextAlignmentOptions.Left);
            continueHintOut.color = new Color(0.75f, 0.78f, 0.84f, 0.72f);

            continueBtnOut = contObj.GetComponent<Button>();
            continueBtnOut.transition = Selectable.Transition.None;
            if (onAdvance != null) continueBtnOut.onClick.AddListener(onAdvance);
            contObj.SetActive(false);

            return grp;
        }

        /// <summary>
        /// Builds the matching clean rounded-black narration plaque (top-center, italic white text, white ▼ caret).
        /// </summary>
        public static CanvasGroup BuildMinimalNarrativeBox(
            Transform parent,
            string boxName,
            UnityAction onAdvance,
            out TMP_Text bodyTextOut,
            out Button continueBtnOut,
            out TMP_Text continueHintOut,
            float topOffsetY = -56f)
        {
            GameObject box = new GameObject(boxName, typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            box.transform.SetParent(parent, false);
            RectTransform rt = box.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, topOffsetY);
            rt.sizeDelta = new Vector2(900f, 128f);
            ApplyRoundedBlackBubble(box.GetComponent<Image>());

            CanvasGroup grp = box.GetComponent<CanvasGroup>();
            Button clickCatcher = box.AddComponent<Button>();
            clickCatcher.transition = Selectable.Transition.None;
            if (onAdvance != null) clickCatcher.onClick.AddListener(onAdvance);

            bodyTextOut = CreateTmp(box.transform, "NarrativeText",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(828f, 74f),
                "", 20f, TextAlignmentOptions.Center);
            bodyTextOut.fontStyle = FontStyles.Italic;
            bodyTextOut.color = NarrativeIvory;

            GameObject contObj = new GameObject("ContinueCaretBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            contObj.transform.SetParent(box.transform, false);
            RectTransform cRt = contObj.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0f);
            cRt.anchorMax = new Vector2(0.5f, 0f);
            cRt.pivot = new Vector2(0.5f, 0f);
            cRt.anchoredPosition = new Vector2(0f, 10f);
            cRt.sizeDelta = new Vector2(150f, 24f);
            contObj.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.004f);

            GameObject caretIcon = new GameObject("CaretIcon", typeof(RectTransform), typeof(Image));
            caretIcon.transform.SetParent(contObj.transform, false);
            RectTransform ciRt = caretIcon.GetComponent<RectTransform>();
            ciRt.anchorMin = new Vector2(0.5f, 0.5f);
            ciRt.anchorMax = new Vector2(0.5f, 0.5f);
            ciRt.anchoredPosition = new Vector2(0f, -1f);
            ciRt.sizeDelta = new Vector2(20f, 13f);
            Image ciImg = caretIcon.GetComponent<Image>();
            ciImg.sprite = DownCaret;
            ciImg.preserveAspect = true;
            ciImg.color = Color.white;
            ciImg.raycastTarget = false;

            continueHintOut = CreateTmp(contObj.transform, "CaretHint",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(16f, 0f), new Vector2(96f, 20f),
                "[Space]", 12f, TextAlignmentOptions.Left);
            continueHintOut.color = new Color(0.75f, 0.78f, 0.84f, 0.72f);

            continueBtnOut = contObj.GetComponent<Button>();
            continueBtnOut.transition = Selectable.Transition.None;
            if (onAdvance != null) continueBtnOut.onClick.AddListener(onAdvance);
            contObj.SetActive(false);

            return grp;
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
            tmp.color = IvoryText;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void ApplySliced(Image img, Sprite sp, Color fallbackColor)
        {
            if (img == null) return;
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
                img.color = Color.white;
            }
            else
            {
                img.color = fallbackColor;
            }
        }
    }
}
