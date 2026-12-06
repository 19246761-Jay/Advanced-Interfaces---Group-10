using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
using UnityEngine.XR.Hands;

public sealed class QuestHandStream : MonoBehaviour
{
    [SerializeField] private string receiverAddress = "127.0.0.1";
    [SerializeField] private int receiverPort = 5055;

    [Serializable]
    private sealed class Joint
    {
        public string id;
        public bool valid;
        public Vector3 position;
        public Quaternion rotation;
    }

    [Serializable]
    private sealed class Hand
    {
        public bool tracked;
        public Joint[] joints;
    }

    [Serializable]
    private sealed class Frame
    {
        public int version = 1;
        public string session = Guid.NewGuid().ToString("N");
        public long sequence;
        public double time_s;
        public Hand left = CreateHand();
        public Hand right = CreateHand();
    }

    private readonly List<XRHandSubsystem> subsystems = new();
    private Frame frame;
    private XRHandSubsystem source;
    private UdpClient sender;

    private static Hand CreateHand()
    {
        var joints = new List<Joint>();
        for (int i = (int)XRHandJointID.BeginMarker; i < (int)XRHandJointID.EndMarker; i++)
        {
            var id = (XRHandJointID)i;
            string name = id switch
            {
                XRHandJointID.Wrist => nameof(XRHandJointID.Wrist),
                XRHandJointID.Palm => nameof(XRHandJointID.Palm),
                _ => id.ToString()
            };
            joints.Add(new Joint { id = name });
        }
        return new Hand { joints = joints.ToArray() };
    }

    private void OnEnable()
    {
        if (!IPAddress.TryParse(receiverAddress, out var address) ||
            address.AddressFamily != AddressFamily.InterNetwork ||
            receiverPort < 1 || receiverPort > 65535)
        {
            Debug.LogError("Quest Hand Stream requires an IPv4 address and a valid port.", this);
            enabled = false;
            return;
        }

        frame = new Frame();
        sender = new UdpClient(AddressFamily.InterNetwork);
        sender.Connect(address, receiverPort);
        sender.Client.Blocking = false;
    }

    private void Update()
    {
        if (source != null && source.running)
            return;

        Unsubscribe();
        SubsystemManager.GetSubsystems(subsystems);
        foreach (var subsystem in subsystems)
        {
            if (!subsystem.running)
                continue;
            source = subsystem;
            source.updatedHands += SendFrame;
            break;
        }
    }

    private static void ReadHand(XRHand hand, bool fresh, Hand output)
    {
        output.tracked = hand.isTracked;
        for (int i = 0; i < output.joints.Length; i++)
        {
            var joint = output.joints[i];
            Pose pose = default;
            var id = (XRHandJointID)((int)XRHandJointID.BeginMarker + i);
            joint.valid = output.tracked && fresh && hand.GetJoint(id).TryGetPose(out pose);
            joint.position = joint.valid ? pose.position : Vector3.zero;
            joint.rotation = joint.valid ? pose.rotation : Quaternion.identity;
        }
    }

    private void SendFrame(XRHandSubsystem subsystem, XRHandSubsystem.UpdateSuccessFlags flags,
        XRHandSubsystem.UpdateType updateType)
    {
        if (updateType != XRHandSubsystem.UpdateType.Dynamic)
            return;

        ReadHand(subsystem.leftHand, (flags & XRHandSubsystem.UpdateSuccessFlags.LeftHandJoints) != 0, frame.left);
        ReadHand(subsystem.rightHand, (flags & XRHandSubsystem.UpdateSuccessFlags.RightHandJoints) != 0, frame.right);
        frame.sequence++;
        frame.time_s = Time.realtimeSinceStartupAsDouble;
        byte[] packet = Encoding.UTF8.GetBytes(JsonUtility.ToJson(frame));
        try
        {
            sender.Send(packet, packet.Length);
        }
        catch (SocketException)
        {
            // UDP is best effort. A later frame can still be delivered.
        }
    }

    private void Unsubscribe()
    {
        if (source != null)
            source.updatedHands -= SendFrame;
        source = null;
    }

    private void OnDisable()
    {
        Unsubscribe();
        sender?.Dispose();
        sender = null;
    }
}
