"""Sounds and the dock icon of the vending machines (2026-12-24): python Art/Tools/vending_fx.py [project root]"""
import numpy as np,wave,sys,os
from PIL import Image,ImageDraw
root=sys.argv[1] if len(sys.argv)>1 else '.';D=root+'/Assets/_Project/Resources/Vending/';os.makedirs(D,exist_ok=True)
R=44100;rng=np.random.default_rng(4)
T=lambda s:np.arange(int(s*R))/R
def low(x,f):
    k=1-np.exp(-2*np.pi*f/R);y=np.empty_like(x);v=0.
    for i,c in enumerate(x):v+=k*(c-v);y[i]=v
    return y
def save(n,x,peak=.8,fade=True):
    x=x/np.abs(x).max()*peak
    if fade:k=int(.006*R);x[-k:]*=np.linspace(1,0,k)
    w=wave.open(D+n+'.wav','wb');w.setparams((1,2,R,0,'NONE',''));w.writeframes((x*32767).astype('<i2').tobytes());w.close()
def ring(s,fs,d):t=T(s);return sum(a*np.sin(2*np.pi*f*t)*np.exp(-t*q) for f,a,q in fs)*d
def at(total,*parts):
    x=np.zeros(int(total*R))
    for s,p in parts:i=int(s*R);n=min(len(p),len(x)-i);x[i:i+n]+=p[:n]
    return x
noise=lambda s,f:low(rng.standard_normal(int(s*R)),f)
click=noise(.03,5000)*np.exp(-T(.03)*180)*3
beep=lambda f,s:np.sign(np.sin(2*np.pi*f*T(s)))*.25*np.exp(-T(s)*6)+np.sin(2*np.pi*f*T(s))*.5*np.exp(-T(s)*6)
save('VendButton',at(.42,(0,click),(.03,beep(988,.09)),(.13,beep(1319,.25))),.6)
save('VendNo',at(.45,(0,click),(.03,beep(220,.15)),(.21,beep(185,.22))),.6)
t=T(.75);save('VendWhirr',(np.sin(2*np.pi*(95+30*t)*t)*.6+np.sign(np.sin(2*np.pi*31*t))*.12+noise(.75,1800)*.9)*np.minimum(1,t*18)*np.minimum(1,(.75-t)*9),.5)
clunk=lambda d:ring(.4,((92,1,16),(173,.6,20),(410,.35,30),(1180,.15,45)),d)
save('VendClunk',at(.6,(0,clunk(1)),(0,noise(.08,2500)*np.exp(-T(.08)*50)*2),(.13,clunk(.35)),(.22,clunk(.15))),.85)
save('VendKick',at(.9,(0,ring(.8,((58,1.2,9),(121,.8,11),(287,.4,14),(733,.25,17),(1490,.12,22)),1)),(0,noise(.1,3000)*np.exp(-T(.1)*40)*3),(.09,noise(.5,4000)*np.exp(-T(.5)*9)*np.abs(np.sin(2*np.pi*17*T(.5)))*.8)),.95)
save('VendDoor',at(.6,(0,click),(.02,np.sin(2*np.pi*(320+260*T(.4))*T(.4))*.10*np.sin(np.pi*T(.4)/.4)),(.42,clunk(.8)[:int(.17*R)])),.6)
save('VendFill',at(.25,(0,noise(.05,1500)*np.exp(-T(.05)*60)*3),(.01,ring(.2,((310,.6,28),(620,.3,35)),1))),.6)
t=T(2.0);save('VendHum',np.sin(2*np.pi*60*t)+.5*np.sin(2*np.pi*120*t)+.25*np.sin(2*np.pi*180*t)*(1+.4*np.sin(2*np.pi*4*t))+.1*np.sin(2*np.pi*900*t),.35,False)   # whole cycles: loops
s=4;im=Image.new('RGBA',(256*s,256*s));d=ImageDraw.Draw(im)
def r(x0,y0,x1,y1,c,q=0):d.rounded_rectangle([v*s for v in(x0,y0,x1,y1)],q*s,fill=c)
r(48,14,208,242,'#17324d',16);r(56,22,200,234,'#2f7fd0',10);r(66,32,190,46,'#ffc83d',5)
r(66,56,146,176,'#0e1b2a',6);r(70,60,142,172,'#d9f1ff',4)
for y in(96,134):r(70,y,142,y+4,'#5b7f9c')
for x,y,c in((78,70,'#e4572e'),(108,70,'#f5b81c'),(78,108,'#1e9e57'),(108,108,'#c62828'),(78,146,'#f0701a'),(108,146,'#6b3a1e')):r(x,y,x+24,y+25,c,5);r(x+4,y+9,x+20,y+16,'#ffffff',2)
r(156,56,190,80,'#7dffae',4)
for y in(92,108,124):r(160,y,186,y+10,'#f4f4f4',4)
r(66,188,190,222,'#0e1b2a',6);r(72,192,184,202,'#7f8b99',3)
im.resize((256,256),Image.LANCZOS).save(root+'/Assets/_Project/Resources/UI/Icons/Hud/bar_vending.png')
