"""Original code-drawn UI and motion VFX; all remain replaceable in the art desk.
These are authored game graphics, not claimed as Holopix-generated material.
"""
from pathlib import Path
import math
import numpy as np
from PIL import Image,ImageDraw,ImageFilter
ROOT=Path(__file__).resolve().parents[1]
UI=ROOT/'Assets/Art/UI/Polished';FX=ROOT/'Assets/Art/Effects/Polished'
UI.mkdir(parents=True,exist_ok=True);FX.mkdir(parents=True,exist_ok=True)

def icon(name,paint):
    im=Image.new('RGBA',(768,768));d=ImageDraw.Draw(im)
    paint(d);im.resize((256,256),Image.Resampling.LANCZOS).save(UI/(name+'.png'))
def line(d,points,width=12,fill='white'):d.line([(x*3,y*3) for x,y in points],fill=fill,width=width*3,joint='curve')
def poly(d,points,fill='white'):d.polygon([(x*3,y*3) for x,y in points],fill=fill)
def melee(d):
    d.arc((135,135,660,660),205,335,fill='white',width=21)
    d.arc((180,180,690,690),190,310,fill=(255,255,255,145),width=9)
    poly(d,[(62,182),(94,155),(179,56),(186,67),(106,167),(82,198)])
    line(d,[(70,158),(101,187)],7);line(d,[(66,190),(52,207)],6)
def ranged(d):
    poly(d,[(51,151),(162,104),(202,108),(177,132),(66,163)])
    poly(d,[(173,83),(222,96),(199,138),(193,113)])
    line(d,[(39,114),(114,94)],5);line(d,[(54,181),(127,156)],4)
    poly(d,[(124,70),(129,53),(134,70),(152,75),(134,80),(129,98),(124,80),(107,75)])
def charge(d):
    for y in [90,128,166]:line(d,[(29,y+12),(120,y)],4)
    poly(d,[(98,114),(163,110),(151,76),(227,128),(151,180),(163,146),(98,142)])
    line(d,[(125,64),(139,50),(139,75)],4)
def dash(d):
    for i in range(3):poly(d,[(41+i*43,60),(83+i*43,128),(41+i*43,196),(66+i*43,196),(111+i*43,128),(66+i*43,60)])
    line(d,[(35,128),(8,128)],4)
def ultimate(d):
    points=[]
    for i in range(16):
        a=i*math.pi/8-math.pi/2;r=102 if i%4==0 else 61 if i%2==0 else 22
        points.append((128+math.cos(a)*r,128+math.sin(a)*r))
    poly(d,points)
    d.ellipse((117,117,651,651),outline=(255,255,255,100),width=6)
    poly(d,[(128,112),(144,128),(128,144),(112,128)],fill=(0,0,0,0))
for name,func in [('Melee',melee),('Ranged',ranged),('Charged',charge),('Dash',dash),('Ultimate',ultimate)]:icon(name,func)

# Nine-sliced bevel with restrained corner geometry; tint comes from the live UI.
panel=Image.new('RGBA',(128,128));d=ImageDraw.Draw(panel)
d.polygon([(14,0),(114,0),(128,14),(128,114),(114,128),(14,128),(0,114),(0,14)],fill='white')
panel.save(UI/'Panel.png');Image.new('RGBA',(8,8),'white').save(UI/'White.png')
dial=Image.new('RGBA',(768,768));d=ImageDraw.Draw(dial)
d.ellipse((36,36,732,732),outline=(255,255,255,205),width=9);d.ellipse((66,66,702,702),outline=(255,255,255,90),width=3)
for i in range(32):
    a=i*math.tau/32;r1=109 if i%4==0 else 114
    line(d,[(128+math.cos(a)*r1,128+math.sin(a)*r1),(128+math.cos(a)*120,128+math.sin(a)*120)],2)
