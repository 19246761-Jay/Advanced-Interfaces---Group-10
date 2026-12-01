using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Hands;

namespace BSLRecognition
{
    /// <summary>
    /// Learns static BSL hand poses from Quest hand-joint data and publishes a compact JSON result.
    /// Record real samples for each label on the target headset before relying on recognition.
    /// </summary>
    public sealed class BslGestureRecognizer : MonoBehaviour
    {
        public enum HandChoice
        {
            Left,
            Right,
            Either
        }

        [Serializable]
        private sealed class PoseTemplate
        {
            public string label;
            public int hand;
            public float[] points;
        }

        [Serializable]
        private sealed class TemplateLibrary
        {
            public List<PoseTemplate> templates = new List<PoseTemplate>();
        }

        [Serializable]
        private sealed class RecognitionPayload
        {
            public string label;
            public float confidence;
            public string status;
        }

        [Serializable]
        public sealed class JsonEvent : UnityEvent<string> { }

        private struct Candidate
        {
            public string label;
            public float distance;
        }

        // 21 stable landmarks: wrist plus four points on each finger.
        // XR Hands' extra intermediate joints are deliberately skipped.
        private static readonly XRHandJointID[] JointIds =
        {
            XRHandJointID.Wrist,
            XRHandJointID.ThumbMetacarpal, XRHandJointID.ThumbProximal,
            XRHandJointID.ThumbDistal, XRHandJointID.ThumbTip,
            XRHandJointID.IndexMetacarpal, XRHandJointID.IndexProximal,
            XRHandJointID.IndexDistal, XRHandJointID.IndexTip,
            XRHandJointID.MiddleMetacarpal, XRHandJointID.MiddleProximal,
            XRHandJointID.MiddleDistal, XRHandJointID.MiddleTip,
            XRHandJointID.RingMetacarpal, XRHandJointID.RingProximal,
            XRHandJointID.RingDistal, XRHandJointID.RingTip,
            XRHandJointID.LittleMetacarpal, XRHandJointID.LittleProximal,
            XRHandJointID.LittleDistal, XRHandJointID.LittleTip
        };

        [Header("Recognition")]
        [SerializeField] private HandChoice hand = HandChoice.Right;
        [SerializeField, Min(0.05f)] private float maxPoseDistance = 0.35f;
        [SerializeField, Min(0f)] private float minimumClassGap = 0.035f;
        [SerializeField, Range(0f, 1f)] private float minimumConfidence = 0.4f;
        [SerializeField, Min(0.05f)] private float outputIntervalSeconds = 0.2f;

        [Header("Templates")]
        [Tooltip("Optional JSON template library loaded only when this device has no saved templates.")]
        [SerializeField] private TextAsset initialTemplateJson;
        [SerializeField] private string captureLabel = "";

        [Header("Integration")]
        [Tooltip("Raised with JSON: {\"label\":\"...\",\"confidence\":0.94,\"status\":\"recognised\"}.")]
        [SerializeField] private JsonEvent onRecognitionJson = new JsonEvent();

        private XRHandSubsystem handSubsystem;
        private TemplateLibrary library = new TemplateLibrary();
        private readonly Vector3[] jointPositionBuffer = new Vector3[JointIds.Length];
        private readonly float[] latestPoints = new float[JointIds.Length * 3];
        private Handedness latestHandedness;
        private bool hasLatestPose;
        private float nextOutputTime;
        private float nextSubsystemSearchTime;
        private string lastOutputJson = "";

        public string CurrentResultJson { get; private set; }
        public JsonEvent OnRecognitionJson => onRecognitionJson;
        public int TemplateCount => library.templates.Count;
        public bool HasTrackedPose => hasLatestPose;

        private string TemplatePath => Path.Combine(Application.persistentDataPath, "bsl-pose-templates.json");

        private void Awake()
        {
            LoadTemplates();
            Publish("UNKNOWN", 0f, "unrecognised", true);
        }

        private void OnEnable()
        {
            TryBindHandSubsystem();
        }

        private void OnDisable()
        {
            if (handSubsystem != null)
            {
                handSubsystem.updatedHands -= OnUpdatedHands;
                handSubsystem = null;
            }
        }

        private void Update()
        {
            if ((handSubsystem == null || !handSubsystem.running) && Time.unscaledTime >= nextSubsystemSearchTime)
            {
                hasLatestPose = false;
                nextSubsystemSearchTime = Time.unscaledTime + 1f;
                TryBindHandSubsystem();
            }

            if (Time.unscaledTime >= nextOutputTime)
            {
                nextOutputTime = Time.unscaledTime + outputIntervalSeconds;
                RecogniseLatestPose();
            }
        }

