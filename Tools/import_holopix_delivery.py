"""Curated delivery import. Originals on D:/ are never changed.

Run before CuratedDeliveryImporter.ImportAndBuild in Unity.
Selections are zero-based positions in the numerically sorted original ZIP.
"""
from pathlib import Path
import io, json, shutil, zipfile, subprocess
import imageio_ffmpeg
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Assets/Art/Imported/HolopixDelivery'
REVIEW = ROOT / 'Captures/ImportReview'
OUT.mkdir(parents=True, exist_ok=True)
CACHE = {}


def source(name):
    if name not in CACHE:
        archive = zipfile.ZipFile(Path('D:/') / (name + '.zip'))
        files = sorted(f for f in archive.namelist() if f.lower().endswith('.png'))
        CACHE[name] = archive, files, {}
    return CACHE[name]


def cutout(name, index):
    archive, files, cache = source(name)
    if index in cache:
        return cache[index]
    rgb = np.array(Image.open(io.BytesIO(archive.read(files[index]))).convert('RGB'))
    # Remove near-white exterior only. Enclosed whites in the costume/eyes stay opaque.
    lo = rgb.min(axis=2).astype(float)
    hi = rgb.max(axis=2).astype(float)
    neutral_white = (lo > 237) & ((hi - lo) < 16)
    seed = np.zeros(lo.shape, bool)
    seed[0, :] = seed[-1, :] = True
    seed[:, 0] = seed[:, -1] = True
    exterior = ndi.binary_propagation(seed & neutral_white, mask=neutral_white)
    foreground = ~exterior
    if name.startswith('萝薇'):
        # White stockings sometimes have a tiny break in their generated outline.
        # Bridge only these small breaks and restore the enclosed costume interior.
        closed = ndi.binary_closing(foreground, iterations=4)
        interior = ndi.binary_fill_holes(closed)
        foreground |= interior
    else:
        # The mechanical death frames enclose a white floor between the hands.
        # A color key removes those large white islands; retain tiny specular highlights.
        foreground = ~neutral_white
        holes = ndi.binary_fill_holes(foreground) & ~foreground
        hl, _ = ndi.label(holes);hs=np.bincount(hl.ravel());hs[0]=0
        foreground |= holes & (hs[hl]<100)
        if name == 'BOSS死亡':
            ground_shadow = ((hi-lo)<18) & (lo>175)
            ground_shadow[:690,:] = False
            foreground &= ~ground_shadow
    labels, _ = ndi.label(foreground)
    sizes = np.bincount(labels.ravel())
    sizes[0] = 0
    body = labels == sizes.argmax()
    # Keep only nearby non-background details, not distant specks or AI shadows.
    nearby = ndi.binary_dilation(body, iterations=12)
    solid = foreground & nearby
    distance = ndi.distance_transform_edt(solid)
    alpha = np.clip(distance / 1.6, 0, 1)
    if name in ('BOSS攻击','小怪攻击'):
        # Generated cyan bloom was composited over white. Treat the pale aura as
        # light coverage, rather than importing a solid white splash around it.
        c=rgb.astype(float);r,g,b=c[:,:,0],c[:,:,1],c[:,:,2]
        aura=(g>175)&(b>205)&(b-r>8)&(g-r>5)&(lo>140)
        alpha[aura]*=np.clip((255-r[aura])/100,0,1)
    # Undo white matte at the antialiased silhouette, avoiding white borders on dark art.
    color = rgb.astype(float)
    edge = (alpha > 0) & (alpha < 1)
    color[edge] = np.clip((color[edge] - 255 * (1 - alpha[edge, None])) / alpha[edge, None], 0, 255)
    rgba = np.dstack([color.astype('uint8'), np.round(alpha * 255).astype('uint8')])
    image = Image.fromarray(rgba)
    yy, xx = np.where(body)
    bbox = (int(xx.min()), int(yy.min()), int(xx.max()) + 1, int(yy.max()) + 1)
    cache[index] = image, bbox
    return cache[index]


