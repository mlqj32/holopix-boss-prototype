"""Source-driven jump/apex/fall motion, with optical-flow in-betweens.

The supplied 28-frame animation has a cropped crown in frames 8..14. Keep
complete poses 6, 7 and 15..20, and interpolate their motion rather than
duplicating the old three-frame jump or using a static falling sprite.
"""
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
import io, json, math
import numpy as np
import cv2
from scipy.interpolate import RBFInterpolator
from PIL import Image, ImageDraw, ImageOps
from prepare_jump_delivery import prepare

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'Assets/Art/Imported/HolopixDelivery/Rovi/AirMotion'
REVIEW=ROOT/'Captures/JumpPolish'
CENTRE={6:657,7:645,15:643,16:646,17:648,18:650,19:651,20:651}
FLOOR={6:747,7:741,15:735,16:746,17:746,18:746,19:746,20:746}
SCALE=432/700
# Anatomical scanlines (crown, eyes, collar, waist, hip, knee, ankle, sole).
# Match large squash/extension before estimating local limb motion. Raw flow
# cannot reliably match a head that moves 70px between source poses.
ROWS={6:[130,179,212,269,330,384,458,500],7:[77,128,158,231,295,357,458,500],
15:[72,123,159,229,294,357,458,500],16:[142,193,226,297,350,397,466,500],
17:[134,185,218,290,348,394,462,500],18:[126,177,210,279,342,390,462,500],
19:[114,165,199,266,334,386,461,500],20:[104,155,190,259,326,380,459,500]}
HANDS={6:[(190,318),(303,317)],7:[(192,263),(340,230)],15:[(162,178),(337,121)],
16:[(175,311),(345,235)],17:[(171,328),(343,273)],18:[(188,331),(341,271)],
19:[(194,308),(340,234)],20:[(193,275),(337,210)]}
cv2.setNumThreads(2)
grid_y,grid_x=np.mgrid[:512,:512].astype('float32')

def premult(image):
    a=np.asarray(image).astype('float32')/255
    a[:,:,:3]*=a[:,:,3:4]
    return a

def unpremult(a):
    a=a.copy();a[:,:,:3]/=np.maximum(.0001,a[:,:,3:4]);a[a[:,:,3]<1/255]=0
    return Image.fromarray(np.round(np.clip(a,0,1)*255).astype('uint8'))

def flow(a,b):
    def gray(image):
        rgb=np.asarray(image).astype('float32');alpha=rgb[:,:,3:4]/255
        composite=rgb[:,:,:3]*alpha+np.array([24,45,67])*(1-alpha)
        return cv2.cvtColor(composite.astype('uint8'),cv2.COLOR_RGB2GRAY)
    engine=cv2.DISOpticalFlow_create(cv2.DISOPTICAL_FLOW_PRESET_MEDIUM)
    engine.setFinestScale(0)
    return engine.calc(gray(a),gray(b),None)

def warp(a,velocity,t):
    # Invert the forward displacement field at the destination, avoiding the
    # double contour produced by plain alpha crossfades of moving limbs.
    mx,my=grid_x.copy(),grid_y.copy()
    for _ in range(4):
        sampled=cv2.remap(velocity,mx,my,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)
        mx=grid_x-t*sampled[:,:,0];my=grid_y-t*sampled[:,:,1]
    return cv2.remap(a,mx,my,cv2.INTER_CUBIC,borderMode=cv2.BORDER_CONSTANT)

