"""Targeted matte repairs; preserve canvas sizes, animation timing and native assets.

The ZIP stores pre-repair PNGs so repeating this command cannot erode silhouettes.
Actual white costume panels, hair highlights and ice facets are not global color-keyed.
"""
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
import numpy as np
import io, json, sys

ROOT=Path(__file__).resolve().parents[1]
REVIEW=ROOT/'Captures/WhiteGapReview'
BACKUP=REVIEW/'BeforeMatteRefinement.zip'
GAP_SEEDS={('萝薇跑步.zip',2):(283,350),('萝薇跑步.zip',5):(301,344),
           ('萝薇跑步.zip',11):(304,345),('萝薇攻击1.zip',23):(286,363)}
UPPER_MASKS=None

def reviewed_upper_mask(source,index):
    global UPPER_MASKS
    if UPPER_MASKS is None:
        path=ROOT/'Tools/MatteMasks/reviewed-gaps.json'
        UPPER_MASKS={}
        if path.exists():
            for entry in json.loads(path.read_text(encoding='utf-8')):
                UPPER_MASKS[(entry['source'],entry['index'])]=np.array(Image.open(path.parent/entry['mask']))>0
    return UPPER_MASKS.get((source,index))


def refine_rendered(image,actor,state,source,index,restoration_rgb=None):
    a=np.array(image.convert('RGBA')).copy();rgb=a[:,:,:3].astype(float);alpha=a[:,:,3].astype(float)
    lo=rgb.min(2);spread=rgb.max(2)-lo
    removed=restored=fringe=0
    upper=reviewed_upper_mask(source,index) if actor=='Rovi' else None
    if upper is not None:
        assert upper.shape==alpha.shape,'Reviewed mask canvas changed'
        removed+=int(np.count_nonzero(upper&(alpha>0)));alpha[upper]=0
        # Recover pink/grey edge colors from their white matte inside these gaps.
        # Restrict to two pixels around reviewed islands, preserving costume areas.
        trusted=~upper&(alpha>200)&((lo<210)|(spread>45))
        distance,nearest=ndi.distance_transform_edt(~trusted,return_indices=True)
        edge=ndi.binary_dilation(upper,iterations=2)&~upper&(alpha>0)&(distance<=4)
        fg=rgb[nearest[0][edge],nearest[1][edge]];color=rgb[edge]
        white_delta=255-fg
        coverage=np.clip(((255-color)*white_delta).sum(1)/np.maximum(1,(white_delta**2).sum(1)),0,1)
        a[edge,:3]=np.clip((color-255*(1-coverage[:,None]))/np.maximum(.01,coverage[:,None]),0,255).astype('uint8')
        alpha[edge]*=coverage
    seed=GAP_SEEDS.get((source,index)) if actor=='Rovi' else None
    if seed:
        white=(lo>232)&(spread<17)&(alpha>0)
        labels,n=ndi.label(white);x,y=seed;label=labels[y,x]
        if label:
            hole=labels==label
            # Guard against an altered future source frame selecting a costume panel.
            yy,xx=np.where(hole)
            if 30<hole.sum()<1800 and yy.min()>310 and xx.min()>230:
                alpha[hole]=0;removed+=int(hole.sum())
    if actor in ('Guardian','Sentry'):
        # Recover specular whites lost by the original broad white key. Only enclosed
        # tiny holes bordering bright cyan/ice qualify; spaces between arms stay clear.
        solid=alpha>32;holes=ndi.binary_fill_holes(solid)&~solid
        labels,n=ndi.label(holes)
        for label in range(1,n+1):
            hole=labels==label;area=int(hole.sum())
            energetic=source in ('BOSS攻击.zip','小怪攻击.zip')
            if area>(25000 if source=='BOSS攻击.zip' else 3000 if energetic else 200):continue
            ring=ndi.binary_dilation(hole,iterations=3)&~hole&(alpha>(60 if energetic else 180))
            if not ring.any():continue
            c=rgb[ring];blue=(c[:,1]>150)&(c[:,2]>185)&(c[:,1]-c[:,0]>20)&(c[:,2]-c[:,0]>25)
            mean=c.mean(0)
            pale_cyan=mean[1]>200 and mean[2]>215 and mean[1]-mean[0]>7
            if blue.mean()>.3 or pale_cyan:
                # The old white key also faded the antialiased highlight rim.
                # Restore that local pale rim so it cannot form a dark ring.
                rim=ndi.binary_dilation(hole,iterations=2)&~hole&(alpha<250)&(lo>200)
                weight=alpha[rim,None]/255.0
                a[rim,:3]=np.round(rgb[rim]*weight+255*(1-weight)).astype('uint8')
                a[hole,:3]=255;alpha[hole|rim]=255;restored+=area+int(rim.sum())
    if actor=='Rovi' and state=='Death' and index==17 and restoration_rgb is not None:
        # A white stocking has an open AI outline in this one source pose. Restore
        # its interior from the original RGB, using two separate leg regions.
        region=Image.new('L',image.size);draw=ImageDraw.Draw(region)
        draw.polygon([(295,402),(303,378),(310,363),(320,359),(326,362),(328,369),
                      (324,386),(315,412),(307,442),(301,471),(292,474),(293,447),(295,425)],fill=255)
        draw.polygon([(302,397),(315,410),(331,434),(347,451),(369,470),
                      (356,476),(337,462),(321,443),(309,422)],fill=255)
        mask=np.array(region)>0
        original=np.array(restoration_rgb)
        a[mask,:3]=original[mask,:3];restored+=int(np.count_nonzero(mask&(alpha<250)));alpha[mask]=255
    # Remove a single antialiased neutral-white rim, not the body of white clothing.
    distance=ndi.distance_transform_edt(alpha>8)
    edge=(distance<=1.01)&(alpha>0)&(lo>218)&(spread<12)
    old=alpha[edge].copy();alpha[edge]*=np.clip((248-lo[edge])/30,0,1)
    fringe=int(np.count_nonzero(old-alpha[edge]>1))
    a[:,:,3]=np.round(alpha).astype('uint8')
    a[a[:,:,3]==0,:3]=0
    return Image.fromarray(a),dict(gapPixels=removed,highlightPixels=restored,fringePixels=fringe)


