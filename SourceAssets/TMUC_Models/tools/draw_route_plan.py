from PIL import Image, ImageDraw, ImageFont
from pathlib import Path
import math

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'output'/'route_plan';OUT.mkdir(parents=True,exist_ok=True)
im=Image.new('RGB',(2340,1570),'#f0f3f2');d=ImageDraw.Draw(im)
font='C:/Windows/Fonts/msyh.ttc';bold='C:/Windows/Fonts/msyhbd.ttc'
def text(x,y,s,size=24,fill='#263d45',heavy=False):
    d.text((x,y),s,font=ImageFont.truetype(bold if heavy else font,size),fill=fill)
def line(pts,color,width=5,dash=False):
    if not dash:d.line(pts,fill=color,width=width,joint='curve');return
    for a,b in zip(pts,pts[1:]):
        length=math.dist(a,b)
        for v in range(0,int(length),22):
            t=v/length;u=min(v+12,length)/length
            d.line([(a[0]+(b[0]-a[0])*t,a[1]+(b[1]-a[1])*t),(a[0]+(b[0]-a[0])*u,a[1]+(b[1]-a[1])*u)],fill=color,width=width)
def arrow(pts,color='#25867e',width=6,dash=False):
    line(pts,color,width,dash)
    a,b=pts[-2:];ang=math.atan2(b[1]-a[1],b[0]-a[0]);s=16
    d.polygon([b,(b[0]-s*math.cos(ang-.5),b[1]-s*math.sin(ang-.5)),(b[0]-s*math.cos(ang+.5),b[1]-s*math.sin(ang+.5))],fill=color)

text(60,32,'开馆之后 · 七房间回环路线',46,heavy=True)
text(60,100,'俯瞰布局示意｜同一套泳池建筑逐间异变｜每间仅一项任务｜未完成回本房，完成进下一房',25)
arrow([(1580,62),(1650,62)]);text(1670,44,'任务完成 → 前进',24)
arrow([(1930,62),(2000,62)],'#bb7447',dash=True);text(2020,44,'未完成 → 回环',24)

