import argparse
import json
import socket
import time
from collections.abc import Iterator


def frames(bind: str = "127.0.0.1", port: int = 5055) -> Iterator[dict]:
    """Yield frames in sequence order for each sender session."""
    # A sender starts a new session whenever it restarts. Track sequence
    # numbers per session so a restart can safely begin at frame 1.
    last_sequence = {}
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as receiver:
        # Bind tells the OS which local address and UDP port to listen on.
        # The default accepts packets from the computer, including the demo.
        receiver.bind((bind, port))
        while True:
            # Wait for one datagram. Each datagram carries one JSON frame.
            packet, peer = receiver.recvfrom(65535)
            # Check the frame format before passing it to recognition code.
            try:
                frame = json.loads(packet)
                if not isinstance(frame, dict) or frame.get("version") != 1:
                    continue
                session, sequence = frame["session"], frame["sequence"]
                if not isinstance(session, str) or type(sequence) is not int:
                    continue
                if not all(
                    isinstance(frame[side]["joints"], list)
                    and isinstance(frame[side]["tracked"], bool)
                    for side in ("left", "right")
                ):
                    continue
            except (ValueError, TypeError, KeyError):
                continue

            # UDP can deliver duplicate or out-of-order packets. Drop older
            # frames so a motion window never moves backward for this sender.
            key = (peer, session)
            if sequence <= last_sequence.get(key, -1):
                continue
            last_sequence[key] = sequence
            yield frame


def valid_joints(frame: dict, side: str) -> dict:
    """Index valid joint data by name for the recognition system."""
    # Missing poses can contain placeholder coordinates. Use the tracking
    # flags so a placeholder cannot be mistaken for a real joint at zero.
    hand = frame[side]
    if not hand["tracked"]:
        return {}
    return {joint["id"]: joint for joint in hand["joints"] if joint["valid"]}


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--bind", default="127.0.0.1")
    parser.add_argument("--port", type=int, default=5055)
    parser.add_argument("--record", help="Append frames to this JSON Lines file")
    args = parser.parse_args()
    print(f"Listening on {args.bind}:{args.port}", flush=True)
    last_report = 0.0
    # Recording is optional. JSON Lines stores one complete frame per line,
    # so recognition code can replay the stream later without a headset.
    output = open(args.record, "a", encoding="utf-8") if args.record else None
    try:
        for frame in frames(args.bind, args.port):
            if output:
                output.write(json.dumps(frame, separators=(",", ":")) + "\n")
            # Receive and record every accepted frame, while keeping the
            # terminal readable by printing a status update once a second.
            now = time.monotonic()
            if now - last_report >= 1.0:
                left = len(valid_joints(frame, "left"))
                right = len(valid_joints(frame, "right"))
                print(f"Frame {frame['sequence']}: left {left}, right {right} valid joints", flush=True)
                last_report = now
    except KeyboardInterrupt:
        pass
    finally:
        # Closing the file flushes buffered frames when you press Ctrl+C.
        if output:
            output.close()


if __name__ == "__main__":
    main()
