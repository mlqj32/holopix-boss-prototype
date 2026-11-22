"""One-time, visually reviewed background islands; never key white clothes globally."""
from pathlib import Path
import json
import numpy as np
from PIL import Image
from scipy import ndimage as ndi

ROOT=Path(__file__).resolve().parents[1]
REVIEW=ROOT/'Captures/NewAnimationReview'
OUT=ROOT/'Tools/MatteMasks'
# IDs refer to the saved review sheet, not an unstable automatic classifier.
SELECTED={
 'Idle':[[21,33,42,52,55],[24,33,39,47,53],[20,31,36],[17,32,38],
         [23,37,43],[26,37,43,57],[26,41,50],[24,38,47,61],[20,35,43,60]],
 'Run':[[25,31,38],[25,55,60],[24,68,82,96],[31,51,54],[18,38,45],
        [30,51,79,92],[39,88,106],[26,47,56],[28,56],[22,63]],
 'Melee1':[[25,62,84,87],[9,62,82],[18,44,47,52,56,61,73],[44,88],
           [28,44,48,61,62],[27,41,56,63],[26,60,84],[34,76,91,105,111]],
 'Melee2':[[39],[35],[19,28,49],[14,42],[18,61,76],[41,65,85,97],
           [49,67,70,79],[40,56],[36,61,69]],
 'Melee3':[[83],[79], [74],[63],[],[],[59],[57,59],[70],[58,65],[62,64],[73,74,75,76]],
 'Shoot':[[16,110],[23,108],[25,83,87,88,119],[31,105,106],[23,76,79,83]],
 'Death':[[24,25,30,38],[21,24,29,35],[16,18,21,27],[23,31,33,43,45],
          [21,33,34,52],[27,30,31],[32,36,38],[]]
}

def main():
 OUT.mkdir(exist_ok=True)
 entries=json.loads((REVIEW/'components.json').read_text(encoding='utf-8'))
 manifest=json.loads((ROOT/'Assets/Art/Imported/HolopixDelivery/delivery-manifest.json').read_text(encoding='utf-8'))
 records=[]
 for state,frames in SELECTED.items():
  animation=next(e for e in manifest['animations'] if e['actor']=='Rovi' and e['state']==state)
  for j,ids in enumerate(frames):
   if not ids:continue
   entry=next(e for e in entries if e['state']==state and e['frame']==j)
   a=np.array(Image.open(ROOT/animation['frames'][j]));rgb=a[:,:,:3].astype(int)
   white=(rgb.min(2)>230)&(np.ptp(rgb,axis=2)<22)&(a[:,:,3]>64)
   labels,_=ndi.label(white);mask=np.isin(labels,ids)
   assert all(any(c['id']==i for c in entry['components']) for i in ids),(state,j,ids)
   # Only the one-pixel pale fringe immediately around the reviewed islands.
   mask|=ndi.binary_dilation(mask)&(rgb.min(2)>218)&(np.ptp(rgb,axis=2)<26)&(a[:,:,3]>0)
   name=state+'_'+str(entry['index'])+'.png'
   Image.fromarray((mask*255).astype('uint8')).save(OUT/name)
   records.append(dict(source=entry['source'],index=entry['index'],mask=name,pixels=int(mask.sum())))
 (OUT/'reviewed-gaps.json').write_text(json.dumps(records,ensure_ascii=False,indent=2),encoding='utf-8')
 print('Reviewed upper-body masks:',len(records),'pixels:',sum(e['pixels'] for e in records))

if __name__=='__main__':main()