def render_set(actor, state, name, indices, duration, loop=False, base_name=None, base_indices=None):
    base_name = base_name or name
    base_indices = base_indices or indices
    boxes = [cutout(base_name, i)[1] for i in base_indices]
    is_player = actor == 'Rovi'
    is_sentry = actor == 'Sentry'
    size = 768 if is_sentry and state=='Attack' else 512 if is_player or is_sentry else 1024
    ppu = 240 if is_player else 300 if is_sentry else 160
    # Per-clip constant scale; never resize individual poses to their changing bounding boxes.
    reference_height = float(np.median([b[3] - b[1] for b in boxes]))
    factor = (432 if is_player else 288 if is_sentry else 528) / reference_height
    anchor_x = float(np.median([(b[0] + b[2]) / 2 for b in boxes]))
    anchor_y = float(np.median([b[3] for b in boxes])) if is_player else float(np.median([(b[1] + b[3]) / 2 for b in boxes]))
    folder = OUT / actor / state
    folder.mkdir(parents=True, exist_ok=True)
    frames, original = [], []
    for j, idx in enumerate(indices):
        image, bbox = cutout(name, idx)
        canvas = Image.new('RGBA', (size, size))
        resized = image.resize((round(image.width * factor), round(image.height * factor)), Image.Resampling.LANCZOS)
        y = (8 if is_player else size / 2) - anchor_y * factor
        if is_player:
            y = size - 8 - anchor_y * factor
            if state == 'Death':
                y = min(y, size-8-bbox[3]*factor)
        if actor == 'Guardian' and state == 'Death':
            # The boss floats while alive; let its collapsing shell settle onto the floor.
            y += min(1, j / max(1, len(indices) - 4)) * 76
        canvas.alpha_composite(resized, (round(size / 2 - anchor_x * factor), round(y)))
        # Preserve the exact unrefined new delivery separately from earlier clips
        # that occupied the same paths, such as the old idle-backed Cast.
        baseline=ROOT/'Captures/WhiteGapReview/AnimationBaselinesV3.zip'
        baseline.parent.mkdir(parents=True,exist_ok=True)
        key=f'canvas-{size}/'+actor+'/'+state+'/'+name+'.zip/'+str(idx)+f'/frame_{j:03d}.png'
        with zipfile.ZipFile(baseline,'a',zipfile.ZIP_DEFLATED) as z:
            if key not in z.namelist():
                data=io.BytesIO();canvas.save(data,format='PNG');z.writestr(key,data.getvalue())
        from refine_delivery_mattes import refine_rendered
        original_canvas=None
        if is_player and state=='Death' and idx==17:
            archive,files,_=source(name)
            raw=Image.open(io.BytesIO(archive.read(files[idx]))).convert('RGB')
            raw=raw.resize(resized.size,Image.Resampling.LANCZOS)
            original_canvas=Image.new('RGB',canvas.size,'white')
            original_canvas.paste(raw,(round(size/2-anchor_x*factor),round(y)))
        canvas,_=refine_rendered(canvas,actor,state,name+'.zip',idx,original_canvas)
        path = folder / f'frame_{j:03d}.png'
        canvas.save(path)
        frames.append(path.relative_to(ROOT).as_posix())
        original.append(source(name)[1][idx])
    record = dict(actor=actor, state=state, frames=frames, fps=len(indices) / duration,
                  loop=loop, ppu=ppu, playerPivot=is_player, source=name+'.zip', indices=indices,
                  originalFiles=original,canvasSize=size)
    make_review(actor+'_'+state, frames, duration, loop)
    return record


