from pathlib import Path
import json, shutil, tarfile, math, random, wave, struct
from PIL import Image, ImageDraw, ImageFilter

ROOT=Path(__file__).resolve().parents[1]
OLD=Path('D:/Unity/project/LuoWei')
for d in ['Assets/Art/Rovi','Assets/Art/Guardian','Assets/Art/Environment','Assets/Art/Effects','Assets/Art/UI','Assets/Audio','Assets/Scripts','Assets/Editor','Assets/Scenes','Assets/Prefabs','Assets/Animation','Assets/Data','Packages','ProjectSettings','Logs','Captures']:
 (ROOT/d).mkdir(parents=True,exist_ok=True)
template='D:/Unity/Editors/6000.3.15f1/Editor/Data/Resources/PackageManager/ProjectTemplates/com.unity.template.2d-cross-platform-2d-6.1.2.tgz'
with tarfile.open(template) as t:
 for m in t.getmembers():
  prefix='package/ProjectData~/ProjectSettings/'
  if m.isfile() and m.name.startswith(prefix) and Path(m.name).name not in ['GraphicsSettings.asset','QualitySettings.asset','EditorBuildSettings.asset']:
   (ROOT/'ProjectSettings'/Path(m.name).name).write_bytes(t.extractfile(m).read())
(ROOT/'ProjectSettings/ProjectVersion.txt').write_text('m_EditorVersion: 6000.3.15f1\nm_EditorVersionWithRevision: 6000.3.15f1 (c1aa84e375f6)\n')
deps={'com.unity.2d.sprite':'1.0.0','com.unity.2d.tilemap':'1.0.0','com.unity.inputsystem':'1.16.0','com.unity.ugui':'2.0.0'}
for m in ['animation','audio','imgui','jsonserialize','particlesystem','physics2d','screencapture','tilemap','ui','uielements','imageconversion']:
 deps['com.unity.modules.'+m]='1.0.0'
(ROOT/'Packages/manifest.json').write_text(json.dumps({'dependencies':deps},indent=2))
for src,dst in [('Assets/Art/萝薇动画.png','Assets/Art/Rovi/Rovi.png')]:
 shutil.copy2(OLD/src,ROOT/dst);shutil.copy2(str(OLD/src)+'.meta',str(ROOT/dst)+'.meta')
for name in ['idle','run','jump','fall','dash','hit','die','win','attack1','attack2']:
 p=OLD/f'Assets/Animator/Player/萝薇/Rovi_{name}.anim'
 shutil.copy2(p,ROOT/'Assets/Animation'/p.name)
 shutil.copy2(str(p)+'.meta',str(ROOT/'Assets/Animation'/p.name)+'.meta')
font=next((OLD/'Assets/Art/UI/精品点阵体9×9').glob('*常规体）.ttf'))
shutil.copy2(font,ROOT/'Assets/Art/UI/Dialogue.ttf')
license=OLD/'Assets/Art/UI/精品点阵体9×9/License.txt'
if license.exists():shutil.copy2(license,ROOT/'Assets/Art/UI/FontLicense.txt')

random.seed(27)
def save(im,path): im.save(ROOT/'Assets/Art'/path)
def glow(im,r=5):
 a=im.filter(ImageFilter.GaussianBlur(r));return Image.alpha_composite(a,im)
def poly(d,c,r,n,fill,outline=None,rot=0,width=1):
 pts=[(c[0]+math.cos(rot+i*math.tau/n)*r,c[1]+math.sin(rot+i*math.tau/n)*r) for i in range(n)]
 d.polygon(pts,fill,outline);return pts

# Original, replaceable frost-workshop background, composed as separate parallax layers.
w,h=1920,1080
im=Image.new('RGBA',(w,h));d=ImageDraw.Draw(im)
for y in range(h):
 t=y/h;d.line((0,y,w,y),fill=(int(8+9*t),int(19+20*t),int(35+24*t),255))
for i in range(300):
 x=random.randrange(w);y=random.randrange(600);r=random.choice([1,1,2]);d.ellipse((x-r,y-r,x+r,y+r),fill=(103,179,200,random.randint(35,110)))
d.ellipse((1440,95,1620,275),fill=(49,91,120),outline=(82,142,161),width=2)
for off,col in [(490,(19,45,66)),(640,(24,58,77)),(810,(26,65,81))]:
 pts=[(0,h),(0,off)]+[(x,off+random.randint(-160,80)) for x in range(0,w+100,90)]+[(w,h)]
 d.polygon(pts,fill=col)
save(im,'Environment/Sky.png')
im=Image.new('RGBA',(w,h));d=ImageDraw.Draw(im)
for x in range(-100,w+200,400):
 d.rectangle((x,130,x+38,h),fill=(15,31,43,255),outline=(49,69,76,255),width=3)
 d.arc((x+25,80,x+390,550),180,360,fill=(54,77,86,255),width=20)
 d.arc((x+45,100,x+370,530),180,360,fill=(99,112,105,200),width=3)
 d.line((x+170,130,x+170,650),fill=(39,78,96,180),width=2)
 for yy in [280,500,720]:
  d.line((x+39,yy,x+390,yy),fill=(46,74,86,150),width=5)
  d.line((x+40,yy+5,x+388,yy+5),fill=(14,28,41,255),width=4)
