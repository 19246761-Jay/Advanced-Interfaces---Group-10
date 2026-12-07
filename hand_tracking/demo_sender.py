"""Send synthetic hand motion through the same UDP interface as QuestHandStream."""

import argparse
import json
import math
import socket
import time
import uuid

# Use the same joint names as Unity. The thumb has four named joints,
# the other fingers have five each, and Wrist and Palm bring the total to 26.
FINGERS = {
    "Thumb": ("Metacarpal", "Proximal", "Distal", "Tip"),
    **dict.fromkeys(
        ("Index", "Middle", "Ring", "Little"),
        ("Metacarpal", "Proximal", "Intermediate", "Distal", "Tip"),
    ),
}


def make_hand(side: int, elapsed: float, tracked: bool) -> dict:
    # Offset left and right wrists to opposite sides and move them smoothly
    # along the x-axis over time. Coordinates are in metres, like Unity's.
    wrist_x = side * 0.18 + 0.04 * math.sin(elapsed * 2)
    joints = []

    def add_joint(name: str, x: float, y: float, z: float, bend: float = 0) -> None:
        # Keep the same joint fields available during tracking loss, and
        # mark the placeholder pose invalid so the receiver can skip it.
        joints.append({
            "id": name,
            "valid": tracked,
            "position": dict(x=x, y=y, z=z) if tracked else dict(x=0, y=0, z=0),
            "rotation": dict(x=math.sin(bend / 2), y=0, z=0,
                             w=math.cos(bend / 2)) if tracked else dict(x=0, y=0, z=0, w=1),
        })

    add_joint("Wrist", wrist_x, 1.2, 0.35)
    add_joint("Palm", wrist_x, 1.2, 0.39)
    for finger, (name, segments) in enumerate(FINGERS.items()):
        x = wrist_x + side * (finger - 2) * 0.018
        # Vary the bend over time and offset each finger's phase so the
        # test includes changing individual finger poses.
        bend = 0.6 + 0.6 * math.sin(elapsed * 3 + finger)
        for segment, suffix in enumerate(segments):
            length = 0.02 * segment
            add_joint(name + suffix, x, 1.2 - length * math.sin(bend),
                      0.39 + length * math.cos(bend), bend)
    return {"tracked": tracked, "joints": joints}


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--port", type=int, default=5055)
    parser.add_argument("--seconds", type=float, default=10)
    args = parser.parse_args()
    # A fresh session ID lets the receiver distinguish separate demo runs
    # even though each run starts its sequence at 1.
    session = uuid.uuid4().hex
    start = time.monotonic()
    sequence = 0
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as sender:
        while (elapsed := time.monotonic() - start) < args.seconds:
            sequence += 1
            frame = {
                "version": 1,
                "session": session,
                "sequence": sequence,
                "time_s": elapsed,
                # Hide the left hand for one second out of every four to
                # exercise tracking loss and recovery in the receiver.
                "left": make_hand(-1, elapsed, elapsed % 4 < 3),
                "right": make_hand(1, elapsed, True),
            }
            # Use the same JSON-over-UDP format as the Unity component.
            # Loopback sends the frame to the receiver on this computer.
            sender.sendto(json.dumps(frame, separators=(",", ":")).encode(),
                          ("127.0.0.1", args.port))
            # Aim for roughly 30 frames per second. The timestamp records
            # the actual elapsed time for each frame.
            time.sleep(1 / 30)


if __name__ == "__main__":
    main()