        private void TryBindHandSubsystem()
        {
            var subsystems = new List<XRHandSubsystem>();
            SubsystemManager.GetSubsystems(subsystems);

            for (int i = 0; i < subsystems.Count; i++)
            {
                XRHandSubsystem candidate = subsystems[i];
                if (candidate == null || !candidate.running)
                    continue;

                if (handSubsystem != null)
                    handSubsystem.updatedHands -= OnUpdatedHands;

                handSubsystem = candidate;
                handSubsystem.updatedHands += OnUpdatedHands;
                return;
            }
        }

        private void OnUpdatedHands(
            XRHandSubsystem subsystem,
            XRHandSubsystem.UpdateSuccessFlags updateSuccessFlags,
            XRHandSubsystem.UpdateType updateType)
        {
            if (updateType != XRHandSubsystem.UpdateType.Dynamic)
                return;

            XRHand selectedHand;
            if (!TrySelectHand(subsystem, out selectedHand) || !TryMakeFeature(selectedHand))
            {
                hasLatestPose = false;
                return;
            }

            latestHandedness = selectedHand.handedness;
            hasLatestPose = true;
        }

        private bool TrySelectHand(XRHandSubsystem subsystem, out XRHand selected)
        {
            selected = default;
            switch (hand)
            {
                case HandChoice.Left:
                    selected = subsystem.leftHand;
                    return selected.isTracked;
                case HandChoice.Right:
                    selected = subsystem.rightHand;
                    return selected.isTracked;
                default:
                    if (subsystem.rightHand.isTracked)
                    {
                        selected = subsystem.rightHand;
                        return true;
                    }

                    selected = subsystem.leftHand;
                    return selected.isTracked;
            }
        }

        private bool TryMakeFeature(XRHand trackedHand)
        {
            if (!trackedHand.isTracked)
                return false;

            for (int i = 0; i < JointIds.Length; i++)
            {
                XRHandJoint joint = trackedHand.GetJoint(JointIds[i]);
                if (!joint.TryGetPose(out Pose pose))
                    return false;

                jointPositionBuffer[i] = pose.position;
            }

            // Normalize translation and hand size, while retaining hand orientation for signs
            // where palm direction changes the meaning.
            Vector3 wrist = jointPositionBuffer[0];
            float scale = Vector3.Distance(jointPositionBuffer[5], jointPositionBuffer[17]);
            if (scale < 0.001f)
                return false;

            for (int i = 0; i < jointPositionBuffer.Length; i++)
            {
                Vector3 point = (jointPositionBuffer[i] - wrist) / scale;
                int offset = i * 3;
                latestPoints[offset] = point.x;
                latestPoints[offset + 1] = point.y;
                latestPoints[offset + 2] = point.z;
            }

            return true;
        }

        private void RecogniseLatestPose()
        {
            if (!hasLatestPose)
            {
                Publish("UNKNOWN", 0f, "unrecognised", false);
                return;
            }

            var candidates = new List<Candidate>();
            for (int i = 0; i < library.templates.Count; i++)
            {
                PoseTemplate template = library.templates[i];
                if (template == null || template.points == null || template.points.Length != latestPoints.Length ||
                    template.hand != (int)latestHandedness || string.IsNullOrWhiteSpace(template.label))
                    continue;

                float distance = FeatureDistance(latestPoints, template.points);
                int existing = FindCandidate(candidates, template.label);
                if (existing < 0)
                    candidates.Add(new Candidate { label = template.label, distance = distance });
                else if (distance < candidates[existing].distance)
                    candidates[existing] = new Candidate { label = template.label, distance = distance };
            }

            if (candidates.Count == 0)
            {
                Publish("UNKNOWN", 0f, "unrecognised", false);
                return;
            }

            int bestIndex = 0;
            int secondIndex = -1;
            for (int i = 1; i < candidates.Count; i++)
            {
                if (candidates[i].distance < candidates[bestIndex].distance)
                {
                    secondIndex = bestIndex;
                    bestIndex = i;
                }
                else if (secondIndex < 0 || candidates[i].distance < candidates[secondIndex].distance)
                {
                    secondIndex = i;
                }
            }

            Candidate best = candidates[bestIndex];
            float distanceConfidence = Mathf.Clamp01(1f - best.distance / maxPoseDistance);
            float classGap = secondIndex < 0 ? float.PositiveInfinity : candidates[secondIndex].distance - best.distance;
            float gapConfidence = float.IsInfinity(classGap)
                ? 1f
                : Mathf.Clamp01(classGap / Mathf.Max(minimumClassGap, 0.001f));
            float confidence = Mathf.Round(distanceConfidence * (0.75f + 0.25f * gapConfidence) * 100f) / 100f;

            bool recognised = best.distance <= maxPoseDistance &&
                              confidence >= minimumConfidence &&
                              (secondIndex < 0 || classGap >= minimumClassGap);
            Publish(recognised ? best.label : "UNKNOWN", confidence,
                recognised ? "recognised" : "unrecognised", false);
        }