def sequence(poses,keys,count):
    cache={};result=[]
    for i in range(count):
        t=i/(count-1)
        segment=next((j for j in range(len(keys)-1) if t<=keys[j+1][0]),len(keys)-2)
        at,ai=keys[segment];bt,bi=keys[segment+1];fraction=np.clip((t-at)/(bt-at),0,1)
        if ai==bi or fraction<.0001:frame=poses[ai].copy()
        elif fraction>.9999:frame=poses[bi].copy()
        else:
            pair=(ai,bi)
            if pair not in cache:
                ar=np.array([0]+ROWS[ai]+[511],dtype='float32');br=np.array([0]+ROWS[bi]+[511],dtype='float32');mid=(ar+br)/2
                def align(image,source):
                    sy=np.interp(grid_y,mid,source).astype('float32')
                    return unpremult(cv2.remap(premult(image),grid_x,sy,cv2.INTER_CUBIC,borderMode=cv2.BORDER_CONSTANT))
                aa,bb=align(poses[ai],ar),align(poses[bi],br)
                def hands(index,rows):
                    return np.array([(x,np.interp(y,rows,mid)) for x,y in HANDS[index]],dtype='float32')
                ah,bh=hands(ai,ar),hands(bi,br);mh=(ah+bh)/2
                # Keep face and torso fixed while pre-aligning raised palms.
                # This gives flow a useful initialization for the 7->15 lift.
                pins=np.array([(x,y) for x in [0,220,285,511] for y in [0,80,130,180,230,290,350,450,511]],dtype='float32')
                def arms(image,source,target):
                    src=np.concatenate((pins,source));dst=np.concatenate((pins,target))
                    inverse=RBFInterpolator(dst,src-dst,kernel='thin_plate_spline',smoothing=1)
                    coarse=np.stack(np.meshgrid(np.linspace(0,511,129),np.linspace(0,511,129)),axis=-1).astype('float32')
                    delta=inverse(coarse.reshape(-1,2)).reshape(129,129,2).astype('float32')
                    delta=cv2.resize(delta,(512,512),interpolation=cv2.INTER_CUBIC)
                    return unpremult(cv2.remap(premult(image),grid_x+delta[:,:,0],grid_y+delta[:,:,1],cv2.INTER_CUBIC,borderMode=cv2.BORDER_CONSTANT))
                aa,bb=arms(aa,ah,mh),arms(bb,bh,mh)
                cache[pair]=(flow(aa,bb),flow(bb,aa),premult(aa),premult(bb),ar,br,mid,ah,bh,mh,arms)
            ab,ba,aa,bb,ar,br,mid,ah,bh,mh,arms=cache[pair]
            a=warp(aa,ab,float(fraction));b=warp(bb,ba,float(1-fraction))
            # Disoccluded hands/hair must remain a single opaque drawing. A
            # crossfade invents transparent extra limbs when the two flows
            # disagree. Select the temporally nearest reprojected drawing.
            merged=a if fraction<.5 else b
            merged=premult(arms(unpremult(merged),mh,ah*(1-fraction)+bh*fraction))
            target=ar*(1-fraction)+br*fraction
            sy=np.interp(grid_y,target,mid).astype('float32')
            frame=unpremult(cv2.remap(merged,grid_x,sy,cv2.INTER_CUBIC,borderMode=cv2.BORDER_CONSTANT))
        result.append(frame)
    return result

def apex(standing,count):
    # Air resistance moves the loose hair and hem, while the torso stays stable.
    # This is a small secondary motion, not a whole-character bob or a root offset.
    image=premult(standing);result=[]
    x=(grid_x-256)/256;lower=np.clip((grid_y-110)/270,0,1)
    hair=np.clip((np.abs(x)-.13)/.28,0,1)*lower
    for i in range(count):
        phase=i/count*math.tau
        dx=np.sin(phase+grid_y*.014)*hair*2.8
        dy=np.cos(phase+grid_x*.007)*hair*1.2
        result.append(unpremult(cv2.remap(image,grid_x+dx.astype('float32'),grid_y+dy.astype('float32'),cv2.INTER_CUBIC,borderMode=cv2.BORDER_CONSTANT)))
    return result

def toe_push(image,strength):
    """Local lower-body rig: extend knees, raise heels, keep toes on the pivot.

    The first visible pose is already pushing off. There is no crouch playing
    after the Rigidbody has left the ground, nor a new input/physics delay.
    Head, costume and palms are pinned; this is source-art deformation.
    """
    pins=[(x,y) for x in [0,160,220,256,290,355,511] for y in [0,80,140,210,285]]
    pins += [(0,511),(160,511),(212,511),(290,511),(355,511),(511,511)]
    source=np.array(pins+[(239,310),(268,315),(253,360),(275,362),
                          (229,454),(256,462),(221,470),(249,475),
                          (240,490),(272,501)],dtype='float32')
    targets=np.array(pins+[(239,310),(268,315),(238,367),(267,370),
                           (235,450),(265,454),(230,460),(259,464),
                           (240,500),(272,501)],dtype='float32')
    dest=source+(targets-source)*strength
    inverse=RBFInterpolator(dest,source-dest,kernel='thin_plate_spline',smoothing=.1)
    coarse=np.stack(np.meshgrid(np.linspace(0,511,129),np.linspace(0,511,129)),axis=-1).astype('float32')
    delta=inverse(coarse.reshape(-1,2)).reshape(129,129,2).astype('float32')
    delta=cv2.resize(delta,(512,512),interpolation=cv2.INTER_CUBIC)
    return unpremult(cv2.remap(premult(image),grid_x+delta[:,:,0],grid_y+delta[:,:,1],cv2.INTER_CUBIC,borderMode=cv2.BORDER_CONSTANT))

