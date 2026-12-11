from PIL import Image, ImageDraw, ImageFont
from pathlib import Path
p=Path(__file__).resolve().parents[1]/'output/pool_room_recording/textures';p.mkdir(exist_ok=True)
font='C:/Windows/Fonts/msyhbd.ttc'
im=Image.new('RGB',(1536,256),'#ad292c');d=ImageDraw.Draw(im)
f=ImageFont.truetype(font,160);s='开馆庆典';b=d.textbbox((0,0),s,font=f)
d.text(((1536-(b[2]-b[0]))/2,(256-(b[3]-b[1]))/2-b[1]),s,font=f,fill='#ead69b')
im.save(p/'opening_banner.png')
im=Image.new('RGB',(512,724),'#f8f8f0');d=ImageDraw.Draw(im)
d.text((48,42),'开馆庆典',font=ImageFont.truetype(font,72),fill='#b33135')
d.text((65,137),'欢迎来到游泳馆',font=ImageFont.truetype(font,35),fill='#4a6978')
d.rectangle((42,218,470,440),fill='#bddde5')
for y in range(245,440,36):d.arc((45,y-25,190,y+25),0,180,fill='#77b4c5',width=3);d.arc((190,y-25,335,y+25),0,180,fill='#77b4c5',width=3)
d.ellipse((195,275,325,359),fill='#eff4ed',outline='#84b8c7',width=5)
d.ellipse((223,290,297,334),fill='#bddde5')
for i,s in enumerate(['请保持环境整洁','使用后的物品请归位','感谢您的到来']):d.text((64,493+i*55),s,font=ImageFont.truetype(font,27),fill='#58747b')
im.save(p/'opening_flyer.png')
