"""Pose comparisons cropped from actual native movement playtest captures."""
from pathlib import Path
from PIL import Image,ImageDraw
import numpy as np
ROOT=Path(__file__).resolve().parents[1]
source=ROOT/'Captures/JumpPlaytest';out=ROOT/'Captures/JumpFacingReview'
out.mkdir(parents=True,exist_ok=True)
sheet=Image.new('RGB',(1350,560),'#182d43')
for row,side in enumerate(['Right','Left']):
    for col,phase in enumerate(['Run','Takeoff','Air','Fall','Land']):
        image=Image.open(source/f'{side}_{col+1}_{phase}.png').convert('RGB')
        a=np.asarray(image)[:,390:570].astype('int16')
        pink=(a[:,:,0]>105)&(a[:,:,0]-a[:,:,1]>18)&(a[:,:,2]-a[:,:,1]>6)
        ys=np.where(pink)[0];assert len(ys)>0
        bottom=min(image.height,int(ys.max())+10)
        pose=image.crop((390,bottom-170,570,bottom)).resize((270,255),Image.Resampling.LANCZOS)
        sheet.paste(pose,(col*270,row*280+25))
        ImageDraw.Draw(sheet).text((col*270+10,row*280+7),side+' / '+phase,fill='white')
sheet.save(out/'JumpFacingNativeComparison.jpg',quality=92)
print('Saved actual Run / Takeoff / Air / Fall / Land comparisons in both directions.')