dial.resize((256,256),Image.Resampling.LANCZOS).save(UI/'Dial.png')
portrait=Image.open(ROOT/'Assets/Art/Imported/HolopixDelivery/RoviPortrait.png').convert('RGBA')
box=portrait.getbbox();portrait=portrait.crop((box[0],box[1],box[2],min(box[3],box[1]+int((box[2]-box[0])*1.25))))
portrait.thumbnail((212,244),Image.Resampling.LANCZOS)
badge=Image.new('RGBA',(256,288));badge.alpha_composite(portrait,((256-portrait.width)//2,18));badge.save(UI/'RoviBadge.png')

size=512;y,x=np.mgrid[:size,:size].astype('float32');x=(x-255.5)/256;y=(255.5-y)/256
r=np.sqrt(x*x+y*y);a=np.arctan2(y,x)
def export(name,index,rgb,alpha):
    rgba=np.empty((size,size,4),dtype='uint8')
    rgba[:,:,:3]=np.clip(rgb,0,255).astype('uint8');rgba[:,:,3]=np.clip(alpha*255,0,255).astype('uint8')
    rgba[rgba[:,:,3]==0,:3]=0
    folder=FX/name;folder.mkdir(exist_ok=True);Image.fromarray(rgba).save(folder/f'frame_{index:02d}.png')
for i in range(16):
    t=(i+1)/16;theta=(a+math.pi*.3)%(math.tau)
    span=min(4.6,.6+t*7);q=np.clip(theta/max(.01,span),0,1);visible=(theta<span)
    taper=np.maximum(0,np.sin(q*math.pi))
    width=.017+.07*taper**1.5
    radius=.66+.02*np.sin(theta*2)
    distance=np.abs(r-radius)
    ribbon=np.exp(-(distance/width)**2)*visible*taper**.4
    core=np.exp(-(distance/(width*.23+.002))**2)*visible
    echo=np.exp(-((r-.78)/.009)**2)*visible*np.sin(q*math.pi)
    glow=np.exp(-(distance/.13)**2)*visible*.16
    fade=min(1,(1-t)*4+.05)
    alpha=np.clip((ribbon*.83+core*.7+echo*.5+glow)*fade,0,1)
    rgb=np.zeros((size,size,3),dtype='float32');rgb[:]=(255,185,220);rgb+=core[:,:,None]*np.array((0,65,35),dtype='float32')
    export('Slash',i,rgb,alpha)
for i in range(14):
    t=(i+1)/14;radius=.56+t*.18;dist=np.abs(r-radius)
    filigree=(.48+.52*np.sin(a*8+t*5)**8)
    rings=np.exp(-(dist/.009)**2)+np.exp(-((r-radius+.055)/.004)**2)*.4
    petals=np.exp(-((r-radius-.05-.026*np.cos(a*12+t*2))/.008)**2)*.45
    ticks=np.exp(-((r-radius-.09)/.035)**6)*(np.cos(a*24+t*2)>.96)*.7
    alpha=np.clip((rings+petals*filigree+ticks)*min(1,(1-t)*4+.04),0,1)
    rgb=np.empty((size,size,3),dtype='float32');rgb[:]=(225,243,255)
    export('Ring',i,rgb,alpha)
for i in range(10):
    t=(i+1)/10;radius=.03+t*.45
    ray=np.exp(-(np.abs(x)/(.014+(1-t)*.01))**1.2)*np.exp(-(np.abs(y)/(.14+.5*t))**2)
    rays=ray+np.exp(-(np.abs(y)/(.018+(1-t)*.01))**1.2)*np.exp(-(np.abs(x)/(.13+.55*t))**2)
    ring=np.exp(-((r-radius)/.01)**2)*.4
    alpha=np.clip((rays+ring+np.exp(-(r/(.09+.1*t))**2)*.5)*(1-t)**.65,0,1)
    rgb=np.empty((size,size,3),dtype='float32');rgb[:]=(255,235,250);export('Muzzle',i,rgb,alpha)
for i in range(12):
    t=i/12;pulse=.88+.12*math.sin(t*math.tau)
    shape=np.clip(1-np.abs(x)/.29-np.abs(y)/.84,0,1)
    edge=np.exp(-((np.abs(x)/.29+np.abs(y)/.84-1)/.025)**2)
    core=np.exp(-((x/.065)**2+(y/.43)**2))
    alpha=np.clip(shape*.86+edge*.85+core*.5,0,1)*pulse
    rgb=np.empty((size,size,3),dtype='float32');rgb[:]=(148,213,244);rgb+=core[:,:,None]*np.array((107,42,11),dtype='float32')
    rgb+=(x>0)[:,:,None]*np.array((35,20,8),dtype='float32')
    export('Shard',i,rgb,alpha)
print('Prepared 52 motion VFX frames, five skill icons, panel, dial and portrait. Font is SIL OFL Noto Sans CJK.')
