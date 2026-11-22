"""Build a preview from actual Unity camera captures, at measured capture times."""
from pathlib import Path
from PIL import Image
ROOT=Path(__file__).resolve().parents[1]
folder=ROOT/'Captures/JumpPlaytest'
files=sorted(folder.glob('Sequence_*.png'))
frames=[Image.open(f).convert('RGB').resize((768,432),Image.Resampling.LANCZOS) for f in files]
times=[f.stat().st_mtime for f in files]
durations=[max(20,round((b-a)*1000/10)*10) for a,b in zip(times,times[1:])]+[500]
# Shared palette keeps the stationary background from flickering between frames.
palette=frames[len(frames)//3].quantize(colors=224)
indexed=[frame.quantize(palette=palette,dither=Image.Dither.NONE) for frame in frames]
indexed[0].save(folder/'跳跃落地实机.gif',save_all=True,append_images=indexed[1:],
    duration=durations,loop=0,optimize=False,disposal=1)
print('Saved native jump/landing preview, '+str(len(frames))+' captured frames.')
