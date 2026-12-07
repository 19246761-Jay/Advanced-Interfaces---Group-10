using BSLRecognition;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System.Collections;

/// <summary>Builds a small in-headset panel for collecting labelled pose samples.</summary>
public sealed class BSLPoseCapturePanel : MonoBehaviour
{
    [SerializeField] private Canvas targetCanvas;
    [SerializeField] private BslGestureRecognizer recognizer;

    private TMP_InputField labelInput;
    private TMP_Text feedbackText;
    private float showFeedbackUntil;
    [SerializeField]
    private string[] presetLabels =
{
    "GOOD", "LETTER C", "FIVE"
};

    [SerializeField] private float captureDelay = 5f;

    private int selectedLabelIndex;
    private bool isCapturing;
    private Button captureButton;
    private TMP_Text sampleCountText;

    private void Start()
    {
        if (targetCanvas == null)
            targetCanvas = FindFirstObjectByType<Canvas>();

        if (recognizer == null)
            recognizer = FindFirstObjectByType<BslGestureRecognizer>();

        if (targetCanvas == null)
        {
            Debug.LogWarning("BSL pose capture panel: no Canvas was found.", this);
            return;
        }

        BuildPanel(targetCanvas.transform);
    }

    private void Update()
    {
        if (feedbackText == null || isCapturing ||
            Time.unscaledTime < showFeedbackUntil)
            return;

        if (recognizer == null)
            recognizer = FindFirstObjectByType<BslGestureRecognizer>();

        feedbackText.text = recognizer != null && recognizer.HasTrackedPose
            ? "Hand tracked. Hold a pose and tap Capture Sample. Save several variations for each label."
            : "Waiting for hand tracking. Show your signing hand to the headset.";
    }

    private void BuildPanel(Transform parent)
    {
        var panelObject = new GameObject("Pose Capture Panel", typeof(RectTransform), typeof(Image));
        panelObject.transform.SetParent(parent, false);
        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0f, 0f);
        panelRect.anchorMax = new Vector2(1f, 0f);
        panelRect.pivot = new Vector2(0.5f, 0f);
        panelRect.anchoredPosition = new Vector2(0f, 0f);
        panelRect.sizeDelta = new Vector2(0f, 205f);

        Image panelImage = panelObject.GetComponent<Image>();
        panelImage.color = new Color(0.035f, 0.075f, 0.12f, 0.94f);
        panelImage.raycastTarget = false;

        CreateText(panelRect, "Training instructions", "TRAIN A SIGN  •  Enter a label, hold the pose, then capture samples.",
            new Vector2(0.04f, 0.76f), new Vector2(0.96f, 0.98f), 22f,
            new Color(0.92f, 0.97f, 1f), TextAlignmentOptions.Center);

        labelInput = CreateInputField(panelRect);

        RectTransform inputRect = labelInput.GetComponent<RectTransform>();
        inputRect.anchorMin = new Vector2(0.15f, 0.40f);
        inputRect.anchorMax = new Vector2(0.50f, 0.72f);

        CreateButton(panelRect, "<",
            new Vector2(0.04f, 0.40f),
            new Vector2(0.13f, 0.72f),
            () => ChangeLabel(-1));

        CreateButton(panelRect, ">",
            new Vector2(0.52f, 0.40f),
            new Vector2(0.61f, 0.72f),
            () => ChangeLabel(1));

        captureButton = CreateButton(panelRect, "Capture Sample",
            new Vector2(0.64f, 0.40f),
            new Vector2(0.96f, 0.72f),
            CaptureSample);

        if (presetLabels != null && presetLabels.Length > 0)
            labelInput.text = presetLabels[0];

        feedbackText = CreateText(panelRect, "Capture feedback",
            "Waiting for hand tracking. Show your signing hand to the headset.",
            new Vector2(0.04f, 0.02f), new Vector2(0.96f, 0.28f), 17f,
            new Color(0.75f, 0.86f, 0.94f), TextAlignmentOptions.Center);
        feedbackText.textWrappingMode = TextWrappingModes.Normal;
        sampleCountText = CreateText(
            panelRect,
            "Sample Count",
            "",
            new Vector2(0.04f, 0.30f),
            new Vector2(0.96f, 0.40f),
            18f,
            Color.white,
            TextAlignmentOptions.Center);

        labelInput.onValueChanged.AddListener(
            _ => RefreshSampleCount());

