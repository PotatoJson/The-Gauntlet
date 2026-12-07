using UnityEngine;
using UnityEngine.UI;
using TMPro; // Required for the text labels
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public class GameplaySettingsManager : MonoBehaviour
{
    [Header("Mouse Settings")]
    [SerializeField] private Slider mouseSlider;
    [SerializeField] private TextMeshProUGUI mouseValueText;

    [Header("Controller Settings")]
    [SerializeField] private Slider controllerSlider;
    [SerializeField] private TextMeshProUGUI controllerValueText;

    [Header("Motion")]
    [SerializeField] private Toggle reduceMotionToggle;

    [Header("Tutorial hints (KeyHints.Enabled)")]
    [SerializeField] private Toggle tutorialHintsToggle;

    [Header("Sizes: small, medium, large (UiSize)")]
    [SerializeField] private Slider statusSizeSlider;       // what's over enemies' heads
    [SerializeField] private TextMeshProUGUI statusSizeText;
    [SerializeField] private Slider healthBarSizeSlider;    // enemies' health bars
    [SerializeField] private TextMeshProUGUI healthBarSizeText;
    [SerializeField] private Slider subtitleSizeSlider;     // the story's words
    [SerializeField] private TextMeshProUGUI subtitleSizeText;
    private static readonly string[] SizeKeys = { "size_small", "size_medium", "size_large" };

    void Start()
    {
        if (reduceMotionToggle != null)
        {
            reduceMotionToggle.SetIsOnWithoutNotify(GauntletScreenFx.ReduceMotion);
            reduceMotionToggle.onValueChanged.AddListener(on => PlayerPrefs.SetInt("ReduceMotion", on ? 1 : 0));
        }

        if (tutorialHintsToggle != null)
        {
            tutorialHintsToggle.SetIsOnWithoutNotify(KeyHints.Enabled);
            tutorialHintsToggle.onValueChanged.AddListener(on => PlayerPrefs.SetInt("TutorialHints", on ? 1 : 0));
        }

        SizeRow(statusSizeSlider, statusSizeText, UiSize.Kind.Status);
        SizeRow(healthBarSizeSlider, healthBarSizeText, UiSize.Kind.HealthBar);
        SizeRow(subtitleSizeSlider, subtitleSizeText, UiSize.Kind.Subtitle);
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;

        // 1. Load saved values (matching PlayerCamera defaults)
        float savedMouse = PlayerPrefs.GetFloat("MouseSensitivity", 1.0f);
        float savedController = PlayerPrefs.GetFloat("ControllerSensitivity", 1f);

        // 2. Initialize UI
        mouseSlider.value = savedMouse;
        controllerSlider.value = savedController;

        UpdateMouseText(savedMouse);
        UpdateControllerText(savedController);

        // 3. Apply to Camera
        ApplyMouseSensitivity(savedMouse);
        ApplyControllerSensitivity(savedController);

        // 4. Set up listeners for real-time updates
        mouseSlider.onValueChanged.AddListener(value => {
            UpdateMouseText(value);
            ApplyMouseSensitivity(value);
        });

        controllerSlider.onValueChanged.AddListener(value => {
            UpdateControllerText(value);
            ApplyControllerSensitivity(value);
        });
    }

    private void OnDestroy() => LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;

    private void OnLocaleChanged(Locale locale)
    {
        ShowSize(statusSizeText, UiSize.Kind.Status);
        ShowSize(healthBarSizeText, UiSize.Kind.HealthBar);
        ShowSize(subtitleSizeText, UiSize.Kind.Subtitle);
    }

    private static void SizeRow(Slider slider, TextMeshProUGUI text, UiSize.Kind kind)
    {
        if (slider == null) return;
        slider.SetValueWithoutNotify(UiSize.Get(kind));
        slider.onValueChanged.AddListener(value =>
        {
            UiSize.Set(kind, Mathf.RoundToInt(value));
            ShowSize(text, kind);
        });
        ShowSize(text, kind);
    }

    private static void ShowSize(TextMeshProUGUI text, UiSize.Kind kind)
    {
        if (text == null) return;
        string key = SizeKeys[UiSize.Get(kind)];
        var entry = LocalizationSettings.StringDatabase.GetTableEntry("UIStrings", key).Entry;
        text.text = entry != null ? entry.GetLocalizedString() : key;
    }

    private void UpdateMouseText(float value)
    {
        // Mouse sensitivity uses small increments (0.001), so show 3 decimal places
        if (mouseValueText != null) mouseValueText.text = value.ToString("F2");
    }

    private void UpdateControllerText(float value)
    {
        // Controller sensitivity is a larger multiplier, show 1 decimal place
        if (controllerValueText != null) controllerValueText.text = value.ToString("F1");
    }

    public void ApplyMouseSensitivity(float value)
    {
        if (PlayerCamera.Instance != null)
        {
            PlayerCamera.Instance.SetMouseSensitivity(value);
            PlayerPrefs.SetFloat("MouseSensitivity", value);
        }
    }

    public void ApplyControllerSensitivity(float value)
    {
        if (PlayerCamera.Instance != null)
        {
            PlayerCamera.Instance.controllerSensitivityMultiplier = value;
            PlayerPrefs.SetFloat("ControllerSensitivity", value);
        }
    }
}