"""Independently read the Arena desk's H.264 file or the latest local HLS segment."""
import argparse
import itertools
import subprocess
import time
from collections import Counter
from pathlib import Path
from urllib.parse import urljoin
from urllib.request import urlopen


def decode(rgb):
    packet = [0] * 32
    for row in range(8):
        line = rgb[row * 96:(row + 1) * 96]
        threshold = (line[1] + line[4]) / 2
        if line[4] - line[1] < 45:
            raise ValueError("PL calibration failed")
        for col in range(32):
            bit = int(line[col * 3 + 1] > threshold)
            if col >= 2:
                bit ^= (col * 17 + row * 11 + (col >> 1) + (row >> 1)) & 1
            packet[col] |= bit << (7 - row)
    crc = 0
    for value in packet[:31]:
        crc ^= value
        for _ in range(8):
            crc = ((crc << 1) ^ (7 if crc & 128 else 0)) & 255
    if crc != packet[31] or packet[:5] != [0, 255, 80, 76, 4]:
        raise ValueError("Bad PL4 header or CRC")
    return packet


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    choice = parser.add_mutually_exclusive_group(required=True)
    choice.add_argument("--movie", type=Path)
    choice.add_argument("--live", action="store_true")
    args = parser.parse_args()
    ffmpeg = Path(__file__).resolve().parents[1] / "Assets/StreamingAssets/ffmpeg.exe"
    data = None
    path = str(args.movie)
    if args.live:
        url = "http://127.0.0.1:17850/live/index.m3u8"
        with urlopen(url, timeout=3) as response:
            segments = [s for s in response.read().decode().splitlines() if s.endswith(".ts")]
        with urlopen(urljoin(url, segments[-1]), timeout=3) as response:
            data = response.read()
        print(time.strftime("%Y-%m-%d %H:%M:%S"), segments[-1])
        path = "pipe:0"
    raw = subprocess.check_output([str(ffmpeg), "-hide_banner", "-loglevel", "error", "-i", path, "-an",
                                   "-vf", "crop=320:80:0:0,scale=32:8:flags=neighbor,format=rgb24",
                                   "-f", "rawvideo", "pipe:1"], input=data)
    if not raw or len(raw) % 768:
        raise ValueError("No complete carrier frames")
    packets = [decode(raw[i:i + 768]) for i in range(0, len(raw), 768)]
    def fields(p):
        return (p[10], p[11], p[28] >> 6, (p[28] >> 3) & 7, p[28] & 7, p[24] & 15, p[24] >> 4, p[27])
    print("Frame seconds; frames; (cue, target, density, pattern, orbit, sheet, FX, cast/blackout flags)")
    first = 0
    for state, run in itertools.groupby(packets, fields):
        count = sum(1 for _ in run)
        print(f"{first / 30:.3f} .. {(first + count) / 30:.3f}   {count:3d}   {state}")
        first += count
    print("BPM", dict(Counter(p[6] for p in packets)), "valid CRC", len(packets))
    if args.movie:
        expected = ((0, 0, 0, 0), (3, 3, 2, 3), (4, 0, 3, 2), (5, 4, 3, 5))
        for t, want in zip((2, 6, 11, 15), expected):
            got = fields(packets[t * 30])[:4]
            if got != want:
                raise ValueError(f"At {t}s expected {want}; decoded {got}")
        print("PASS four operator looks, including density and pattern, independently decoded.")


if __name__ == "__main__":
    main()
