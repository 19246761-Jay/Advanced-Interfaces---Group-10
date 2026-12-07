using System.Net.Sockets;
using System.Text;
using UnityEngine;

/// <summary>Sends the latest hand frame to the Python receiver as JSON over UDP, 30 times a second.</summary>
[RequireComponent(typeof(HandTrackingProvider))]
public class HandDataSender : MonoBehaviour
{
    [Header("Python receiver")]
    [Tooltip("IP of the laptop running Python. Use 127.0.0.1 in the Editor / Quest Link.")]
    [SerializeField] private string host = "127.0.0.1";
    [SerializeField] private int port = 5005;

    private const float SendInterval = 1f / 30f; // 30 a second is plenty for handshapes

    private HandTrackingProvider provider;
    private UdpClient client;
    private float nextSendTime;
    private int messagesSent;
    private bool warnedAboutSendError;

    private void Awake()
    {
        provider = GetComponent<HandTrackingProvider>();
        client = new UdpClient();
        Debug.Log($"[HandDataSender] Sending hand data to {host}:{port}.");
    }

    private void OnDestroy()
    {
        client.Close();
    }

    // LateUpdate runs after the provider's Update, so the frame is up to date.
    // Frames still get sent when no hands are visible, so Python can tell "no hands" apart from "no connection".
    private void LateUpdate()
    {
        if (Time.time < nextSendTime)
            return;
        nextSendTime = Time.time + SendInterval;

        HandFrame frame = provider.LatestFrame;
        messagesSent++;
        frame.seq = messagesSent;

        // UDP is fine here: if a message gets lost, the next one replaces it a moment later
        byte[] message = Encoding.UTF8.GetBytes(JsonUtility.ToJson(frame));
        try
        {
            client.Send(message, message.Length, host, port);
        }
        catch (SocketException e)
        {
            // Usually means there's no network. Keep trying, but only warn once.
            if (!warnedAboutSendError)
                Debug.LogWarning($"[HandDataSender] Couldn't send to {host}:{port}: {e.Message}");
            warnedAboutSendError = true;
        }
    }
}