for x in range(40,w,165):
 d.rectangle((x,820,x+115,1030),fill=(18,36,46),outline=(62,89,99),width=3)
 d.rectangle((x+12,835,x+102,930),fill=(12,24,34),outline=(102,123,115),width=2)
 for j in range(5):d.rectangle((x+22+j*14,860,x+27+j*14,900),fill=(50,112+j*9,126+j*7))
 for j in range(4):d.line((x+15,950+j*12,x+100,950+j*12),fill=(50,70,78),width=2)
save(im,'Environment/Workshop.png')
im=Image.new('RGBA',(w,h));d=ImageDraw.Draw(im)
for y in [70,755]:
 d.line((0,y,w,y),fill=(17,29,36),width=36);d.line((0,y-14,w,y-14),fill=(126,99,65),width=3)
 d.line((0,y+13,w,y+13),fill=(50,84,96),width=3)
 for x in range(0,w,95):d.rectangle((x,y-20,x+13,y+20),fill=(38,54,62),outline=(128,109,78),width=2)
save(im,'Environment/Pipes.png')

for typ in ['FloorTop','FloorFill','Platform']:
 im=Image.new('RGBA',(64,64));d=ImageDraw.Draw(im)
 d.rectangle((0,0,63,63),fill=(28,46,61),outline=(11,26,39),width=2)
 d.rectangle((3,5,60,59),outline=(53,75,88),width=1)
 d.line((5,7,59,7),fill=(86,100,105),width=1)
 for x,y in [(7,12),(56,12),(7,54),(56,54)]:d.ellipse((x-1,y-1,x+1,y+1),fill=(160,136,92))
 if typ!='FloorFill':
  d.rectangle((0,0,63,5),fill=(114,209,225));d.line((0,0,63,0),fill=(220,250,247),width=2)
  for j in range(12):
   x=random.randrange(64);d.polygon([(x,5),(x+random.randrange(2,7),5),(x+2,random.randrange(8,17))],fill=(71,143,173,220))
 if typ=='Platform':im=im.crop((0,0,64,22));im=im.resize((64,32),Image.Resampling.NEAREST)
 save(im,'Environment/'+typ+'.png')