stages=[
 ('01','开馆庆典','收起 3 张散落传单','带到入口旁的收纳盒','清洁正常 · 红色横幅',60,180,False),
 ('02','空池','捡起池底的一只拖鞋','放到岸边失物托盘','水声仍在 · 砖缝初见霉点',620,180,False),
 ('03','等候','把偏离位置的湿椅子','推回地面轮廓标记内','椅子转向 · 墙根出现薄苔',1180,180,False),
 ('04','上方泳池','将胸前悬浮的泳圈','推入悬空圆形标记','泳池倒悬 · 池沿垂下菌丝',1740,180,False),
 ('05','重力偏移','把沿墙移动的金属球','送入墙上的圆形凹槽','侧向重力 · 苔藓向墙上生长',1740,860,True),
 ('06','留一个位置','将最后一个泳圈','放到池边空白位置','无人涟漪 · 菌落局部扩散',1180,860,True),
 ('07','出口','按下出口旁的','「巡查完成」按钮','成对拖鞋 · 横幅被菌丝覆盖',620,860,True),
]
for num,title,t1,t2,note,x,y,rev in stages:
    d.rounded_rectangle((x,y,x+500,y+570),radius=16,fill='white',outline='#d6dfe0',width=2)
    text(x+24,y+18,num,30,'#25867e',True);text(x+87,y+18,title,29,heavy=True)
    text(x+24,y+63,note,19,'#6a7b7c')
    # Room shell. Door cuts in the two side walls, with pool occupying center/right.
    L,R,T,B=x+55,x+445,y+115,y+340
    d.rectangle((L,T,R,B),fill='#edf0ed',outline='#63767c',width=6)
    doorY=y+285
    d.line([(L,doorY-19),(L,doorY+19)],fill='white',width=9)
    d.line([(R,doorY-19),(R,doorY+19)],fill='white',width=9)
    # Pool body and actual top-view entry ramp.
    pc='#d2dbd7' if num=='02' else '#b6dce0'
    d.rectangle((x+177,y+153,x+410,y+315),fill=pc,outline='#79a7b0',width=3)
    if num=='04':
        d.rectangle((x+177,y+153,x+410,y+315),fill='#eaf2f1')
        line([(x+177,y+153),(x+410,y+153),(x+410,y+315),(x+177,y+315),(x+177,y+153)],'#79a7b0',3,True)
        text(x+225,y+205,'头顶泳池',22,'#628c96')
        text(x+232,y+238,'地面可行走',17,'#628c96')
    else:
        text(x+250,y+206,'干涸池底' if num=='02' else '泳池',22,'#527e88')
        d.rectangle((x+179,y+240,x+220,y+313),fill='#d9e6e3',outline='#a1b8b9',width=2)
        arrow([(x+199,y+300),(x+199,y+255)],'#879c9f',3)
        text(x+174,y+320,'斜坡',15,'#627c80')
    # High window strip, chairs and cabinet on west deck.
    d.line([(x+215,T),(x+420,T)],fill='#a5d9e4',width=7)
    for cy in [y+160,y+205,y+250]:
        d.rounded_rectangle((x+80,cy,x+105,cy+24),radius=5,fill='#c2d4dc',outline='#8faab4',width=2)
    d.rectangle((x+123,y+151,x+151,y+196),fill='#c6cecd',outline='#929f9c',width=2)
    if num=='01':
        d.rectangle((x+187,T+12,x+328,T+28),fill='#b74d48')
        text(x+337,y+263,'鸭',17,'#bf9f32')
    # Task marker and route towards it from entrance.
    marker=(x+270,y+280) if num=='02' else ((x+130,y+235) if num=='03' else (x+287,y+180))
    if num=='07':marker=(x+83,y+309)
    if num=='05':marker=(x+145,y+140)
    if num=='06':marker=(x+160,y+307)
    d.ellipse((marker[0]-13,marker[1]-13,marker[0]+13,marker[1]+13),fill='#d9a448',outline='white',width=3)
    text(marker[0]-5,marker[1]-11,'!',17,'white',True)
    # Light organic patches represent progressive local decay, leave majority empty.
    if int(num)>1:
        for k in range((int(num)-1)*2):
            px=L+8+(k*39)%340;py=T+8 if k%2==0 else B-14
            d.ellipse((px,py,px+10+int(num),py+7),fill=('#9ea98b' if int(num)<5 else '#899d82'))
    entry=R if rev else L;out=L if rev else R
    text(x+(380 if rev else 55),y+353,'入口',17,'#25867e')
    text(x+(55 if rev else 380),y+353,'出口',17,'#25867e')
    # Orange U-loop represents route after the occluded connector, not extra gameplay door.
    outerOut=x+25 if rev else x+475;outerIn=x+475 if rev else x+25
    arrow([(out,doorY),(outerOut,doorY),(outerOut,y+410),(outerIn,y+410),(outerIn,doorY),(entry,doorY)],'#bb7447',4,True)
    text(x+110,y+378,'未完成：转角后回本房',18,'#a46c49')
    # Actual progress route through same output, conditional on task completion.
    arrow([(x+500 if rev else x,doorY),(entry,doorY)],'#25867e',5)
    arrow([(out,doorY),(x if rev else x+500,doorY)],'#25867e',5)
    d.line([(x+24,y+443),(x+476,y+443)],fill='#e5e9e8',width=2)
    text(x+24,y+459,'任务',19,'#ac8239',True)
    text(x+83,y+455,t1,24,heavy=True);text(x+83,y+491,t2,23)
    text(x+24,y+541,'通过条件：任务完成状态已记录',16,'#7a8c8d')

# Forward route: row 1 left→right, row 2 right→left.
for a,b in [(560,620),(1120,1180),(1680,1740)]:arrow([(a,465),(b,465)])
arrow([(2240,465),(2290,465),(2290,1145),(2240,1145)])
text(1920,785,'转角连接段 → 第 5 房',23,'#25867e',True)
for a,b in [(1740,1680),(1180,1120)]:arrow([(a,1145),(b,1145)])
arrow([(620,1145),(560,1145)])

# Final landing and implementation legend.
d.rounded_rectangle((60,860,560,1430),radius=16,fill='#e0ece7',outline='#c2d7ce',width=2)
text(90,889,'结束 · 离开泳池',30,'#2a6962',True)
text(90,947,'第 7 房完成任务后',23)
text(90,983,'同一扇出口通向真正的离开。',23)
d.rounded_rectangle((105,1050,515,1230),radius=10,fill='#f7faf8',outline='#b7d3ca',width=2)
text(130,1075,'出口连接规则',23,'#2a6962',True)
text(130,1120,'未完成  →  当前房间入口',23,'#a46c49')
text(130,1162,'已完成  →  下一个房间入口',23,'#25867e')
text(90,1265,'返回时保留已收集／已摆放进度。',21)
text(90,1304,'任务完成后，后续每次出口都前进。',21)
text(90,1350,'金色 ! = 任务关键物件示意位置',19,'#8a743e')
text(60,1465,'空间实现：用 L 形或双转角走廊遮住视线，在转角后按任务状态连接房间。橙色虚线表示逻辑回环，不是必须照建的实体长廊。',24)
text(60,1510,'本图为关卡流程俯瞰示意，非按比例施工图。第 4 房池体位于头顶；第五至第七房保留逐渐加深的破败与生长痕迹。',21,'#728287')
im.save(OUT/'七房间_俯瞰路线图.png')
print(OUT/'七房间_俯瞰路线图.png')
