using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using StrandedAngler.Core;
using StrandedAngler.Data;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Full-screen sleep fade + End-of-Day Summary card shown after resting at the Campfire / Camper Van.
    /// Displays daily catches, coins earned, biggest catch portrait (via FishDatabase),
    /// journal progress, and tomorrow's weather forecast before starting the next day.
    /// </summary>
    public class DaySummaryModalUI : MonoBehaviour
    {
        [SerializeField] private GameController gameController;
        [SerializeField] private FishDatabase fishDatabase;

        private bool _built;
        private bool _isOpen;
        private bool _canConfirm;
        private CanvasGroup _rootGroup;
        private CanvasGroup _cardGroup;
        private TMP_Text _sleepBannerText;
        private TMP_Text _headerText;
        private TMP_Text _statsLeftText;
        private TMP_Text _biggestCatchText;
        private Image _biggestCatchIcon;
        private TMP_Text _forecastText;
        private Button _wakeUpButton;
        private TMP_Text _wakeUpLabel;
        private Coroutine _transitionRoutine;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            if (gameController == null) gameController = FindAnyObjectByType<GameController>();
            if (fishDatabase == null) fishDatabase = FindAnyObjectByType<FishDatabase>();
            EnsureBuilt();
            if (!_isOpen)
            {
                SetInstantHidden();
            }
        }

        private void Update()
        {
            if (!_isOpen || !_canConfirm) return;
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
            {
                OnClickWakeUp();
            }
        }

        public void ShowSummary(DailySummaryReport report)
        {
            if (report == null) return;
            // Activate first so Unity's lazy Awake() runs BEFORE we mark _isOpen = true
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            EnsureBuilt();
            if (gameController == null) gameController = FindAnyObjectByType<GameController>();
            if (fishDatabase == null) fishDatabase = FindAnyObjectByType<FishDatabase>();

            _isOpen = true;
            _canConfirm = false;

            string doneWeather = FormatWeather(report.completedWeather);
            string nextWeather = FormatWeather(report.nextWeather);

            if (_sleepBannerText != null)
                _sleepBannerText.text = $"Resting inside the Camper Van...  (End of Day {report.completedDay})";

            if (_headerText != null)
                _headerText.text = $"DAY {report.completedDay} SUMMARY  —  {doneWeather.ToUpper()}";

            if (_statsLeftText != null)
            {
                _statsLeftText.text =
                    $"<b>TODAY'S JOURNAL</b>\n\n" +
                    $"Fish Caught Today:     <b>{report.fishCaughtToday}</b>\n" +
                    $"Stored in Inventory:   <b>{report.fishKeptToday}</b>  <i>(Total Stored: {report.totalStoredFish})</i>\n" +
                    $"Catch & Released:      <color=#49E29A><b>{report.fishReleasedToday}</b></color>\n" +
                    $"Fish Sold Today:       <b>{report.fishSoldToday}</b>\n\n" +
                    $"Coins Earned Today:    <color=#F5D76E><b>+{report.coinsEarnedToday}g</b></color>\n" +
                    $"Total Coins:           <b>{report.totalCoins}g</b>\n\n" +
                    $"Species Discovered:    <color=#7CC6FE><b>{report.discoveredSpeciesCount} / {Mathf.Max(1, report.totalSpeciesCount)}</b></color>";
            }

            bool hasBiggest = !string.IsNullOrEmpty(report.biggestCatchSpeciesId) && report.biggestCatchWeightKg > 0.01f;
            if (_biggestCatchIcon != null)
            {
                Sprite sp = hasBiggest && fishDatabase != null
                    ? fishDatabase.GetRepresentativeIcon(report.biggestCatchSpeciesId)
                    : null;
                _biggestCatchIcon.sprite = sp;
                _biggestCatchIcon.enabled = sp != null;
            }
            if (_biggestCatchText != null)
            {
                _biggestCatchText.text = hasBiggest
                    ? $"<b>BIGGEST CATCH TODAY</b>\n<color=#7CC6FE>{report.biggestCatchName}</color>\n<b>{report.biggestCatchWeightKg:0.00} kg</b>"
                    : "<b>BIGGEST CATCH TODAY</b>\n<color=#8E9BB0>No fish caught today.\nTry casting at the pier tomorrow!</color>";
            }

            if (_forecastText != null)
            {
                _forecastText.text =
                    $"<b>TOMORROW — DAY {report.nextDay} FORECAST:</b>  <color=#7CC6FE>{nextWeather}</color>   |   Lake Haze: <b>{report.lakeHazePercent}%</b>";
            }

            if (_wakeUpLabel != null)
                _wakeUpLabel.text = $"Wake Up — Start Day {report.nextDay}  [Space]";

            transform.SetAsLastSibling();

            if (_transitionRoutine != null) StopCoroutine(_transitionRoutine);
            _transitionRoutine = StartCoroutine(SleepFadeInCoroutine());
        }

        public void ForceClose()
        {
            if (_transitionRoutine != null)
            {
                StopCoroutine(_transitionRoutine);
                _transitionRoutine = null;
            }
            SetInstantHidden();
            gameObject.SetActive(false);
        }

        public void OnClickWakeUp()
        {
            if (!_isOpen || !_canConfirm) return;
            _canConfirm = false;
            if (_transitionRoutine != null) StopCoroutine(_transitionRoutine);
            _transitionRoutine = StartCoroutine(WakeUpFadeOutCoroutine());
        }

        private IEnumerator SleepFadeInCoroutine()
        {
            _isOpen = true;
            _rootGroup.alpha = 0f;
            _rootGroup.interactable = true;
            _rootGroup.blocksRaycasts = true;
            _cardGroup.alpha = 0f;
            _cardGroup.interactable = false;
            _cardGroup.blocksRaycasts = false;
            if (_sleepBannerText != null) _sleepBannerText.gameObject.SetActive(true);

            // 1. Smoothly fade screen to cozy night-black as you fall asleep in the Camper Van (0.50s)
            float t = 0f;
            while (t < 0.50f)
            {
                t += Time.unscaledDeltaTime;
                _rootGroup.alpha = Mathf.SmoothStep(0f, 1f, t / 0.50f);
                yield return null;
            }
            _rootGroup.alpha = 1f;

            // Brief restful beat
            yield return new WaitForSecondsRealtime(0.30f);

            // 2. Smoothly reveal the End-of-Day Summary card (0.38s)
            t = 0f;
            while (t < 0.38f)
            {
                t += Time.unscaledDeltaTime;
                _cardGroup.alpha = Mathf.SmoothStep(0f, 1f, t / 0.38f);
                yield return null;
            }
            _cardGroup.alpha = 1f;
            _cardGroup.interactable = true;
            _cardGroup.blocksRaycasts = true;
            _canConfirm = true;
        }

        private IEnumerator WakeUpFadeOutCoroutine()
        {
            // Fade card out first, advance into the new day while dark, then fade back into the lakeside!
            float t = 0f;
            while (t < 0.25f)
            {
                t += Time.unscaledDeltaTime;
                _cardGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, t / 0.25f);
                yield return null;
            }
            _cardGroup.alpha = 0f;

            if (gameController == null) gameController = FindAnyObjectByType<GameController>();
            gameController?.ConfirmWakeUpForNextDay();

            if (_sleepBannerText != null) _sleepBannerText.text = "A new morning breaks over the forest...";
            yield return new WaitForSecondsRealtime(0.25f);

            t = 0f;
            while (t < 0.50f)
            {
                t += Time.unscaledDeltaTime;
                _rootGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, t / 0.50f);
                yield return null;
            }

            SetInstantHidden();
            gameObject.SetActive(false);
        }

        private void SetInstantHidden()
        {
            _isOpen = false;
            _canConfirm = false;
            if (_rootGroup != null)
            {
                _rootGroup.alpha = 0f;
                _rootGroup.interactable = false;
                _rootGroup.blocksRaycasts = false;
            }
            if (_cardGroup != null) _cardGroup.alpha = 0f;
        }

        private static string FormatWeather(WeatherType weather)
        {
            return weather switch
            {
                WeatherType.Autumn => "Autumn",
                WeatherType.Snow => "Snowfall",
                WeatherType.Rainstorm => "Rainstorm",
                _ => weather.ToString()
            };
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            RectTransform rt = GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }

            Image backdrop = GetComponent<Image>();
            if (backdrop == null) backdrop = gameObject.AddComponent<Image>();
            backdrop.color = new Color(0.03f, 0.04f, 0.09f, 0.94f);

            _rootGroup = GetComponent<CanvasGroup>();
            if (_rootGroup == null) _rootGroup = gameObject.AddComponent<CanvasGroup>();

            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            _sleepBannerText = CreateTmp(transform, "SleepBanner",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 286f), new Vector2(820f, 34f),
                "Resting inside the Camper Van...", 18, TextAlignmentOptions.Center);
            _sleepBannerText.color = new Color(0.76f, 0.84f, 0.96f, 0.90f);
            _sleepBannerText.fontStyle = FontStyles.Italic;

            // Main Summary Card
            GameObject card = new GameObject("SummaryCard", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            card.transform.SetParent(transform, false);
            RectTransform cRt = card.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0.5f);
            cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.anchoredPosition = new Vector2(0f, -10f);
            cRt.sizeDelta = new Vector2(820f, 500f);
            card.GetComponent<Image>().color = new Color(0.07f, 0.09f, 0.21f, 0.98f);
            _cardGroup = card.GetComponent<CanvasGroup>();

            // Gold top accent line
            GameObject topBar = new GameObject("TopAccent", typeof(RectTransform), typeof(Image));
            topBar.transform.SetParent(card.transform, false);
            RectTransform tbRt = topBar.GetComponent<RectTransform>();
            tbRt.anchorMin = new Vector2(0f, 1f);
            tbRt.anchorMax = new Vector2(1f, 1f);
            tbRt.pivot = new Vector2(0.5f, 1f);
            tbRt.anchoredPosition = Vector2.zero;
            tbRt.sizeDelta = new Vector2(0f, 6f);
            topBar.GetComponent<Image>().color = new Color(0.95f, 0.78f, 0.34f, 1f);

            _headerText = CreateTmp(card.transform, "SummaryHeader",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(760f, 42f),
                "DAY 1 SUMMARY", 27, TextAlignmentOptions.Center);
            _headerText.fontStyle = FontStyles.Bold;
            _headerText.color = new Color(0.96f, 0.82f, 0.42f, 1f);

            // Left stats column
            _statsLeftText = CreateTmp(card.transform, "StatsLeft",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-150f, 12f), new Vector2(430f, 286f),
                "", 18, TextAlignmentOptions.TopLeft);

            // Right Biggest Catch showcase box
            GameObject catchBox = new GameObject("BiggestCatchBox", typeof(RectTransform), typeof(Image));
            catchBox.transform.SetParent(card.transform, false);
            RectTransform cbRt = catchBox.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(0.5f, 0.5f);
            cbRt.anchorMax = new Vector2(0.5f, 0.5f);
            cbRt.anchoredPosition = new Vector2(215f, 22f);
            cbRt.sizeDelta = new Vector2(280f, 250f);
            catchBox.GetComponent<Image>().color = new Color(0.04f, 0.06f, 0.14f, 0.92f);

            GameObject iconObj = new GameObject("BiggestCatchIcon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(catchBox.transform, false);
            RectTransform iRt = iconObj.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0.5f, 0.62f);
            iRt.anchorMax = new Vector2(0.5f, 0.62f);
            iRt.sizeDelta = new Vector2(190f, 118f);
            _biggestCatchIcon = iconObj.GetComponent<Image>();
            _biggestCatchIcon.preserveAspect = true;
            _biggestCatchIcon.raycastTarget = false;

            _biggestCatchText = CreateTmp(catchBox.transform, "BiggestCatchText",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(256f, 88f),
                "", 15, TextAlignmentOptions.Center);

            // Forecast banner
            _forecastText = CreateTmp(card.transform, "ForecastText",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 100f), new Vector2(760f, 34f),
                "", 17, TextAlignmentOptions.Center);

            // Wake Up Button
            GameObject btnObj = new GameObject("WakeUpBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(card.transform, false);
            RectTransform bRt = btnObj.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0.5f, 0f);
            bRt.anchorMax = new Vector2(0.5f, 0f);
            bRt.anchoredPosition = new Vector2(0f, 44f);
            bRt.sizeDelta = new Vector2(360f, 50f);
            btnObj.GetComponent<Image>().color = new Color(0.29f, 0.89f, 0.60f, 1f);

            _wakeUpLabel = CreateTmp(btnObj.transform, "Label", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                "Wake Up — Start Next Day", 19, TextAlignmentOptions.Center);
            _wakeUpLabel.color = new Color(0.05f, 0.06f, 0.14f, 1f);
            _wakeUpLabel.fontStyle = FontStyles.Bold;
            _wakeUpLabel.raycastTarget = false;

            _wakeUpButton = btnObj.GetComponent<Button>();
            _wakeUpButton.onClick.AddListener(OnClickWakeUp);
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
            tmp.color = new Color(0.96f, 0.94f, 0.90f, 1f);
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
