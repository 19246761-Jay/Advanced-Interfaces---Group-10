"""
Receives the hand-tracking data that HandDataSender.cs sends from the headset.
Each frame is the JSON message as a dict (the fields are in HandFrame.cs).

Run it on its own to check data is coming through, or with --record A to save frames
labelled "A" for training. The recognition code can also import it:

    receiver = HandReceiver()
    while True:
        frame = receiver.receive()
        if frame is None:       # headset has gone quiet
            continue
        x = to_feature_vector(frame)
        if x is None:           # no hands visible
            continue
        letter, confidence = model.predict(x)
"""

import argparse
import json
import socket

import numpy as np

PORT = 5005
MESSAGE_VERSION = 2  # has to match v in HandFrame.cs
JOINT_COUNT = 26

# 78 numbers per hand + 3 for where the hands are relative to each other + 2 tracked flags
FEATURE_LENGTH = JOINT_COUNT * 3 * 2 + 3 + 2


def hands_visible(frame):
    return frame["left"]["tracked"] or frame["right"]["tracked"]


def to_feature_vector(frame):
    """
    Turns a frame into the 161 numbers the classifier takes, or None if no hands are visible.

    [0:78] left hand joints, [78:156] right hand joints (zeros if that hand isn't tracked),
    [156:159] right wrist relative to the left wrist, [159:161] tracked flags for left and right.
    """
    if not hands_visible(frame):
        return None

    left = frame["left"]
    right = frame["right"]

    # BSL fingerspelling uses both hands, so where they are relative to each other matters too.
    # Dividing by hand size stops it depending on how big the signer's hands are.
    between = [0.0, 0.0, 0.0]
    if left["tracked"] and right["tracked"]:
        avg_scale = (left["scale"] + right["scale"]) / 2
        for i in range(3):
            between[i] = (right["wristPos"][i] - left["wristPos"][i]) / avg_scale

    flags = [float(left["tracked"]), float(right["tracked"])]
    return np.array(left["local"] + right["local"] + between + flags, dtype=np.float32)


class HandReceiver:
    def __init__(self, port=PORT):
        self.sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        self.sock.bind(("0.0.0.0", port))  # 0.0.0.0 so the headset can reach it over wifi
        self.sock.settimeout(0.5)
        self.received = 0
        self.lost = 0
        self.last_seq = None

    def receive(self):
        """Returns the next frame, or None if nothing has arrived for half a second."""
        try:
            message = self.sock.recv(65535)
        except socket.timeout:
            return None

        frame = json.loads(message)
        if frame["v"] != MESSAGE_VERSION:
            raise ValueError(f"Got message version {frame['v']}, expected {MESSAGE_VERSION}. Update Unity or Python.")

        # Messages are numbered, so a jump in seq means some got lost on the way
        if self.last_seq is not None and frame["seq"] > self.last_seq + 1:
            self.lost += frame["seq"] - self.last_seq - 1
        self.last_seq = frame["seq"]
        self.received += 1
        return frame

    def close(self):
        self.sock.close()


def describe(frame):
    if frame is None:
        return "No data from headset"
    if frame["left"]["tracked"] and frame["right"]["tracked"]:
        return "Both hands visible"
    if frame["left"]["tracked"]:
        return "Left hand visible"
    if frame["right"]["tracked"]:
        return "Right hand visible"
    return "Headset connected, no hands visible"


def main():
    parser = argparse.ArgumentParser(description="Shows (and optionally records) hand data from the headset.")
    parser.add_argument("--record", metavar="LABEL", help="save frames to LABEL.jsonl, e.g. --record A")
    args = parser.parse_args()

    receiver = HandReceiver()
    out = None
    if args.record:
        out = open(f"{args.record}.jsonl", "a", encoding="utf-8")
    recorded = 0
    last_description = None
    print(f"Listening on UDP port {PORT}... (Ctrl+C to stop)")

    try:
        while True:
            frame = receiver.receive()

            # Only print when something changes, otherwise it'd print 30 lines a second
            description = describe(frame)
            if description != last_description:
                print(description)
                last_description = description

            # Only frames with a hand in them are worth keeping. Just joint numbers, never images (GDPR).
            if out is not None and frame is not None and hands_visible(frame):
                out.write(json.dumps({"label": args.record, "frame": frame}) + "\n")
                recorded += 1
    except KeyboardInterrupt:
        pass
    finally:
        receiver.close()
        print(f"Received {receiver.received} frames, {receiver.lost} lost on the way")
        if out is not None:
            out.close()
            print(f"Saved {recorded} frames to {out.name}")


if __name__ == "__main__":
    main()