def main():
    REVIEW.mkdir(parents=True,exist_ok=True);OUT.mkdir(parents=True,exist_ok=True)
    backup=REVIEW/'BeforeAirMotion.zip'
    if not backup.exists():
        paths=[ROOT/'Assets/Scripts/PlayerController.cs',ROOT/'Assets/Data/RoviVisuals.asset',ROOT/'Assets/Art/Imported/HolopixDelivery/delivery-manifest.json']
        paths+=list((ROOT/'Assets/Animation').glob('*.controller'))
        paths+=[ROOT/f'Assets/Animation/Holopix_Rovi_{s}.anim' for s in ['Jump','Fall','Land']]
        with ZipFile(backup,'w',ZIP_DEFLATED) as archive:
            for path in paths:
                if path.exists():archive.write(path,path.relative_to(ROOT))
    poses={}
    with ZipFile('D:/萝薇跳跃和落地.zip') as archive:
        files=sorted(f for f in archive.namelist() if f.lower().endswith('.png'))
        for index in CENTRE:
            raw=Image.open(io.BytesIO(archive.read(files[index]))).convert('RGB').crop((420,0,960,768))
            cut=prepare(raw);scaled=cut.resize((round(cut.width*SCALE),round(cut.height*SCALE)),Image.Resampling.LANCZOS)
            canvas=Image.new('RGBA',(512,512));canvas.alpha_composite(scaled,(round(256-(CENTRE[index]-420)*SCALE),round(504-FLOOR[index]*SCALE)))
            poses[index]=ImageOps.mirror(canvas)
    # Complete poses supply the limb motion; no cropped head is repaired by guessing.
    takeoff=[toe_push(poses[7],s) for s in [.35,1,.85,.45,0]]
    # The 67ms push-off is sampled at 60Hz; keep the remaining airborne
    # extension smooth without stretching a crouch across the rising arc.
    jump=takeoff+sequence(poses,[(0,7),(1,15)],10)[1:]
    jump_times=[0,1/60,2/60,3/60,4/60]+np.linspace(.093,.30,9).tolist()
    clips={
        'Jump':(jump,.32,False,[7,15]),
        'Apex':(apex(poses[15],8),.28,True,[15]),
        'Fall':(sequence(poses,[(0,15),(.24,16),(.44,17),(.64,18),(.82,19),(1,20)],12),.28,False,[15,16,17,18,19,20]),
        'FallLoop':(sequence(poses,[(0,20),(.5,19),(1,20)],17)[:-1],.64,True,[20,19,20]),
    }
    records=[]
    sheet=Image.new('RGB',(192*8,218*7),'#182d43');slot=0
    for state,(frames,duration,loop,indices) in clips.items():
        folder=OUT/state;folder.mkdir(exist_ok=True);paths=[];preview=[]
        for i,frame in enumerate(frames):
            path=folder/f'frame_{i:03d}.png';frame.save(path);paths.append(path.relative_to(ROOT).as_posix())
            tile=Image.new('RGB',(192,218),'#182d43');thumb=frame.resize((192,192),Image.Resampling.LANCZOS);tile.paste(thumb,(0,0),thumb)
            ImageDraw.Draw(tile).text((6,198),f'{state} {i+1:02}',fill='white');sheet.paste(tile,(slot%8*192,slot//8*218));slot+=1
            bg=Image.new('RGB',(320,320),'#182d43');thumb=frame.resize((320,320),Image.Resampling.LANCZOS);bg.paste(thumb,(0,0),thumb);preview.append(bg)
        times=jump_times if state=='Jump' else [i*duration/len(frames) for i in range(len(frames))]
        preview[0].save(REVIEW/(state+'_Prepared.gif'),save_all=True,append_images=preview[1:],duration=[max(10,round((b-a)*1000)) for a,b in zip(times,times[1:]+[duration])],loop=0 if loop else 1)
        records.append(dict(actor='Rovi',state=state,frames=paths,frameTimes=times,fps=len(frames)/duration,duration=duration,loop=loop,ppu=240,playerPivot=True,
            source='萝薇跳跃和落地.zip',indices=indices,mirroredHorizontally=True,technique='source poses + bidirectional optical-flow in-betweens; Apex has local hair secondary motion'))
        if state=='Jump':records[-1]['technique']='source 7/15 + local knee/ankle/toe rig at 60Hz for the first 67ms + registered optical-flow in-betweens; no physics delay'
    sheet.save(REVIEW/'PreparedAirMotion.jpg')
    path=ROOT/'Assets/Art/Imported/HolopixDelivery/delivery-manifest.json';manifest=json.loads(path.read_text(encoding='utf-8'))
    manifest['animations']=[entry for entry in manifest['animations'] if not(entry['actor']=='Rovi' and entry['state'] in clips)]+records
    manifest['notes']=[n for n in manifest.get('notes',[]) if not n.startswith('空中动作精修：')]+['空中动作精修：14帧起跳，前67毫秒局部伸膝、抬脚跟、脚尖蹬地；8帧滞空、12帧下落、16帧长下落循环；未使用裁头帧，起跳物理立即响应，落地动画保留。']
    path.write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
    print('Prepared 50 airborne sprites; 14-frame jump begins with 67ms toe push-off; original ZIP and landing preserved.')

if __name__=='__main__':main()
