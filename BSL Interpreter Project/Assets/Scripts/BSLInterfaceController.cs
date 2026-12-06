using BSLRecognition;
using TMPro;
using UnityEngine;

public class BSLInterfaceController : MonoBehaviour
{
    [Header("Interface")]
    public TMP_Text recognisedSignText;
    public TMP_Text confidenceText;
    public TMP_Text statusText;

    [Header("Recognition source")]
    [SerializeField] private BslGestureRecognizer recognizer;

    [System.Serializable]
    public class RecognitionResult
    {
        public string label;
        public float confidence;
        public string status;
    }

    private void OnEnable()
    {
        if (recognizer == null)
            recognizer = FindFirstObjectByType<BslGestureRecognizer>();

        if (recognizer != null)
        {
            recognizer.OnRecognitionJson.RemoveListener(UpdateRecognition);
            recognizer.OnRecognitionJson.AddListener(UpdateRecognition);
        }
    }

    private void Start()
    {
        if (recognizer != null && !string.IsNullOrWhiteSpace(recognizer.CurrentResultJson))
        {
            UpdateRecognition(recognizer.CurrentResultJson);
            return;
        }

        SetWaitingState();
    }

    private void OnDisable()
    {
        if (recognizer != null)
            recognizer.OnRecognitionJson.RemoveListener(UpdateRecognition);
    }

    public void UpdateRecognition(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return;

        RecognitionResult result = JsonUtility.FromJson<RecognitionResult>(json);
        if (result == null)
            return;

        if (recognisedSignText != null)
            recognisedSignText.text = result.label ?? "UNKNOWN";

        if (confidenceText != null)
            confidenceText.text = "Confidence: " + Mathf.RoundToInt(result.confidence * 100) + "%";

        if (statusText != null)
            statusText.text = "Status: " + (result.status ?? "unknown");
    }

    private void SetWaitingState()
    {
        if (recognisedSignText != null)
            recognisedSignText.text = "UNKNOWN";

        if (confidenceText != null)
            confidenceText.text = "Confidence: 0%";

        if (statusText != null)
            statusText.text = "Status: waiting for hand tracking";
    }

#if UNITY_EDITOR
    [ContextMenu("Visual Test/1 - Recognised A")]
    private void TestRecognisedA()
    {
        UpdateRecognition(
            "{\"label\":\"TEST A\",\"confidence\":0.94,\"status\":\"recognised\"}");
    }

    [ContextMenu("Visual Test/2 - Recognised B")]
    private void TestRecognisedB()
    {
        UpdateRecognition(
            "{\"label\":\"TEST B\",\"confidence\":0.87,\"status\":\"recognised\"}");
    }

    [ContextMenu("Visual Test/3 - Unrecognised")]
    private void TestUnrecognised()
    {
        UpdateRecognition(
            "{\"label\":\"UNKNOWN\",\"confidence\":0.25,\"status\":\"unrecognised\"}");
    }

    [ContextMenu("Visual Test/4 - Waiting for tracking")]
    private void TestWaiting()
    {
        UpdateRecognition(
            "{\"label\":\"UNKNOWN\",\"confidence\":0.0,\"status\":\"waiting for hand tracking\"}");
    }
#endif

}
