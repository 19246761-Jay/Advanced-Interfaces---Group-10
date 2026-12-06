
using UnityEngine;

namespace BSLRecognition
{
    public class BslClassifierTests : MonoBehaviour
    {
        private int passed;
        private int failed;

        [ContextMenu("Run Classifier Tests")]
        public void RunTests()
        {
            passed = 0;
            failed = 0;

            // Test 1: Identical poses.
            Check("Identical pose distance",
                BslPoseClassifier.CalculateDistance(
                    new float[] { 1, 2, 3 },
                    new float[] { 1, 2, 3 }) == 0f);

            // Test 2: Known numerical distance.
            Check("Different pose distance",
                Mathf.Approximately(
                    BslPoseClassifier.CalculateDistance(
                        new float[] { 0, 0, 0 },
                        new float[] { 2, 2, 2 }), 2f));

            // Test 3: Clear match.
            Check("Accept clear match",
                BslPoseClassifier.EvaluateMatch(
                    0.08f, 0.29f, 0.35f,
                    0.035f, 0.4f, out _));

            // Test 4: Ambiguous match.
            Check("Reject ambiguous match",
                !BslPoseClassifier.EvaluateMatch(
                    0.08f, 0.09f, 0.35f,
                    0.035f, 0.4f, out _));

            // Test 5: Distant match.
            Check("Reject distant match",
                !BslPoseClassifier.EvaluateMatch(
                    0.45f, 0.60f, 0.35f,
                    0.035f, 0.4f, out _));

            // Test 6: Low confidence.
            Check("Reject low confidence",
                !BslPoseClassifier.EvaluateMatch(
                    0.30f, 0.50f, 0.35f,
                    0.035f, 0.4f, out _));

            // Test 7: No competing class.
            Check("Accept single clear candidate",
                BslPoseClassifier.EvaluateMatch(
                    0.08f, float.PositiveInfinity,
                    0.35f, 0.035f, 0.4f, out _));

            // Test 8: Invalid pose length.
            Check("Reject incomplete pose",
                !BslPoseClassifier.TryNormalisePose(
                    new float[3], out _));

            // Test 9: Zero hand size.
            Check("Reject collapsed pose",
                !BslPoseClassifier.TryNormalisePose(
                    new float[63], out _));

            // Test 10: Translation and scale invariance.
            float[] original = new float[63];
            original[15] = 0.08f;
            original[51] = -0.08f;
            original[24] = 0.04f;
            original[25] = 0.12f;

            float[] transformed = new float[63];

            for (int i = 0; i < original.Length; i++)
            {
                transformed[i] = original[i] * 2f + 1f;
            }

            bool firstValid =
                BslPoseClassifier.TryNormalisePose(
                    original, out float[] first);

            bool secondValid =
                BslPoseClassifier.TryNormalisePose(
                    transformed, out float[] second);

            Check("Translation and scale invariance",
                firstValid && secondValid &&
                BslPoseClassifier.CalculateDistance(
                    first, second) < 0.0001f);

            Debug.Log($"CLASSIFIER TESTS: {passed}/" +
                $"{passed + failed} passed. Failed: {failed}");
        }

        private void Check(string testName, bool result)
        {
            if (result)
            {
                passed++;
                Debug.Log("PASS: " + testName);
            }
            else
            {
                failed++;
                Debug.LogError("FAIL: " + testName);
            }
        }
    }
}
