"""Copy requested music, trim only voice silence, and pre-extract the opening pose."""
from pathlib import Path
import shutil,subprocess,json,os
import imageio_ffmpeg

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'Assets/Audio/Imported'

def main():
    OUT.mkdir(parents=True,exist_ok=True)
    music=Path(os.environ.get('HOLOPIX_MUSIC_SOURCE', ROOT/'SourceInputs/IceMirrorEcho.mp3'))
    voice=Path(os.environ.get('HOLOPIX_ULTIMATE_VOICE_SOURCE', ROOT/'SourceInputs/RoviUltimateVoice.wav'))
    shutil.copy2(music,OUT/'IceMirrorEcho.mp3')
    ffmpeg=imageio_ffmpeg.get_ffmpeg_exe()
    # Speech occupies ~0.40..3.55s. Retain a short lead-in/tail, natural pitch and
    # the original pause between phrases; the original 4.1s WAV remains untouched.
    subprocess.run([ffmpeg,'-hide_banner','-loglevel','error','-y','-i',str(voice),
        '-af','atrim=start=0.36:end=3.64,asetpts=PTS-STARTPTS,afade=t=in:d=0.015,afade=t=out:st=3.25:d=0.03',
        '-ar','44100','-ac','2','-c:a','pcm_s16le',str(OUT/'RoviUltimateVoice.wav')],check=True)
    poster=ROOT/'Assets/Video/RoviUltimateOpening.png'
    subprocess.run([ffmpeg,'-hide_banner','-loglevel','error','-y',
        '-i',str(ROOT/'Assets/Video/RoviUltimateHolopix.mp4'),'-frames:v','1',str(poster)],check=True)
    # Windows Media Foundation can stall after a live playbackSpeed change.
    # Bake the same full-length fast-forward into a silent, streaming-friendly clip.
    source=ROOT/'Assets/Video/RoviUltimateHolopix.mp4'
    duration=imageio_ffmpeg.count_frames_and_secs(str(source))[1]
    speed=duration/3.3
    subprocess.run([ffmpeg,'-hide_banner','-loglevel','error','-y','-i',str(source),
        '-an','-vf',f'setpts=(PTS-STARTPTS)/{speed:.8f},fps=30',
        '-c:v','libx264','-profile:v','baseline','-pix_fmt','yuv420p','-bf','0',
        '-g','15','-crf','18','-preset','fast','-movflags','+faststart',
        '-color_primaries','bt709','-color_trc','bt709','-colorspace','bt709',
        str(ROOT/'Assets/Video/RoviUltimateFast.mp4')],check=True)
    (ROOT/'Logs/experience-media.json').write_text(json.dumps(dict(
        music=music.name,voice=voice.name,voiceTrim=[.36,3.64],targetCinematicSeconds=3.3,
        originalVideoRetained=True,bakedPlaybackSpeed=speed),ensure_ascii=False,indent=2),encoding='utf-8')
    print('Prepared streaming music, natural-speed 3.28s voice and immediate opening poster.')

if __name__=='__main__':main()
