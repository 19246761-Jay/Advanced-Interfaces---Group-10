using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

/// <summary>Reads both hands from the Quest 3's hand tracking every frame (needs XR Hands and the OpenXR Hand Tracking Subsystem feature).</summary>
public class HandTrackingProvider : MonoBehaviour
{
    // LatestFrame is what gets sent to Python. LeftJoints/RightJoints are for drawing the skeleton:
    // positions in metres relative to the camera rig's TrackingSpace, only valid while that hand is tracked.
    public HandFrame LatestFrame { get; private set; } = new HandFrame();
    public Vector3[] LeftJoints { get; } = new Vector3[HandFrame.JointCount];
    public Vector3[] RightJoints { get; } = new Vector3[HandFrame.JointCount];

    private XRHandSubsystem subsystem;

    private void Update()
    {
        // Hand tracking can take a few frames to start after the scene loads, so keep checking
        if (subsystem == null || !subsystem.running)
            subsystem = FindRunningHandSubsystem();

        if (subsystem == null)
        {
            LatestFrame = new HandFrame(); // no hand tracking = no hands
            return;
        }

        var frame = new HandFrame();
        FillHand(subsystem.leftHand, frame.left, LeftJoints);
        FillHand(subsystem.rightHand, frame.right, RightJoints);
        LatestFrame = frame;
    }

    private static XRHandSubsystem FindRunningHandSubsystem()
    {
        var subsystems = new List<XRHandSubsystem>();
        SubsystemManager.GetSubsystems(subsystems);
        foreach (XRHandSubsystem s in subsystems)
        {
            if (!s.running)
                continue;
            Debug.Log("[HandTracking] XR hand subsystem found and running.");
            return s;
        }
        return null;
    }

    // Fills in data (for Python) and joints (for drawing) for one hand.
    // If the hand can't be seen, data is left as untracked with everything at zero.
    private static void FillHand(XRHand hand, HandData data, Vector3[] joints)
    {
        if (!hand.isTracked)
            return;
        if (!hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out Pose wrist))
            return; // everything is measured from the wrist, so there's nothing to do without it

        // Hand size = wrist to middle knuckle. Dividing by it makes big and small hands look the same.
        float scale = 0.08f; // about an adult hand, in case the knuckle is missing
        if (hand.GetJoint(XRHandJointID.MiddleProximal).TryGetPose(out Pose knuckle))
            scale = Vector3.Distance(wrist.position, knuckle.position);

        for (int i = 0; i < HandFrame.JointCount; i++)
        {
            // If a joint is missing (rare) use the wrist instead, so the arrays stay the right size
            Vector3 position = wrist.position;
            if (hand.GetJoint(XRHandJointIDUtility.FromIndex(i)).TryGetPose(out Pose pose))
                position = pose.position;
            joints[i] = position;

            // Measure the joint along the wrist's own axes, so turning the hand doesn't change the numbers
            Vector3 offset = (position - wrist.position) / scale;
            data.local[i * 3] = Vector3.Dot(offset, wrist.right);
            data.local[i * 3 + 1] = Vector3.Dot(offset, wrist.up);
            data.local[i * 3 + 2] = Vector3.Dot(offset, wrist.forward);
        }

        data.tracked = true;
        data.wristPos = new float[] { wrist.position.x, wrist.position.y, wrist.position.z };
        data.scale = scale;
    }
}
