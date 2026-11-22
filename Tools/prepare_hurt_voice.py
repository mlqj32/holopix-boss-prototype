"""Trim only source-edge silence; preserve supplied voice pitch and sample rate."""
from pathlib import Path
import wave,json,os
import numpy as np
ROOT=Path(__file__).resolve().parents[1]
source=Path(os.environ.get('HOLOPIX_HURT_VOICE_SOURCE', ROOT/'SourceInputs/RoviHurtVoice.wav'))
out=ROOT/'Assets/Audio/Imported/RoviHurtVoice.wav'
with wave.open(str(source),'rb') as w:
    params=w.getparams();assert params.sampwidth==2
    frames=np.frombuffer(w.readframes(params.nframes),dtype='<i2').reshape(-1,params.nchannels)
    envelope=np.max(np.abs(frames.astype('int32')),axis=1)
    active=np.flatnonzero(envelope>128);assert len(active)>0
    start=max(0,int(active[0]) - round(params.framerate*.02))
    end=min(len(frames),int(active[-1])+1+round(params.framerate*.1))
    with wave.open(str(out),'wb') as target:
        target.setparams(params);target.writeframes(frames[start:end].tobytes())
report=dict(originalSeconds=params.nframes/params.framerate,removedStartSeconds=start/params.framerate,
    importedSeconds=(end-start)/params.framerate,sampleRate=params.framerate,source=source.name)
folder=ROOT/'Captures/DashHurtReview';folder.mkdir(parents=True,exist_ok=True)
(folder/'voice-import.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(report,ensure_ascii=False))
