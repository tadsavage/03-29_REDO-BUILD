"""labelled review pictures of the staff: python staff_final.py render_dir out_dir"""
import sys
from PIL import Image,ImageDraw,ImageFont
R,O=sys.argv[1:3]; f=lambda s:ImageFont.truetype('arialbd.ttf',s)
N=['Supervisor, cleaner,\nmechanic, tech','Exterminator\nmodel','Security guard','Admin, buyer','Boss, HR','Inventory clerk']
for g,t in(('F','WOMEN'),('M','MEN')):
    N[3:5]=['Admin','Boss, HR, buyer'] if g=='F' else ['Admin, buyer','Boss, HR']
    r=[[Image.open(f'{R}/s_{g}_{k}_{i}_A_q.png').convert('RGB') for i in range(6)] for k in('fz','co')]; w,h=r[0][0].size
    S=Image.new('RGB',(w*6,h*2+230),(205,212,219)); d=ImageDraw.Draw(S); c=(30,38,56)
    d.text((24,16),f'STAFF, {t}: FREEZER',font=f(38),fill=c); [S.paste(x,(i*w,70)) for i,x in enumerate(r[0])]
    d.text((24,h+76),'COOLER (36 to 55 F)',font=f(38),fill=c); [S.paste(x,(i*w,h+130)) for i,x in enumerate(r[1])]
    for i,n in enumerate(N): d.multiline_text((i*w+w//2,2*h+140),n,font=f(26),fill=c,anchor='ma',align='center')
    S.save(f'{O}/Staff_{t.title()}.png')