        RefreshSampleCount();
    }

    private TMP_InputField CreateInputField(RectTransform parent)
    {
        var fieldObject = new GameObject("Sign Label Input", typeof(RectTransform), typeof(Image));
        fieldObject.transform.SetParent(parent, false);
        fieldObject.SetActive(false);
        RectTransform fieldRect = fieldObject.GetComponent<RectTransform>();
        fieldRect.anchorMin = new Vector2(0.05f, 0.40f);
        fieldRect.anchorMax = new Vector2(0.65f, 0.72f);
        fieldRect.offsetMin = Vector2.zero;
        fieldRect.offsetMax = Vector2.zero;

        Image background = fieldObject.GetComponent<Image>();
        background.color = new Color(0.95f, 0.97f, 1f, 1f);

        var viewportObject = new GameObject("Text Viewport", typeof(RectTransform), typeof(RectMask2D));
        viewportObject.transform.SetParent(fieldObject.transform, false);
        RectTransform viewport = viewportObject.GetComponent<RectTransform>();
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(12f, 5f);
        viewport.offsetMax = new Vector2(-12f, -5f);

        TMP_Text inputText = CreateInputText(viewport, "Input Text", "", new Color(0.08f, 0.12f, 0.18f, 1f));
        TMP_Text placeholder = CreateInputText(viewport, "Placeholder", "Type sign label (e.g. HELLO)",
            new Color(0.35f, 0.42f, 0.5f, 1f));

        TMP_InputField inputField = fieldObject.AddComponent<TMP_InputField>();
        inputField.textViewport = viewport;
        inputField.textComponent = inputText;
        inputField.placeholder = placeholder;
        inputField.targetGraphic = background;
        inputField.lineType = TMP_InputField.LineType.SingleLine;
        inputField.characterLimit = 24;
        inputField.shouldHideMobileInput = false;
        inputField.text = "";
        fieldObject.SetActive(true);
        return inputField;
    }

    private static TMP_Text CreateInputText(Transform parent, string objectName, string value, Color color)
    {
        var textObject = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = 20f;
        text.color = color;
        text.text = value;
        text.alignment = TextAlignmentOptions.Left;
        text.raycastTarget = false;
        return text;
    }

    private Button CreateButton(RectTransform parent, string caption, Vector2 anchorMin, Vector2 anchorMax, UnityEngine.Events.UnityAction onClick)
    {
        var buttonObject = new GameObject(caption, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.1f, 0.58f, 0.78f, 1f);

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(onClick);

        TMP_Text label = CreateText(rect, "Button Label", caption, Vector2.zero, Vector2.one,
            20f, Color.white, TextAlignmentOptions.Center);
        label.raycastTarget = false;
        return button;
    }

    private static TMP_Text CreateText(RectTransform parent, string objectName, string value,
        Vector2 anchorMin, Vector2 anchorMax, float fontSize, Color color, TextAlignmentOptions alignment)
    {
        var textObject = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = fontSize;
        text.color = color;
        text.text = value;
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }

    private void ChangeLabel(int direction)
    {
        if (isCapturing || presetLabels == null ||
            presetLabels.Length == 0)
            return;

        selectedLabelIndex =
            (selectedLabelIndex + direction + presetLabels.Length)
            % presetLabels.Length;

        labelInput.text = presetLabels[selectedLabelIndex];
    }

    private void CaptureSample()
    {
        if (isCapturing)
            return;

        if (recognizer == null)
            recognizer = FindFirstObjectByType<BslGestureRecognizer>();

        if (recognizer == null)
        {
            ShowMessage("The recognizer is not available.");
            return;
        }

        string label = labelInput != null
            ? labelInput.text.Trim()
            : "";

        if (string.IsNullOrWhiteSpace(label))
        {
            ShowMessage("Select or enter a sign label first.");
            return;
        }

        StartCoroutine(CaptureAfterDelay(label));
    }

    private IEnumerator CaptureAfterDelay(string label)
    {
        isCapturing = true;
        captureButton.interactable = false;
        labelInput.interactable = false;

        float remaining = captureDelay;

        while (remaining > 0f)
        {
            feedbackText.text =
                $"Prepare {label} - capturing in " +
                $"{Mathf.CeilToInt(remaining)} seconds...";

            yield return null;
            remaining -= Time.unscaledDeltaTime;
        }

        if (recognizer != null && recognizer.HasTrackedPose)
        {
            recognizer.TryCaptureTemplate(label, out string message);
            ShowMessage(message);
        }
        else
        {
            ShowMessage("Capture failed: no tracked hand. Try again.");
        }

        isCapturing = false;
        captureButton.interactable = true;
        labelInput.interactable = true;
        RefreshSampleCount();
    }
    private void RefreshSampleCount()
    {
        if (sampleCountText == null || labelInput == null)
            return;

        string label = labelInput.text.Trim();

        int count = recognizer != null &&
            !string.IsNullOrWhiteSpace(label)
            ? recognizer.GetTemplateCount(label)
            : 0;

        sampleCountText.text = $"Samples collected: {count}";
    }

    private void ShowMessage(string message)
    {
        if (feedbackText == null)
            return;

        feedbackText.text = message;
        showFeedbackUntil = Time.unscaledTime + 3f;
    }
}
