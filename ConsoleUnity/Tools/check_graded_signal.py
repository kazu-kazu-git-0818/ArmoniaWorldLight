"""Verify every decoded H.264 lighting cell against the delivered three show files."""
from pathlib import Path
import argparse
import json
import subprocess

root = Path(__file__).resolve().parents[2]
qa = root / "QA"
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument("--recording",type=Path,default=qa/"graded-studio-signal.mp4")
parser.add_argument("--report",type=Path,default=qa/"graded-studio-wire.txt")
args=parser.parse_args()
ffmpeg=root/"Build/Studio/ArmoniaWorldLight_Data/StreamingAssets/ffmpeg.exe"
portable = sorted((root / "Presets").glob("[0-9]*.prismlook.json"))
assert len(portable) == 9
for index, item in enumerate(portable):
    blob = item.read_bytes()
    look = json.loads(blob)
    assert look["venue"] == ("expo", "wide", "club")[index // 3]
    assert look["part"] == ("intro", "verse", "chorus")[index % 3]
    assert len(look["settings"]) == 31
    for copies in (root / "ConsoleUnity/Assets/StreamingAssets/Presets",
                   root / "Build/Studio/ArmoniaWorldLight_Data/StreamingAssets/Presets"):
        assert (copies / item.name).read_bytes() == blob
assert (root / "Assets/PrismLive/Editor/PrismVenueMounts.cs").read_bytes() == (root / "ConsoleUnity/Assets/Preview/PrismVenueMounts.cs").read_bytes()
looks = {}
for path in sorted((root / "Presets").glob("0*.prismlook.json")):
    settings = json.loads(path.read_text(encoding="utf-8"))["settings"]
    looks[settings["cue"]] = path.stem, settings

def parse_frame(frame):
    data = [0] * 32
    for row in range(8):
        y = 5 + 10 * row
        samples = [frame[(320 * y + col * 10 + 5) * 3 + 1] for col in range(32)]
        low, high = samples[:2]
        assert high - low > 45, "colour-cell reference contrast"
        for col, sample in enumerate(samples):
            bit = int(2 * sample > low + high)
            if col >= 2:
                bit ^= (col * 17 + row * 11 + (col >> 1) + (row >> 1)) & 1
            data[col] |= bit << (7 - row)
    crc = 0
    for value in data[:31]:
        crc ^= value
        for _ in range(8):
            crc = ((crc << 1) ^ (7 if crc & 128 else 0)) & 255
    assert data[:5] == [0, 255, 80, 76, 5] and data[31] == crc, "PL5 checksum"
    return data

def read_values(d):
    direct = ("cue","target","motion","level","beamWidth","movementSpeed","palette",
              "laserCountMode","mirrorBall","widthNoise","fog","minimumWidth","maximumWidth",
              "membrane","shape","division","colourNoise")
    result = dict(zip(direct, d[10:27]))
    result.update(bpm=d[6], motion=d[12] & 7, bloom=(d[12] >> 3) * 5, shape=d[24] & 15,
                  effects=d[24] >> 4, division=d[25] & 3, barMode=(d[25] >> 2) & 3,
                  colourScheme=d[25] >> 5, performerFormation=(d[27] >> 1) & 3,
                  performerSolo=(d[27] >> 3) & 7, performerTracking=(d[27] >> 6) & 1,
                  performerSpots=(d[27] >> 7) & 1, orbit=d[28] & 7, beamFormation=(d[28] >> 3) & 7,
                  extraBeams=d[28] >> 6, orbitPeriod=d[29], orbitDepth=d[30])
    return result

command = [str(ffmpeg),"-hide_banner","-loglevel","error","-i",str(args.recording),
           "-vf","crop=320:80:0:0","-pix_fmt","rgb24","-f","rawvideo","-"]
stage = []
segments = []
previous_beat = -1
previous_values = None
settled_counts = {}
fade_frames = 0
continuous = {"level","beamWidth","minimumWidth","maximumWidth","membrane","colourNoise","orbitDepth"}
frame_size = 320 * 80 * 3
with subprocess.Popen(command, stdout=subprocess.PIPE) as proc:
    while True:
        raw = proc.stdout.read(frame_size)
        if not raw:
            break
        assert len(raw) == frame_size
        packet = parse_frame(raw)
        cue = packet[10]
        title, expected = looks[cue]
        assert not (packet[25] & 16 or packet[27] & 1), "unexpected hit or blackout"
        beat = packet[7] * 256 + packet[8] + packet[9] / 256
        assert beat >= previous_beat, "song clock restarted"
        previous_beat = beat
        if not stage or stage[-1] != cue:
            stage.append(cue)
            segments.append([title, beat, beat, 0])
        values = read_values(packet)
        assert all(values[key] == value for key, value in expected.items() if key not in continuous), (title, values)
        if values == expected:
            settled_counts[cue] = settled_counts.get(cue, 0) + 1
        else:
            assert len(stage) > 1 and beat-segments[-1][1] < 1.05, (title, "transition exceeded one beat")
            outgoing = looks[stage[-2]][1]
            for key in continuous:
                lo, hi = sorted((outgoing[key], expected[key]))
                assert lo <= values[key] <= hi, (title, key, values[key], lo, hi)
                assert abs(expected[key]-values[key]) <= abs(expected[key]-previous_values[key]), (title, key, "fade reversed")
            fade_frames += 1
        previous_values = values
        segments[-1][2] = beat
        segments[-1][3] += 1
    assert proc.wait() == 0
assert stage == [0, 1, 4], stage
for (_, first, last, _), cue in zip(segments, stage):
    assert last - first >= (2 << looks[cue][1]["division"]), "full opening cycle"
assert fade_frames > 5
assert all(v > 25 for v in settled_counts.values()) and len(settled_counts) == 3
assert (root / "Assets/PrismLive/Runtime/PrismShowMotion.cs").read_bytes() == (root / "ConsoleUnity/Assets/Preview/PrismShowMotion.cs").read_bytes()
rows = [f"PASS all {sum(s[-1] for s in segments)} compressed frames verified: {sum(settled_counts.values())} stable frames match every one of the 31 fields, {fade_frames} checked transition frames with monotone, bounded optical values, PL5 checksum always valid.",
        "Nine venue/part files are byte-identical in the portable set, Unity source and shipping player. Exact preview/world mount layout and movement score byte-identical.",
        "Song beat advanced monotonically across intro, verse and chorus, without a dark or flash frame."]
rows += [f"{name}: {count} frames, beat {first:.3f} to {last:.3f}." for name, first, last, count in segments]
report = "\n".join(rows) + "\n"
args.report.write_text(report, encoding="utf-8")
print(report, end="")