def make_review(name, frames, duration, loop):
    cells, gif = [], []
    for j, file in enumerate(frames):
        im = Image.open(ROOT/file).convert('RGBA')
        thumb = im.copy();thumb.thumbnail((180,180))
        tile = Image.new('RGB',(200,205),'#152538')
        tile.paste(thumb,((200-thumb.width)//2,8),thumb)
        ImageDraw.Draw(tile).text((8,188),str(j),fill='white')
        cells.append(tile)
        bg = Image.new('RGB',(320,320),'#152538')
        im.thumbnail((300,300));bg.paste(im,((320-im.width)//2,310-im.height),im);gif.append(bg)
    cols=min(8,len(cells));sheet=Image.new('RGB',(cols*200,((len(cells)+cols-1)//cols)*205),'#152538')
    for j,tile in enumerate(cells):sheet.paste(tile,((j%cols)*200,(j//cols)*205))
    sheet.save(REVIEW/(name+'_curated.jpg'))
    gif[0].save(REVIEW/(name+'.gif'),save_all=True,append_images=gif[1:],duration=round(duration*1000/len(frames)),loop=0 if loop else 1)


def main():
    selections = []
    def add(*args, **kwargs):selections.append(render_set(*args, **kwargs))
    idle=list(range(0,18,2))+list(range(14,0,-2))
    add('Rovi','Idle','萝薇站立',idle,1.6,True)
    add('Rovi','Run','萝薇跑步',[2,3,4,5,6,8,9,10,11,12],.72,True,base_indices=list(range(2,14)))
    # Jump/Fall/Land use the dedicated incremental jump importer below. Never
    # replace them with running poses when the full delivery is regenerated.
    add('Rovi','Dash','萝薇跑步',[3,4,5,6],.18,False,base_indices=list(range(2,14)))
    add('Rovi','Melee1','萝薇攻击1',[7,10,15,18,23,28,34,39],.29,base_indices=list(range(43)))
    add('Rovi','Melee2','萝薇重击',[3,6,8,9,10,12,14,16,19],.29,base_indices=list(range(43)))
    add('Rovi','Melee3','萝薇攻击3',[3,6,9,11,13,15,18,22,26,32,38,42],.43,base_indices=list(range(43)))
    add('Rovi','Shoot','萝薇攻击2',[20,21,23,25,27],.17,base_indices=list(range(43)))
    add('Rovi','Hurt','萝薇倒地',[8,10,11,10],.20,base_indices=[0,1,2,3,4])
    add('Rovi','Death','萝薇倒地',[0,4,7,10,12,14,16,17,18,19,20,21,23,28],1.05,base_indices=[0,1,2,3,4])
    add('Rovi','Victory','萝薇站立',idle,1.6,True)
    add('Rovi','Ultimate','萝薇攻击3',[3,6,9,11,13,15,18,22],.54,base_indices=list(range(43)))
    boss_idle=list(range(3,40,2))
    add('Guardian','Idle','BOSS待机',boss_idle,1.6,True)
    add('Guardian','Move','BOSS行走',list(range(2,40,2)),1.2,True)
    add('Guardian','Rush','BOSS行走',list(range(6,25,2)),.6,True,base_indices=list(range(2,40,2)))
    add('Guardian','Cast','BOSS攻击',[0,2,4,6,8,10,12,14,16,17,18,19,20,22,23,29,31,33,36,39,42],.85,False,base_indices=list(range(5)))
    add('Guardian','Phase','BOSS待机',list(range(12,39,2)),1.05,True,base_indices=boss_idle)
    hurt=[0,2,4,6,4,2,0]
    add('Guardian','Hurt','BOSS受击',hurt,.28,base_indices=[0,1,2,3,4])
    add('Guardian','Stagger','BOSS受击',hurt,.7,True,base_indices=[0,1,2,3,4])
    add('Guardian','Death','BOSS死亡',[7,8,10,12,14,16,18,20,22,23,24,25,26,27,28,30,33],1.5,base_name='BOSS待机',base_indices=boss_idle)
    selections.extend(render_sentries())
    # Front view is useful as an actual portrait, not as an airborne gameplay pose.
    portrait,bbox=cutout('萝薇正面',2)
    portrait=portrait.crop((bbox[0]-16,bbox[1],bbox[2]+16,bbox[1]+int((bbox[3]-bbox[1])*.64)))
    portrait.save(OUT/'RoviPortrait.png')
    shutil.copy2('D:/BOSS场景.png',OUT/'BossArena.png')
    video=ROOT/'Assets/Video/RoviUltimateHolopix.mp4'
    prepare_video(video)
    manifest={'animations':selections,'background':'Assets/Art/Imported/HolopixDelivery/BossArena.png',
              'video':'Assets/Video/RoviUltimateHolopix.mp4','groundLineFromTop':.835,
              'notes':['跳跃包正面转身：不用于横版空中状态，暂用新跑步包侧视腾空姿势。',
                       '受击包正面：主角暂用新倒地包侧视后仰；正面包用作对话立绘。',
                       'BOSS死亡前7帧机体顶部裁切且尺寸突变，排除；死亡尾部长时间重复趴地，截短。',
                       '施法已接入BOSS攻击序列；强化/突进复用待机或移动；小怪五组专用动作已接入。']}
    (OUT/'delivery-manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
    from prepare_jump_delivery import main as prepare_jump
    prepare_jump()
    final_entries=json.loads((OUT/'delivery-manifest.json').read_text(encoding='utf-8'))['animations']
    print(f'Prepared {len(final_entries)} animations, {sum(len(s["frames"]) for s in final_entries)} curated transparent frames, background, portrait and video.')


def prepare_video(destination):
    # Normalize the generated High-profile file for Windows Media Foundation.
    # Keep the original on D:/; baseline/no B-frames avoids Unity timestamp skew.
    subprocess.run([imageio_ffmpeg.get_ffmpeg_exe(),'-hide_banner','-loglevel','error','-y',
        '-i','D:/大招动画.mp4','-vf','setpts=PTS-STARTPTS,setparams=range=limited:color_primaries=bt709:color_trc=bt709:colorspace=bt709','-af','asetpts=PTS-STARTPTS',
        '-c:v','libx264','-preset','slow','-crf','18','-profile:v','baseline','-level:v','4.0',
        '-bf','0','-pix_fmt','yuv420p','-r','24','-fps_mode','cfr',
        '-color_primaries','bt709','-color_trc','bt709','-colorspace','bt709',
        '-c:a','aac','-ar','48000','-b:a','160k','-movflags','+faststart',str(destination)],check=True)


def render_sentries():
    records=[]
    for state,name,indices,duration,loop in [
        ('Idle','小怪待机',list(range(0,43,3)),1.2,True),
        ('Move','小怪移动',list(range(0,43,2)),1.1,True),
        ('Attack','小怪攻击',[0,2,4,6,8,9,10,11,12,13,14,16,18,24,32,42],.8,False),
        ('Hurt','小怪受击',[0,3,6,9,12,15,12,6,0],.24,False),
        ('Death','小怪死亡',[0,2,4,6,8,10,12,15,18,21,24,27,30,33,36,39,42],1.05,False)]:
        records.append(render_set('Sentry',state,name,indices,duration,loop,base_indices=list(range(5))))
    return records


if __name__=='__main__':main()
