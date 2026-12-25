using TMPro;
using UnityEngine;
using UnityEngine.UI;
using StrandedAngler.Core;
using StrandedAngler.World;

namespace StrandedAngler.UI
{
    /// <summary>
    /// Standalone Settings window controller accessible from the 3-line Hamburger dropdown.
    /// Provides Master Volume slider, Atmosphere/Fog FX toggle, Auto Day-Cycle toggle,
    /// and a two-step safe Reset Save Data button for clean playtesting.
    /// </summary>
    public class SettingsPanelUI : MonoBehaviour
    {
        private const string PrefMasterVol = "WildDrift_MasterVolume";
        private const string PrefAtmosphereFx = "WildDrift_AtmosphereFx";
        private const string PrefAutoDay = "WildDrift_AutoDayCycle";

        [Header("References")]
        [SerializeField] private GameController gameController;
        [SerializeField] private DayWeatherFSM dayWeatherFsm;
        [SerializeField] private GameObject fogParallaxRoot;
        [SerializeField] private GameHUDController hudController;

        [Header("UI Controls")]
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private TMP_Text volumeValueText;
        [SerializeField] private TMP_Text atmosphereBtnLabel;
        [SerializeField] private TMP_Text autoDayBtnLabel;
        [SerializeField] private Image resetSaveButtonBg;
        [SerializeField] private TMP_Text resetSaveBtnLabel;
        [SerializeField] private TMP_Text settingsStatusText;
        [SerializeField] private Button backToDashboardButton;

        private bool _atmosphereOn = true;
        private bool _autoDayOn = true;
        private bool _resetArmed;
        private float _resetArmTimer;

        private static readonly Color ResetNormalColor = new Color(0.58f, 0.28f, 0.24f, 1f);
        private static readonly Color ResetArmedColor = new Color(0.92f, 0.24f, 0.24f, 1f);

        private void Start()
        {
            if (hudController == null) hudController = FindAnyObjectByType<GameHUDController>();
            EnsureBackToDashboardButton();

            float vol = PlayerPrefs.GetFloat(PrefMasterVol, 0.85f);
            _atmosphereOn = PlayerPrefs.GetInt(PrefAtmosphereFx, 1) == 1;
            _autoDayOn = PlayerPrefs.GetInt(PrefAutoDay, 1) == 1;

            if (volumeSlider != null)
            {
                volumeSlider.SetValueWithoutNotify(vol);
                volumeSlider.onValueChanged.AddListener(OnVolumeSliderChanged);
            }

            ApplyVolume(vol);
            ApplyAtmosphere(_atmosphereOn);
            ApplyAutoDay(_autoDayOn);
            DisarmReset();
        }

        private void Update()
        {
            if (!_resetArmed) return;
            _resetArmTimer -= Time.unscaledDeltaTime;
            if (_resetArmTimer <= 0f)
            {
                DisarmReset();
            }
        }

        public void OnPanelOpened()
        {
            EnsureBackToDashboardButton();
            DisarmReset();
            if (settingsStatusText != null)
                settingsStatusText.text = "Adjust audio, atmosphere, or reset test progress safely.";
        }

        public void OnClickBackToDashboard()
        {
            if (hudController == null) hudController = FindAnyObjectByType<GameHUDController>();
            hudController?.OnClickReturnToDashboard();
        }

        private void EnsureBackToDashboardButton()
        {
            if (hudController == null) hudController = FindAnyObjectByType<GameHUDController>();

            Transform closeT = transform.Find("CloseSettingsBtn");
            if (closeT != null)
            {
                RectTransform closeRt = closeT.GetComponent<RectTransform>();
                if (closeRt != null)
                {
                    closeRt.anchoredPosition = new Vector2(138f, -198f);
                    closeRt.sizeDelta = new Vector2(210f, 44f);
                }
            }

            if (backToDashboardButton == null)
            {
                Transform existing = transform.Find("BackToDashboardBtn");
                if (existing != null)
                {
                    backToDashboardButton = existing.GetComponent<Button>();
                }
                else
                {
                    GameObject btnObj = new GameObject("BackToDashboardBtn", typeof(RectTransform), typeof(Image), typeof(Button));
                    btnObj.transform.SetParent(transform, false);
                    RectTransform bRt = btnObj.GetComponent<RectTransform>();
                    bRt.anchorMin = new Vector2(0.5f, 0.5f);
                    bRt.anchorMax = new Vector2(0.5f, 0.5f);
                    bRt.anchoredPosition = new Vector2(-132f, -198f);
                    bRt.sizeDelta = new Vector2(246f, 44f);
                    btnObj.GetComponent<Image>().color = new Color(0.22f, 0.34f, 0.54f, 1f);

                    GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                    lblObj.transform.SetParent(btnObj.transform, false);
                    RectTransform lRt = lblObj.GetComponent<RectTransform>();
                    lRt.anchorMin = Vector2.zero;
                    lRt.anchorMax = Vector2.one;
                    lRt.offsetMin = Vector2.zero;
                    lRt.offsetMax = Vector2.zero;
                    TMP_Text tmp = lblObj.GetComponent<TextMeshProUGUI>();
                    if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
                        tmp.font = TMP_Settings.defaultFontAsset;
                    tmp.text = "Back to Dashboard";
                    tmp.fontSize = 18;
                    tmp.fontStyle = FontStyles.Bold;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.color = new Color(0.96f, 0.94f, 0.90f, 1f);
                    tmp.raycastTarget = false;

                    backToDashboardButton = btnObj.GetComponent<Button>();
                }
            }

            if (backToDashboardButton != null && backToDashboardButton.onClick.GetPersistentEventCount() == 0)
            {
                backToDashboardButton.onClick.RemoveListener(OnClickBackToDashboard);
                backToDashboardButton.onClick.AddListener(OnClickBackToDashboard);
            }
        }

