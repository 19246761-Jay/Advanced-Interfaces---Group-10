using System;

/// <summary>One snapshot of both hands. The field names here are also the JSON keys Python reads.</summary>
[Serializable]
public class HandFrame
{
    // Joint order (same as OpenXR): 0 Wrist, 1 Palm, 2-5 Thumb, 6-10 Index, 11-15 Middle, 16-20 Ring, 21-25 Little.
    // Each finger goes Metacarpal, Proximal, Intermediate, Distal, Tip (the thumb has no Intermediate).
    public const int JointCount = 26;

    public int v = 2; // message format version - change it if these fields change
    public int seq;   // message number, so Python can tell when messages get lost

    public HandData left = new HandData();
    public HandData right = new HandData();
}

[Serializable]
public class HandData
{
    public bool tracked; // when false, everything else is zero

    // Joint positions as [x0, y0, z0, x1, ...], measured from the wrist along its own axes and divided by hand size,
    // so the same handshape gives roughly the same numbers wherever the hand is, however it's turned and however big it is.
    public float[] local = new float[HandFrame.JointCount * 3];

    public float[] wristPos = new float[3]; // in metres, relative to the camera rig's TrackingSpace
    public float scale;                      // hand size (wrist to middle knuckle) in metres
}
