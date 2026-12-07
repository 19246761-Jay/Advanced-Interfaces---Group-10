using UnityEngine;

/// <summary>Draws a skeleton over each tracked hand: a sphere on every joint and a line along every finger.</summary>
// Put this on the camera rig's TrackingSpace object (the parent of CenterEyeAnchor). Hand positions are
// measured from there, so that's where the skeleton lines up with your real hands.
[RequireComponent(typeof(HandTrackingProvider))]
public class HandSkeletonVisualiser : MonoBehaviour
{
    private const float JointSize = 0.014f; // sphere diameter in metres
    private const float LineWidth = 0.003f;

    // Joint numbers along each finger, starting from the wrist (see HandFrame for the numbering)
    private static readonly int[][] Fingers =
    {
        new int[] { 0, 2, 3, 4, 5 },          // thumb
        new int[] { 0, 6, 7, 8, 9, 10 },      // index
        new int[] { 0, 11, 12, 13, 14, 15 },  // middle
        new int[] { 0, 16, 17, 18, 19, 20 },  // ring
        new int[] { 0, 21, 22, 23, 24, 25 },  // little
    };

    private HandTrackingProvider provider;
    private HandSkeleton leftSkeleton;
    private HandSkeleton rightSkeleton;

    private void Start()
    {
        provider = GetComponent<HandTrackingProvider>();
        leftSkeleton = new HandSkeleton("Left Hand Skeleton", transform, Color.cyan);
        rightSkeleton = new HandSkeleton("Right Hand Skeleton", transform, new Color(1f, 0.6f, 0.2f));
    }

    // LateUpdate runs after the provider's Update, so the positions are up to date
    private void LateUpdate()
    {
        leftSkeleton.Show(provider.LatestFrame.left.tracked, provider.LeftJoints);
        rightSkeleton.Show(provider.LatestFrame.right.tracked, provider.RightJoints);
    }

    // The spheres and lines for one hand
    private class HandSkeleton
    {
        private readonly GameObject root;
        private readonly Transform[] joints = new Transform[HandFrame.JointCount];
        private readonly LineRenderer[] lines = new LineRenderer[Fingers.Length];

        public HandSkeleton(string name, Transform parent, Color colour)
        {
            root = new GameObject(name);
            root.transform.SetParent(parent, false);

            // Sprites/Default is a basic unlit shader that's always included in builds
            var material = new Material(Shader.Find("Sprites/Default"));
            material.color = colour;

            for (int i = 0; i < joints.Length; i++)
            {
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(sphere.GetComponent<Collider>()); // so it can't block XR interactions

                sphere.transform.SetParent(root.transform, false);
                sphere.transform.localScale = Vector3.one * JointSize;
                sphere.GetComponent<Renderer>().sharedMaterial = material;
                joints[i] = sphere.transform;
            }

            for (int f = 0; f < Fingers.Length; f++)
            {
                var finger = new GameObject("Finger");
                finger.transform.SetParent(root.transform, false);
                LineRenderer line = finger.AddComponent<LineRenderer>();
                
                line.sharedMaterial = material;
                line.widthMultiplier = LineWidth;
                line.positionCount = Fingers[f].Length;
                line.useWorldSpace = false; // same space as the joint positions
                lines[f] = line;
            }
        }

        public void Show(bool tracked, Vector3[] jointPositions)
        {
            root.SetActive(tracked);
            if (!tracked)
                return;

            for (int i = 0; i < joints.Length; i++)
                joints[i].localPosition = jointPositions[i];

            for (int f = 0; f < Fingers.Length; f++)
            {
                for (int k = 0; k < Fingers[f].Length; k++)
                    lines[f].SetPosition(k, jointPositions[Fingers[f][k]]);
            }
        }
    }
}
