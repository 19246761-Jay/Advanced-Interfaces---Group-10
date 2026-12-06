using System;

namespace BSLRecognition
{
    public static class BslPoseClassifier
    {
        // calculate the root mean square distance between two pose feature vectors.
        public static float CalculateDistance(
            float[] first, float[] second)
        {
            if (first == null || second == null)
            {
                throw new ArgumentNullException(
                    first == null ? nameof(first) : nameof(second));
            }
            if (first.Length != second.Length || first.Length == 0)
            {
                throw new ArgumentException(
                    "Pose vectors must have equal, non-zero lengths.");
            }
            double sum = 0;
            for (int i = 0; i < first.Length; i++)
            {
                double difference = (double)first[i] - second[i];
                sum += difference * difference;
            }
            return (float)Math.Sqrt(sum / first.Length);
        }

        // number of landmarks and coordinates in a hand pose.
        public const int JointCount = 21;
        public const int FeatureCount = JointCount * 3;

        // remove absolute position and compensate for hand size.
        public static bool TryNormalisePose(
            float[] rawPoints, out float[] features)
        {
            features = null;

            if (rawPoints == null ||
                rawPoints.Length != FeatureCount)
            {
                return false;
            }

            foreach (float value in rawPoints)
            {
                if (float.IsNaN(value) || float.IsInfinity(value))
                    return false;
            }

            // index and little finger metacarpals.
            int index = 5 * 3;
            int little = 17 * 3;

            double dx = (double)rawPoints[index] - rawPoints[little];
            double dy = (double)rawPoints[index + 1] - rawPoints[little + 1];
            double dz = (double)rawPoints[index + 2] - rawPoints[little + 2];

            double scale = Math.Sqrt(dx * dx + dy * dy + dz * dz);

            // reject invalid or collapsed hand poses.
            if (scale < 0.001)
                return false;

            features = new float[FeatureCount];

            for (int i = 0; i < JointCount; i++)
            {
                int offset = i * 3;

                features[offset] =
                    (float)((rawPoints[offset] - (double)rawPoints[0]) / scale);

                features[offset + 1] =
                    (float)((rawPoints[offset + 1] - (double)rawPoints[1]) / scale);

                features[offset + 2] =
                    (float)((rawPoints[offset + 2] - (double)rawPoints[2]) / scale);
            }

            return true;
        }

        // Evaluate the closest matching sign and reject
        // distant or ambiguous matches.
        public static bool EvaluateMatch(
            float bestDistance,
            float secondDistance,
            float maxPoseDistance,
            float minimumClassGap,
            float minimumConfidence,
            out float confidence)
        {
            confidence = 0f;

            if (float.IsNaN(bestDistance) ||
                float.IsInfinity(bestDistance) ||
                bestDistance < 0f ||
                maxPoseDistance <= 0f)
            {
                return false;
            }

            float distanceConfidence = Clamp01(
                1f - bestDistance / maxPoseDistance);

            float classGap = secondDistance - bestDistance;

            float gapConfidence =
                float.IsPositiveInfinity(secondDistance)
                ? 1f
                : Clamp01(classGap /
                    Math.Max(minimumClassGap, 0.001f));

            confidence = (float)Math.Round(
                distanceConfidence *
                (0.75f + 0.25f * gapConfidence), 2);

            return bestDistance <= maxPoseDistance &&
                   confidence >= minimumConfidence &&
                   classGap >= minimumClassGap;
        }

        // Restrict a value to the range 0 to 1.
        private static float Clamp01(float value)
        {
            return Math.Max(0f, Math.Min(1f, value));
        }


    }
}
