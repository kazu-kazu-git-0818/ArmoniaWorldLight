"""Render the bundled seamless mirror-prism VJ source. Requires Pillow and NumPy."""
from pathlib import Path
import subprocess
import numpy as np
from PIL import Image, ImageOps

assets = Path(__file__).resolve().parents[1] / "Assets" / "StreamingAssets"
w, h, rate, frames = 960, 540, 30, 240
art = ImageOps.fit(Image.open(assets / "Prism.png").convert("RGB"), (w, h), centering=(0.5, 0.5))
image = np.asarray(art, dtype=np.float32)
y, x = np.mgrid[-1:1:complex(h), -16/9:16/9:complex(w)].astype("float32")
axis = np.abs(x) + .62 * np.abs(y+.10)
border = np.clip((abs(x)*.60 + abs(y)*.45 - .26)*1.6, 0, 1)
tones = np.array([[39,150,246],[194,54,208],[249,116,62]],dtype=np.float32)
args = [str(assets/"ffmpeg.exe"),"-hide_banner","-loglevel","error","-y","-f","rawvideo","-pix_fmt","rgb24",
        "-s",f"{w}x{h}","-r",str(rate),"-i","-","-an","-c:v","libx264","-crf","19","-preset","fast",
        "-threads","4","-pix_fmt","yuv420p","-movflags","+faststart",str(assets/"Prism Loop.mp4")]
with subprocess.Popen(args,stdin=subprocess.PIPE) as proc:
    for i in range(frames):
        t=i/frames
        scene=image*(.84+.10*np.cos(2*np.pi*t))
        for j,tone in enumerate(tones):
            phase=axis*(2.7+j*.31) + t*(1+j) + .13*np.sin(2*np.pi*t+y*3.1+j*.45)+j/3
            dist=np.abs((phase+.5)%1.-.5)
            light=(.58*np.exp(-dist*dist/.00014)+.09*np.exp(-dist*dist/.012))*border
            scene+=light[:,:,None]*tone
        proc.stdin.write(np.clip(scene,0,255).astype("uint8").tobytes())
    proc.stdin.close()
    if proc.wait():
        raise SystemExit("Encoder failed")
