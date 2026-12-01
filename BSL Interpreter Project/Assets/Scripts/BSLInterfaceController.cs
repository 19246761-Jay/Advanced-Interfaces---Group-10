using UnityEngine;
using TMPro;

public class BSLInterfaceController : MonoBehaviour
{
    // References to interface text elements
    public TMP_Text recognisedSignText;
    public TMP_Text confidenceText;
    public TMP_Text statusText;

    // Structure JSON recognition format
    [System.Serializable]
    public class RecognitionResult
    {
        public string label;
        public float confidence;
        public string status;
    }

    // Mock recognition results for testing w/o the model
    private string[] testResults =
    {
        "{\"label\":\"A\",\"confidence\":0.94,\"status\":\"Recognised\"}",
        "{\"label\":\"B\",\"confidence\":0.87,\"status\":\"Recognised\"}",
        "{\"label\":\"C\",\"confidence\":0.98,\"status\":\"Recognised\"}",
        "{\"label\":\"D\",\"confidence\":0.92,\"status\":\"Recognised\"}",
        "{\"label\":\"-\",\"confidence\":0.0,\"status\":\"Waiting for sign\"}"
    };

    private int currentSignIndex = 0;

    void Start()
    {
        // Simulate a new recognition result every 3 secs
        InvokeRepeating(nameof(ShowNextSign), 0f, 3f);
    }

    void ShowNextSign()
    {
        // Send the next mock JSON result to the interface
        UpdateRecognition(testResults[currentSignIndex]);

        // Return to the beginning after the final result
        currentSignIndex = (currentSignIndex + 1) % testResults.Length;
    }

    public void UpdateRecognition(string json)
    {
        // Convert JSON data into recognition result
        RecognitionResult result =
            JsonUtility.FromJson<RecognitionResult>(json);

        // Display recognised letter
        recognisedSignText.text = result.label;

        // Convert confidence from decimal to percentage
        confidenceText.text = "Confidence: " +
            Mathf.RoundToInt(result.confidence * 100) + "%";

        // Display current recognition status
        statusText.text = "Status: " + result.status;
    }
}