"""Pack actual native captures; these are not synthetic gameplay images."""
from pathlib import Path
import subprocess
from PIL import Image
import imageio_ffmpeg

root=Path(__file__).resolve().parents[1]
folder=root/'Captures/CommercialPass'
frames=sorted(folder.glob('Motion_*.png'))+sorted(folder.glob('Encounter_*.png'))
ffmpeg=imageio_ffmpeg.get_ffmpeg_exe()
video=folder/'CombatShowcase.mp4'
process=subprocess.Popen([ffmpeg,'-hide_banner','-loglevel','error','-y',
    '-f','rawvideo','-vcodec','rawvideo','-s','1280x720','-pix_fmt','rgb24','-r','10','-i','pipe:0',
    '-c:v','libx264','-preset','fast','-crf','20','-pix_fmt','yuv420p','-movflags','+faststart',str(video)],stdin=subprocess.PIPE)
for frame in frames:
    with Image.open(frame) as image:process.stdin.write(image.convert('RGB').tobytes())
process.stdin.close()
if process.wait():raise RuntimeError('Native preview encoding failed')
subprocess.run([ffmpeg,'-hide_banner','-loglevel','error','-y','-i',str(video),'-vf',
    'fps=10,scale=800:-1:flags=lanczos,split[s0][s1];[s0]palettegen=max_colors=128[p];[s1][p]paletteuse=dither=bayer:bayer_scale=4',
    str(folder/'CombatShowcase.gif')],check=True)
names=['01_Story','02_BattleHUD','05_ChargedRelease','08_PauseGuide','12_BossPhase2','11_Results']
contact=Image.new('RGB',(1440,1215))
for i,name in enumerate(names):
    with Image.open(folder/(name+'.png')) as image:contact.paste(image.resize((720,405)),(i%2*720,i//2*405))
contact.save(folder/'VisualReview.jpg')
print(f'Packed {len(frames)} native frames into GIF / MP4 and a six-shot contact sheet.')
