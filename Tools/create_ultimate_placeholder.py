"""Original four-second cut-in placeholder. Not a Holopix-generated final asset."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter
from collections import deque
import math, random, subprocess, wave, struct
import imageio_ffmpeg

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'Assets/Video'
OUT.mkdir(parents=True,exist_ok=True)
hero=Image.open('D:/Unity/project/LuoWei/Assets/Art/立绘/萝薇日常.png').convert('RGBA')
# Remove only white background connected to the outside; preserve white costume details.
pixels=hero.load();w,h=hero.size;seen=set();queue=deque()
for x in range(w):queue.extend([(x,0),(x,h-1)])
for y in range(h):queue.extend([(0,y),(w-1,y)])
while queue:
 x,y=queue.popleft()
 if x<0 or y<0 or x>=w or y>=h or (x,y) in seen:continue
 seen.add((x,y));r,g,b,a=pixels[x,y]
 if a==0 or min(r,g,b)>247:
  pixels[x,y]=(r,g,b,0);queue.extend([(x-1,y),(x+1,y),(x,y-1),(x,y+1)])
hero=hero.crop(hero.getbbox())
font=ImageFont.truetype(str(ROOT/'Assets/Art/UI/Dialogue.ttf'),60)
small=ImageFont.truetype(str(ROOT/'Assets/Art/UI/Dialogue.ttf'),19)
W,H,FPS,SECONDS=1280,720,30,4
random.seed(25)
stars=[(random.randrange(W),random.randrange(H),random.uniform(.5,1.7)) for _ in range(90)]
sound=ROOT/'Tools/ultimate_placeholder_audio.wav';rate=44100
with wave.open(str(sound),'wb') as f:
 f.setnchannels(1);f.setsampwidth(2);f.setframerate(rate)
 samples=[]
 for i in range(rate*SECONDS):
  t=i/rate;value=0
  for onset,frequency in [(0,220),(.55,440),(.9,554.365),(1.25,659.255),(2.2,880)]:
   dt=t-onset
   if dt>=0:value+=math.sin(math.tau*frequency*dt)*math.exp(-dt*2)*.12
  value+=math.sin(math.tau*110*t)*.035*math.sin(math.pi*t/SECONDS)**2
  samples.append(struct.pack('<h',int(max(-1,min(1,value))*30000)))
 f.writeframes(b''.join(samples))
cmd=[imageio_ffmpeg.get_ffmpeg_exe(),'-hide_banner','-loglevel','error','-y','-f','rawvideo','-vcodec','rawvideo','-s',f'{W}x{H}','-pix_fmt','rgb24','-r',str(FPS),'-i','pipe:0','-i',str(sound),'-c:v','libx264','-preset','fast','-crf','20','-profile:v','baseline','-level:v','3.1','-bf','0','-pix_fmt','yuv420p','-color_primaries','bt709','-color_trc','bt709','-colorspace','bt709','-c:a','aac','-b:a','128k','-shortest','-movflags','+faststart',str(OUT/'RoviUltimatePlaceholder.mp4')]
process=subprocess.Popen(cmd,stdin=subprocess.PIPE)
for frame in range(FPS*SECONDS):
 t=frame/FPS;progress=t/SECONDS
 im=Image.new('RGBA',(W,H),(9,14,34,255));d=ImageDraw.Draw(im)
 for y in range(H):
  q=y/H;d.line((0,y,W,y),fill=(int(12+20*q),int(17+5*q),int(39+22*q),255))
 lights=Image.new('RGBA',im.size);ld=ImageDraw.Draw(lights)
 for k in range(8):
  x=((k*210+t*380)%(W+650))-400
  ld.polygon([(x,-20),(x+130,-20),(x+550,H+20),(x+410,H+20)],fill=(209,94,181,13))
 for rr in [190,214,227]:ld.ellipse((760-rr,345-rr,760+rr,345+rr),outline=(239,184,137,100),width=2)
 for k in range(20):
  a=k*math.tau/20+t*.45;r=240;x=760+math.cos(a)*r;y=345+math.sin(a)*r
  ld.line((x,y,x+math.cos(a)*10,y+math.sin(a)*10),fill=(255,218,172,190),width=2)
 for x,y,speed in stars:
  xx=(x+t*85*speed)%W;yy=(y-t*24*speed)%H
  ld.line((xx-6,yy,xx+6,yy),fill=(220,235,255,140),width=1);ld.line((xx,yy-6,xx,yy+6),fill=(220,235,255,140),width=1)
 im=Image.alpha_composite(im,lights.filter(ImageFilter.GaussianBlur(8)));im=Image.alpha_composite(im,lights)
 scale=(590/hero.height)*(.94+.06*min(1,t/.7)+progress*.025);portrait=hero.resize((int(hero.width*scale),int(hero.height*scale)),Image.Resampling.LANCZOS)
 x=int(902-portrait.width/2+90*math.exp(-t*7));y=int(65-progress*8)
 im.alpha_composite(portrait,(x,y))
 d=ImageDraw.Draw(im);d.rectangle((0,0,W,44),fill=(4,7,16,255));d.rectangle((0,H-52,W,H),fill=(4,7,16,255))
 if t>.35:
  d.text((84,258),'星辉断章',font=font,fill=(255,225,173));d.line((88,343,470,343),fill=(237,167,193),width=3)
  d.text((88,372),'ROVI  /  STARLIGHT BURST',font=small,fill=(225,196,211))
 d.text((65,H-39),'演出占位 · 待替换为站内生成视频',font=small,fill=(174,179,198))
 fade=min(1,t/.16,(SECONDS-t)/.22)
 if fade<1:im=Image.blend(Image.new('RGBA',im.size,(2,4,12,255)),im,max(0,fade))
 process.stdin.write(im.convert('RGB').tobytes())
 if frame==60:im.convert('RGB').save(ROOT/'Captures/UltimatePlaceholder.png')
process.stdin.close()
if process.wait()!=0:raise RuntimeError('Video encoding failed')
print(OUT/'RoviUltimatePlaceholder.mp4')