        private static int FindCandidate(List<Candidate> candidates, string label)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                if (string.Equals(candidates[i].label, label, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return -1;
        }

        private static float FeatureDistance(float[] first, float[] second)
        {
            double sum = 0d;
            for (int i = 0; i < first.Length; i++)
            {
                double difference = first[i] - second[i];
                sum += difference * difference;
            }

            return Mathf.Sqrt((float)(sum / first.Length));
        }

        private void Publish(string label, float confidence, string status, bool force)
        {
            var payload = new RecognitionPayload
            {
                label = label,
                confidence = Mathf.Clamp01(confidence),
                status = status
            };
            string json = JsonUtility.ToJson(payload);
            CurrentResultJson = json;

            if (force || !string.Equals(json, lastOutputJson, StringComparison.Ordinal))
            {
                lastOutputJson = json;
                onRecognitionJson?.Invoke(json);
            }
        }

        /// <summary>Set the label used by the no-argument CaptureTemplate method.</summary>
        public void SetCaptureLabel(string label)
        {
            captureLabel = (label ?? "").Trim();
        }

        /// <summary>Capture one current hand pose under the label set by SetCaptureLabel.</summary>
        public void CaptureTemplate()
        {
            CaptureTemplate(captureLabel);
        }

        /// <summary>Capture one current hand pose under a label, for example "HELLO".</summary>
        public void CaptureTemplate(string label)
        {
            string message;
            if (!TryCaptureTemplate(label, out message))
            {
                Debug.LogWarning("BSL recognition: " + message, this);
                return;
            }

            Debug.Log("BSL recognition: " + message, this);
        }

        /// <summary>Capture the current tracked pose and return a message suitable for the UI.</summary>
        public bool TryCaptureTemplate(string label, out string message)
        {
            string cleanLabel = (label ?? "").Trim();
            if (!hasLatestPose)
            {
                message = "No hand is tracked. Show your signing hand and try again.";
                return false;
            }

            if (cleanLabel.Length == 0)
            {
                message = "Enter a label before capturing a sample.";
                return false;
            }

            var sample = new float[latestPoints.Length];
            Array.Copy(latestPoints, sample, latestPoints.Length);
            library.templates.Add(new PoseTemplate
            {
                label = cleanLabel,
                hand = (int)latestHandedness,
                points = sample
            });

            SaveTemplates();
            message = "Saved " + GetTemplateCount(cleanLabel) + " sample(s) for " + cleanLabel + ".";
            return true;
        }

        /// <summary>Return the number of saved samples for a label.</summary>
        public int GetTemplateCount(string label)
        {
            int count = 0;
            for (int i = 0; i < library.templates.Count; i++)
            {
                if (library.templates[i] != null &&
                    string.Equals(library.templates[i].label, label, StringComparison.OrdinalIgnoreCase))
                    count++;
            }

            return count;
        }

        /// <summary>Clear the samples saved on this device and remove the persistent library.</summary>
        public void ClearTemplates()
        {
            library.templates.Clear();
            if (File.Exists(TemplatePath))
                File.Delete(TemplatePath);
        }

        private void LoadTemplates()
        {
            try
            {
                if (File.Exists(TemplatePath))
                {
                    TemplateLibrary saved = JsonUtility.FromJson<TemplateLibrary>(File.ReadAllText(TemplatePath));
                    if (saved != null && saved.templates != null)
                    {
                        library = saved;
                        return;
                    }
                }

                if (initialTemplateJson != null && !string.IsNullOrWhiteSpace(initialTemplateJson.text))
                {
                    TemplateLibrary initial = JsonUtility.FromJson<TemplateLibrary>(initialTemplateJson.text);
                    if (initial != null && initial.templates != null)
                        library = initial;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("BSL recognition: could not load pose templates: " + exception.Message, this);
                library = new TemplateLibrary();
            }
        }

        private void SaveTemplates()
        {
            try
            {
                File.WriteAllText(TemplatePath, JsonUtility.ToJson(library, true));
            }
            catch (Exception exception)
            {
                Debug.LogError("BSL recognition: could not save pose templates: " + exception.Message, this);
            }
        }
    }
}
