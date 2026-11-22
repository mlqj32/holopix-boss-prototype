"""Incremental jump/landing import; does not touch scenes or other animations.

Source positions are zero-based in the sorted archive. Frames 8..14 clip the
crown at the source image edge; exclude them, rather than shipping a cut head.
Airborne frame 15 retains the lifted leg without the cropped head. One constant
scale preserves squash on landing; remove source translation, not pose changes.
"""
from pathlib import Path
from zipfile import ZipFile
import io, json
import numpy as np
from scipy import ndimage as ndi
from PIL import Image, ImageDraw, ImageOps

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT/'Assets/Art/Imported/HolopixDelivery'
REVIEW = ROOT/'Captures/JumpReview'
STATES = {'Jump': ([6,7,15], .16), 'Fall': ([15], .12),
          'Land': ([21,22,23,24,25,26,27], .24)}
# Foot contact plane, measured in original canvases. Frame 15 is airborne:
# restore its baked 11px lift so the Rigidbody alone supplies the trajectory.
FLOOR = {6:747,7:741,15:735,21:746,22:746,23:746,24:747,25:747,26:747,27:747}
# Centre of the pelvis/torso, independent of hair and arm silhouette width.
CENTRE = {6:657,7:645,15:643,21:655,22:649,23:655,24:661,25:669,26:658,27:650}
SCALE = 432/700

def prepare(raw):
    # Process a tight, padded RGB crop one frame at a time, avoiding full-archive
    # float64 caches and preserving the original white costume panels.
    rgb = np.asarray(raw.convert('RGB'))
    lo, hi = rgb.min(2), rgb.max(2)
    white = (lo>237)&((hi-lo)<16)
    seed = np.zeros(white.shape, bool)
    seed[0,:]=seed[-1,:]=True;seed[:,0]=seed[:,-1]=True
    outside = ndi.binary_propagation(seed&white, mask=white)
    solid = ~outside
    solid |= ndi.binary_fill_holes(ndi.binary_closing(solid,iterations=3))
    labels,_ = ndi.label(solid)
    sizes = np.bincount(labels.ravel());sizes[0]=0
    body = labels==sizes.argmax()
    solid &= ndi.binary_dilation(body,iterations=5)
    alpha = np.minimum(1,ndi.distance_transform_edt(solid).astype('float32')/1.35)
    # Decontaminate the antialiased white matte at the silhouette, rather than
    # keying white stockings/cuffs out of the opaque interior.
    color = rgb.astype('float32')
    edge=(alpha>0)&(alpha<1)
    a=alpha[edge,None]
    color[edge]=np.clip((color[edge]-255*(1-a))/a,0,255)
    rim=(alpha>0)&(ndi.distance_transform_edt(solid)<=1.01)&(lo>218)&((hi-lo)<12)
    alpha[rim]*=np.clip((248-lo[rim].astype('float32'))/30,0,1)
    rgba=np.dstack((color.astype('uint8'),np.round(alpha*255).astype('uint8')))
    rgba[rgba[:,:,3]==0,:3]=0
    return Image.fromarray(rgba)

def main():
    REVIEW.mkdir(parents=True,exist_ok=True)
    records=[];tiles=[]
    with ZipFile('D:/萝薇跳跃和落地.zip') as archive:
        files=sorted(f for f in archive.namelist() if f.lower().endswith('.png'))
        for state,(indices,duration) in STATES.items():
            folder=OUT/'Rovi'/'JumpDelivery'/state;folder.mkdir(parents=True,exist_ok=True)
            frames=[]
            for j,index in enumerate(indices):
                crop=Image.open(io.BytesIO(archive.read(files[index]))).convert('RGB').crop((420,0,960,768))
                cut=prepare(crop)
                resized=cut.resize((round(cut.width*SCALE),round(cut.height*SCALE)),Image.Resampling.LANCZOS)
                canvas=Image.new('RGBA',(512,512))
                canvas.alpha_composite(resized,(round(256-(CENTRE[index]-420)*SCALE),round(504-FLOOR[index]*SCALE)))
                # This archive faces LEFT, while the running/attack archives and
                # RoviVisuals.sourceFacesRight use RIGHT. Normalize the artwork
                # around the existing centered pivot; do not invert gameplay facing.
                canvas=ImageOps.mirror(canvas)
                file=folder/f'frame_{j:03d}.png';canvas.save(file)
                frames.append(file.relative_to(ROOT).as_posix())
                tile=Image.new('RGB',(256,280),'#182d43')
                thumb=canvas.resize((256,256),Image.Resampling.LANCZOS);tile.paste(thumb,(0,0),thumb)
                d=ImageDraw.Draw(tile);d.line((0,252,255,252),fill='#3a7090');d.text((8,262),f'{state} / source {index}',fill='white');tiles.append(tile)
            records.append(dict(actor='Rovi',state=state,frames=frames,fps=len(indices)/duration,
                loop=False,ppu=240,playerPivot=True,source='萝薇跳跃和落地.zip',indices=indices,
                originalFiles=[files[i] for i in indices],canvasSize=512,mirroredHorizontally=True))
    sheet=Image.new('RGB',(256*6,280*2),'#182d43')
    for j,tile in enumerate(tiles):sheet.paste(tile,(j%6*256,j//6*280))
    sheet.save(REVIEW/'PreparedPoses.jpg')
    path=OUT/'delivery-manifest.json';manifest=json.loads(path.read_text(encoding='utf-8'))
    manifest['animations']=[e for e in manifest['animations'] if not(e['actor']=='Rovi' and e['state'] in STATES)] + records
    manifest['notes']=[n for n in manifest['notes'] if not n.startswith('跳跃包')]
    note='跳跃、下落和落地已接入跳跃包；剔除8至14号裁头帧；脚底/躯干对齐，保留落地蹲伏；空中轨迹由物理驱动；原包朝左，导入时水平镜像统一为朝右。'
    manifest['notes']=[n for n in manifest['notes'] if not n.startswith('跳跃、下落和落地已接入跳跃包')]+[note]
    path.write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
    print('Prepared Jump/Fall/Land: '+str(sum(len(e['frames']) for e in records))+' sprites; source ZIP untouched.')
    # Keep this legacy entry point safe: its landing extraction is still used,
    # but the former 3-frame/1-frame airborne manifest must not be restored.
    from prepare_airborne_motion import main as prepare_air_motion
    prepare_air_motion()

if __name__=='__main__':main()
