import sys,glob
from PIL import Image
out=sys.argv[1]; rows=[r.split(',') for r in sys.argv[2:]]
im=[[Image.open(p+'.png').convert('RGB') for p in r] for r in rows]; w,h=im[0][0].size
S=Image.new('RGB',(w*max(map(len,im)),h*len(im)),(190,196,200))
for j,r in enumerate(im):
    for i,x in enumerate(r): S.paste(x,(i*w,j*h))
S.save(out)