# Multi-frame guardian and sentry art, with readable core/arm poses per state.
states=['Idle','Move','Cast','Rush','Stagger','Phase','Hurt','Death']
for state in states:
 sheet=Image.new('RGBA',(192*8,192))
 for frame in range(8):
  im=Image.new('RGBA',(192,192));d=ImageDraw.Draw(im);t=frame/8;cy=96+math.sin(t*math.tau)*3
  if state=='Death':alpha=max(0,int(255*(1-t)));cy+=t*24
  else:alpha=255
  tint=(115,225,245,alpha) if state!='Phase' else (255,157,82,alpha)
  for rr in [66,71]:d.ellipse((96-rr,cy-rr,96+rr,cy+rr),outline=(65,130,153,alpha//2),width=1)
  for i in range(12):
   a=i*math.tau/12+t*.5;rr=70
   x,y=96+math.cos(a)*rr,cy+math.sin(a)*rr
   d.line((x,y,x+math.cos(a)*5,y+math.sin(a)*5),fill=tint,width=2)
  poly(d,(96,cy),51,6,(21,40,54,alpha),(182,153,96,alpha),math.pi/6)
  poly(d,(96,cy),42,6,(33,67,83,alpha),(77,136,151,alpha),math.pi/6)
  for sign in [-1,1]:
   ax=96+sign*(56+(8 if state=='Cast' else 0));ay=cy+(12 if state=='Stagger' else -3)
   d.polygon([(ax,ay-33),(ax+sign*20,ay-20),(ax+sign*17,ay+28),(ax,ay+37),(ax-sign*12,ay+12)],fill=(45,65,74,alpha),outline=(184,151,93,alpha),width=2)
   d.line((ax,ay-18,ax,ay+21),fill=tint,width=4)
  for yoff in [-34,34]:d.polygon([(78,cy+yoff),(96,cy+yoff*1.55),(114,cy+yoff),(96,cy+yoff*.8)],fill=(89,128,144,alpha),outline=(172,205,204,alpha))
  r=19+(math.sin(t*math.tau)*2 if state in ['Idle','Phase'] else frame*.6)
  d.ellipse((96-r-7,cy-r-7,96+r+7,cy+r+7),fill=(6,18,30,alpha),outline=(196,159,85,alpha),width=4)
  poly(d,(96,cy),r,6,(45,170,215,alpha),tint,math.pi/6)
  poly(d,(96,cy),r*.58,4,(205,255,251,alpha),None,math.pi/4+t)
  if state=='Rush':
   for j in range(3):d.line((5+j*8,70+j*20,40+j*3,70+j*20),fill=(*tint[:3],alpha//2),width=3)
  if state=='Hurt':d.ellipse((75,cy-20,117,cy+20),fill=(255,250,233,alpha))
  if state=='Death':
   for j in range(8):
    a=j*math.tau/8;x=96+math.cos(a)*t*100;y=cy+math.sin(a)*t*100;d.rectangle((x,y,x+4,y+4),fill=tint)
  sheet.alpha_composite(im,(frame*192,0))
 save(sheet,'Guardian/'+state+'.png')
sheet=Image.new('RGBA',(96*6,96))
for f in range(6):
 im=Image.new('RGBA',(96,96));d=ImageDraw.Draw(im);yy=45+math.sin(f/6*math.tau)*3
 poly(d,(48,yy),24,6,(36,65,78),(156,144,102),math.pi/6)
 for sign in [-1,1]:d.polygon([(48+sign*23,yy-10),(48+sign*40,yy-16),(48+sign*35,yy+15),(48+sign*23,yy+8)],fill=(60,97,111),outline=(132,183,191))
 d.ellipse((38,yy-10,58,yy+10),fill=(53,184,218),outline=(198,255,246),width=3)
 sheet.alpha_composite(im,(96*f,0))
save(sheet,'Guardian/Sentry.png')

for typ in ['Glow','Ring','Shard','Spark','Slash','Muzzle','Smoke']:
 size=256;im=Image.new('RGBA',(size,size));d=ImageDraw.Draw(im)
 if typ=='Glow':
  for r in range(127,0,-1):d.ellipse((128-r,128-r,128+r,128+r),fill=(255,255,255,int(110*(1-r/128)**2)))
 elif typ=='Ring':
  for r in [83,92,104]:d.ellipse((128-r,128-r,128+r,128+r),outline=(255,255,255,190 if r==92 else 70),width=3 if r==92 else 1)
  for j in range(16):
   a=j*math.tau/16;x=128+math.cos(a)*112;y=128+math.sin(a)*112;d.line((x,y,128+math.cos(a)*120,128+math.sin(a)*120),fill=(255,255,255,220),width=2)
 elif typ=='Shard':d.polygon([(128,5),(164,150),(128,249),(92,150)],fill=(125,220,255,255),outline=(237,255,255),width=4);d.line((128,12,128,236),fill=(248,255,255),width=3)
 elif typ=='Spark':d.polygon([(128,10),(140,110),(246,128),(140,140),(128,246),(114,142),(10,128),(114,114)],fill=(255,255,255))
 elif typ=='Slash':
  d.arc((5,5,250,250),210,335,fill=(255,255,255),width=20);d.arc((29,29,226,226),210,330,fill=(255,255,255,130),width=7)
 elif typ=='Muzzle':
  poly(d,(128,128),115,4,(255,255,255,200));poly(d,(128,128),65,4,(255,255,255),None,math.pi/4)
 else:
  for j in range(14):
   x=random.randint(35,190);y=random.randint(35,190);r=random.randint(15,45);d.ellipse((x-r,y-r,x+r,y+r),fill=(214,235,247,45))
  im=im.filter(ImageFilter.GaussianBlur(9))
 save(im,'Effects/'+typ+'.png')

# Generated original sound placeholders, all referenced centrally for replacement.
random.seed(12)
for typ,dur in [('Swing',.18),('Impact',.23),('Shoot',.20),('Dash',.28),('Jump',.17),('Hurt',.34),('Telegraph',.48),('Frost',.65),('Explosion',.8),('Phase',1.5),('Victory',1.5)]:
 rate=44100; samples=[]
 for i in range(int(rate*dur)):
  t=i/rate;u=t/dur;env=(1-u)**2;noise=random.uniform(-1,1)
  if typ in ['Swing','Dash']:v=noise*.55+math.sin(t*math.tau*(1100-900*u))*.15
  elif typ in ['Impact','Explosion','Hurt']:v=noise*.45+math.sin(math.tau*(85*t-35*t*t/dur))*.5
  elif typ in ['Telegraph','Phase']:v=math.sin(math.tau*(280*t+350*t*t/dur))*.4+noise*.08;env=math.sin(math.pi*u)**.6
  elif typ=='Victory':v=sum(math.sin(math.tau*f*t) for f in [330,415,495,660])/5;env=min(1,t*12)*(1-u)
  else:v=math.sin(math.tau*(800*t-300*t*t/dur))*.4+noise*.16
  samples.append(struct.pack('<h',int(max(-1,min(1,v*env*.7))*32767)))
 with wave.open(str(ROOT/'Assets/Audio'/f'{typ}.wav'),'wb') as f:f.setnchannels(1);f.setsampwidth(2);f.setframerate(rate);f.writeframes(b''.join(samples))
(ROOT/'.gitignore').write_text('[Ll]ibrary/\n[Tt]emp/\n[Oo]bj/\n[Bb]uilds/\n[Ll]ogs/\nUserSettings/\n*.csproj\n*.sln\n')
print('Created project scaffold and original prototype artwork:',ROOT)
