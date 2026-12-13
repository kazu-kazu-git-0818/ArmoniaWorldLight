"""Independently decode the two real-time Tour desk H.264 recordings."""
import argparse
import subprocess
from pathlib import Path
from check_arena_signal import decode


CHAPTERS = [(0, 0), (8, 1), (16, 3), (24, 4), (40, 2), (48, 5)]


def inspect(path, ffmpeg):
    raw = subprocess.check_output([str(ffmpeg), "-hide_banner", "-loglevel", "error",
        "-i", str(path), "-an", "-vf", "crop=320:80:0:0,scale=32:8:flags=neighbor,format=rgb24",
        "-f", "rawvideo", "pipe:1"])
    if len(raw) % 768 or len(raw) < 890*768:
        raise ValueError(f"{path.name}: short or incomplete stream")
    starts = []
    prior = -1
    count = len(raw) // 768
    for frame in range(count):
        packet = decode(raw[frame*768:(frame+1)*768])
        beat = (packet[7]*65536 + packet[8]*256 + packet[9]) / 256
        chapter = max(i for i, (due, _) in enumerate(CHAPTERS) if beat >= due)
        if packet[10] != CHAPTERS[chapter][1] or packet[6] != 128 or packet[24]>>4 or packet[28]>>3:
            raise ValueError(f"{path.name} frame {frame}: wrong cue or clock at beat {beat}")
        if chapter != prior:
            if chapter != prior+1 or beat-CHAPTERS[chapter][0] > .35:
                raise ValueError(f"{path.name}: late or omitted chapter at {beat}")
            starts.append((chapter,frame,beat));prior=chapter
    if len(starts)!=6 or beat<64:
        raise ValueError(f"{path.name}: missing finale hold")
    print(f"{path.name}: {count} / {count} PL4 frames with valid CRC; final beat {beat:.3f}")
    for i, frame, beat in starts:
        print(f"    cue {CHAPTERS[i][1]}  score beat {CHAPTERS[i][0]:2}  first decoded beat {beat:6.3f}  file frame {frame:3} ({frame/30:.3f} s)")
    return starts


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    args=parser.parse_args()
    ffmpeg=Path(__file__).resolve().parents[1]/"Assets/StreamingAssets/ffmpeg.exe"
    a=inspect(args.directory/"tour-signal.mp4", ffmpeg)
    b=inspect(args.directory/"tour-repeat.mp4", ffmpeg)
    delta=max(abs(left[2]-right[2]) for left,right in zip(a,b))
    print(f"Maximum difference between first decoded musical beat at each cue: {delta:.4f} beat ({delta*60/128*1000:.1f} ms).")
    if delta>.35:
        raise ValueError("Repeated performance diverged.")
    print("PASS: six cues on the same score boundaries in both independently decoded recordings; deterministic fixed-beat channel comparison ran inside the production player.")


if __name__=="__main__":
    main()