def original_canvas(entry,frame):
    # Reproduce the previous import's exact scale/anchor, without changing the image.
    import import_holopix_delivery as delivery
    source=entry['source'][:-4];base=[0,1,2,3,4]
    boxes=[delivery.cutout(source,i)[1] for i in base]
    factor=432/float(np.median([b[3]-b[1] for b in boxes]))
    anchor_x=float(np.median([(b[0]+b[2])/2 for b in boxes]));anchor_y=float(np.median([b[3] for b in boxes]))
    _,bbox=delivery.cutout(source,entry['indices'][frame]);archive,files,_=delivery.source(source)
    original=Image.open(io.BytesIO(archive.read(files[entry['indices'][frame]]))).convert('RGB')
    original=original.resize((round(original.width*factor),round(original.height*factor)),Image.Resampling.LANCZOS)
    y=min(512-8-anchor_y*factor,512-8-bbox[3]*factor)
    canvas=Image.new('RGB',(512,512),'white');canvas.paste(original,(round(256-anchor_x*factor),round(y)))
    return canvas


def main():
    REVIEW.mkdir(exist_ok=True)
    manifest=json.loads((ROOT/'Assets/Art/Imported/HolopixDelivery/delivery-manifest.json').read_text(encoding='utf-8'))
    entries=manifest['animations']
    only_new='--new-animations-only' in sys.argv
    if only_new:entries=[e for e in entries if e['actor']=='Sentry' or e['actor']=='Guardian' and e['state']=='Cast']
    paths=[f for e in entries for f in e['frames']]
    if not BACKUP.exists():
        with ZipFile(BACKUP,'w',ZIP_DEFLATED) as z:
            for f in paths:z.write(ROOT/f,f)
    # New animation deliveries can be added without replacing the original backup.
    with ZipFile(BACKUP,'a',ZIP_DEFLATED) as z:
        existing=set(z.namelist())
        for f in paths:
            if f not in existing:z.write(ROOT/f,f)
    log=[]
    v2=REVIEW/'AnimationBaselinesV3.zip'
    with ZipFile(BACKUP) as backup, ZipFile(v2) if v2.exists() else ZipFile(BACKUP) as newer:
        for e in entries:
            for j,f in enumerate(e['frames']):
                source=e['indices'][j]
                key=e['actor']+'/'+e['state']+'/'+e['source']+'/'+str(source)+'/'+Path(f).name
                sized_key='canvas-'+str(e.get('canvasSize',512 if e['actor'] in ('Rovi','Sentry') else 1024))+'/'+key
                if sized_key in newer.namelist():key=sized_key
                before=Image.open(io.BytesIO(newer.read(key) if key in newer.namelist() else backup.read(f))).convert('RGBA')
                original=original_canvas(e,j) if e['actor']=='Rovi' and e['state']=='Death' and source==17 else None
                after,stats=refine_rendered(before,e['actor'],e['state'],e['source'],source,original)
                after.save(ROOT/f);log.append(dict(path=f,**stats))
                if stats['gapPixels'] or stats['highlightPixels']>30 or original:
                    sheet=Image.new('RGB',(before.width*2,before.height),'#263653')
                    sheet.paste(before,(0,0),before);sheet.paste(after,(before.width,0),after)
                    sheet.save(REVIEW/(e['actor']+'_'+e['state']+f'_{j:03d}_before-after.png'))
    report=dict(frames=len(log),gapPixels=sum(x['gapPixels'] for x in log),
                restoredHighlightPixels=sum(x['highlightPixels'] for x in log),
                fringePixels=sum(x['fringePixels'] for x in log),details=log)
    (REVIEW/('new-animation-mattes.json' if only_new else 'matte-refinement.json')).write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    if only_new:
        from import_holopix_delivery import make_review
        for e in entries:make_review(e['actor']+'_'+e['state'],e['frames'],len(e['frames'])/e['fps'],e['loop'])
    print(json.dumps({k:v for k,v in report.items() if k!='details'}))


if __name__=='__main__':main()
