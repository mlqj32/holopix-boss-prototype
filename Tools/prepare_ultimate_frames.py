"""Cache all frames of the existing fast-forward cinematic for deterministic playback."""
from pathlib import Path
import subprocess
import imageio_ffmpeg

root=Path(__file__).resolve().parents[1]
out=root/'Assets/Video/PreparedUltimate'
out.mkdir(parents=True,exist_ok=True)
subprocess.run([imageio_ffmpeg.get_ffmpeg_exe(),'-hide_banner','-loglevel','error','-y',
    '-i',str(root/'Assets/Video/RoviUltimateFast.mp4'),'-an','-vsync','0','-q:v','2',str(out/'frame_%03d.jpg')],check=True)
print(f'Prepared {len(list(out.glob("frame_*.jpg")))} full-resolution cinematic frames.')
