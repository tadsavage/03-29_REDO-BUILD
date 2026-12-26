"""labelled review pictures: python final.py render_dir out_dir"""
import sys
from PIL import Image,ImageDraw,ImageFont
R,O=sys.argv[1:3]; f=lambda s:ImageFont.truetype('arialbd.ttf',s)
CAP={'F_freezer':['Open parka, navy\nbib, scarf, mittens','Closed parka, orange\nbib, brown mittens','Bib over hooded jacket\n3-hole ski mask','Two-tone parka, X back\nheavy black gloves'],
'M_freezer':['Open parka, orange\nnavy bib, orange gloves','Closed parka, navy\nstriped bib, scarf','Bomber jacket, yellow\nbib, ski mask','Bib over hooded jacket\n3-hole mask, mittens'],
'F_cooler':['Hoodie, navy\njeans, fingerless gloves','Zip hoodie, hi-vis yellow\ncharcoal jeans','Hi-vis jacket, orange\ndark jeans, gloves','Light jacket, navy\ncargo pants, no gloves'],
'M_cooler':['Hoodie, orange\nnavy cargo pants','Light jacket, orange\ncharcoal cargo pants','Hoodie with hi-vis vest\njeans, tan gloves','Quarter-zip, navy\nkhaki cargo, stocking cap']}
T={'freezer':'FREEZER GEAR','cooler':'COOLER GEAR (36 to 55 F)'}
for k,c in CAP.items():
    ims=[[Image.open(f'{R}/{k}_{i}_A_{v}.png').convert('RGB') for i in range(4)] for v in 'qb']; w,h=ims[0][0].size
    S=Image.new('RGB',(w*4,h*2+190),(205,212,219)); d=ImageDraw.Draw(S)
    d.text((30,22),T[k[2:]]+(' - WOMEN' if k[0]=='F' else ' - MEN'),font=f(44),fill=(30,38,56))
    for j,r in enumerate(ims):
        for i,x in enumerate(r): S.paste(x,(i*w,90+j*(h+0)))
    for i,t in enumerate(c): d.multiline_text((i*w+w//2,h*2+98),t,font=f(29),fill=(30,38,56),anchor='ma',align='center',spacing=8)
    S.save(f'{O}/{k[2:].title()}_{"Women" if k[0]=="F" else "Men"}.png')
hs=[[Image.open(f'{R}/{g}_{k}_{i}_A_h.png').convert('RGB') for k,i in(('freezer',0),('freezer',1),('freezer',2),('freezer',3),('cooler',0),('cooler',3))] for g in 'FM']; w,h=hs[0][0].size
S=Image.new('RGB',(w*6,h*2))
for j,r in enumerate(hs):
    for i,x in enumerate(r): S.paste(x,(i*w,j*h))
S.resize((w*3,h)).save(f'{O}/Closeups.png')
rows=[]
for p in('walk','sit','reach'):
    rows.append([Image.open(f'{R}/{g}_{k}_{i}_{p}_q.png').convert('RGB') for g,k,i in(('F','freezer',1),('M','freezer',0),('M','freezer',1),('F','freezer',2),('F','cooler',0),('M','cooler',1),('M','cooler',2),('F','cooler',3))])
w,h=rows[0][0].size; S=Image.new('RGB',(w*8,h*3))
for j,r in enumerate(rows):
    for i,x in enumerate(r): S.paste(x,(i*w,j*h))
S.save(f'{O}/Moving_test.png')