        public void OnVolumeSliderChanged(float value)
        {
            ApplyVolume(value);
            PlayerPrefs.SetFloat(PrefMasterVol, value);
            PlayerPrefs.Save();
        }

        public void OnClickToggleAtmosphere()
        {
            _atmosphereOn = !_atmosphereOn;
            ApplyAtmosphere(_atmosphereOn);
            PlayerPrefs.SetInt(PrefAtmosphereFx, _atmosphereOn ? 1 : 0);
            PlayerPrefs.Save();
            if (settingsStatusText != null)
                settingsStatusText.text = _atmosphereOn ? "Lake fog & atmosphere effects enabled." : "Lake fog overlay hidden for clearer visibility.";
        }

        public void OnClickToggleAutoDay()
        {
            _autoDayOn = !_autoDayOn;
            ApplyAutoDay(_autoDayOn);
            PlayerPrefs.SetInt(PrefAutoDay, _autoDayOn ? 1 : 0);
            PlayerPrefs.Save();
            if (settingsStatusText != null)
                settingsStatusText.text = _autoDayOn ? "Days advance automatically every 3 minutes." : "Manual days only — rest at Campfire/Van to advance.";
        }

        public void OnClickResetSaveData()
        {
            if (!_resetArmed)
            {
                _resetArmed = true;
                _resetArmTimer = 4f;
                if (resetSaveButtonBg != null) resetSaveButtonBg.color = ResetArmedColor;
                if (resetSaveBtnLabel != null) resetSaveBtnLabel.text = "Confirm Reset? (Click Again)";
                if (settingsStatusText != null)
                    settingsStatusText.text = "<color=#FF9E80>Click Reset again within 4s to wipe coins, rods, and journal back to Day 1.</color>";
                return;
            }

            DisarmReset();
            if (gameController != null)
            {
                gameController.ResetAllSaveData();
            }
            if (settingsStatusText != null)
            {
                settingsStatusText.text = "<color=#49E29A>Save data reset! Back to Day 1 with Starter Driftwood Rod (10% Luck, 18% Bar).</color>";
            }
        }

        private void ApplyVolume(float value)
        {
            float clamped = Mathf.Clamp01(value);
            AudioListener.volume = clamped;
            if (volumeValueText != null)
                volumeValueText.text = $"Master Volume: {Mathf.RoundToInt(clamped * 100f)}%";
        }

        private void ApplyAtmosphere(bool enabled)
        {
            if (fogParallaxRoot != null) fogParallaxRoot.SetActive(enabled);
            if (atmosphereBtnLabel != null)
                atmosphereBtnLabel.text = enabled ? "Atmosphere & Fog FX: ON" : "Atmosphere & Fog FX: OFF";
        }

        private void ApplyAutoDay(bool enabled)
        {
            if (dayWeatherFsm != null) dayWeatherFsm.AutoAdvanceDays = enabled;
            if (autoDayBtnLabel != null)
                autoDayBtnLabel.text = enabled ? "Day/Night Cycle: ON (Sleep for Next Day)" : "Day/Night Cycle: PAUSED";
        }

        private void DisarmReset()
        {
            _resetArmed = false;
            _resetArmTimer = 0f;
            if (resetSaveButtonBg != null) resetSaveButtonBg.color = ResetNormalColor;
            if (resetSaveBtnLabel != null) resetSaveBtnLabel.text = "Reset Save Data";
        }
    }
}
