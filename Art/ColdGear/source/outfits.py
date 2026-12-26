"""Which garments exist, per body. build(b) makes them all and returns {short name: object}; LOOKS = outfits for the pictures."""
from pieces import *
def build(b,only=None):
    P='Female_' if b.g=='F' else 'Male_'; out={}
    def mk(name,fn,swaps=(('',None),),neutral=False):
        want=[name+n for n,_ in swaps if only is None or name+n in only]
        if not want: return
        g=fn()
        for n,s in swaps:
            if name+n in want: out[name+n]=g.make(('Neutral_' if neutral else P)+name+n,s)
    def two(c1,**m): return m
    # ---- FREEZER -------------------------------------------------------------------------------
    def parka(open_,xb=False,yoke=None,coll='stand',hd=True,**k):
        def f():
            g=coat(b,open_=open_,body='navy',yoke=yoke,zipc='dgray',shirt='gray',collar=coll,**k)
            if hd: hood(g,'navy','dgray')
            pocket(g,.112,.985,.088,.085,'navy','navy',d=.012)
            if xb: xback(g,'silver')
            return g
        return f
    N={'navy':'navy'}; O={'navy':'orange'}; Y={'navy':'lime'}
    mk('Torso_FreezerParkaOpen-',parka(True),(('Navy',None),('Orange',O),('Yellow',Y)))
    mk('Torso_FreezerParka-',parka(False),(('Navy',None),('Orange',O),('Yellow',Y)))
    mk('Torso_FreezerParkaTwoTone-',parka(False,xb=True,yoke='lime',sleeve='lime',sleeve_lo='lime',cuff='navy',stripes='hf',hem_stripe=False,hd=False),(('YellowNavy',None),('OrangeNavy',{'lime':'orange'})))
    def bomber():
        g=coat(b,open_=True,hem=.90,body='lime',rib='dgray',hem_stripe=False,cuff='dgray',shirt='dgray',seed=21,puff=.007); slash(g,'dgray'); return g
    mk('Torso_FreezerBomber-',bomber,(('Yellow',None),('Orange',{'lime':'orange'}),('Navy',{'lime':'navy'})))
    def suit(): g=bibsuit(b,'lime'); return hood(g,'lime','dgray',.95)
    mk('Torso_FreezerBibOver-',suit,(('Yellow',None),('Orange',{'lime':'orange'}),('Navy',{'lime':'navy','black':'dgray'})))
    def fb(st):
        def f(): g=bib(b,'navy',stripe=st); cargo(g,'navy',z=.70); return g
        return f
    mk('Legs_FreezerBib-',fb(False),(('Navy',None),('Orange',O),('Yellow',Y)))
    mk('Legs_FreezerBibStriped-',fb(True),(('Navy',None),('Orange',O),('Yellow',Y)))
    mk('Feet_FreezerBoots-',lambda:boots(b,'black','ink',cuff='dgray'),(('Black',None),('Brown',{'black':'brown','dgray':'dkbrown'})))
    mk('Hands_FreezerMittens-',lambda:mitten(b,'black',cuff='dgray'),(('Black',None),('Blue',{'black':'blue','dgray':'navy'}),('Brown',{'black':'brown','dgray':'dkbrown'}),('Rust',{'black':'rust','dgray':'rust'})))
    mk('Hands_FreezerGloves-',lambda:glove(b,'yellow',palm='black',cuff='yellow',d=.0075,gaunt=True,band='black'),(('Yellow',None),('Orange',{'yellow':'orange'}),('Black',{'yellow':'black','black':'dgray'})))
    mk('Hat_Balaclava-',lambda:balaclava(b),(('Black',None),('Navy',{'ink':'navy'})))
    mk('Hat_BalaclavaThreeHole-',lambda:balaclava(b,mouth=True),(('Black',None),('Navy',{'ink':'navy'})))
    mk('Hat_Beanie-',lambda:beanie(b),(('Navy',None),('Black',{'navy':'black'}),('Orange',{'navy':'orange'}),('Gray',{'navy':'gray'})))
    mk('Neck_Scarf-',lambda:scarf(b),(('Black',None),('Gray',{'ink':'gray'}),('Navy',{'ink':'navy'})))
    # ---- COOLER --------------------------------------------------------------------------------
    H=dict(hip=.014,th=.017,arm=.015,hem=.93,dr=.75,puff=.004,collar='low',hem_stripe=False)
    def hoodie():
        g=coat(b,body='navy',stripes='',arm_stripes=False,rib='navy',zipc=None,seed=31,**H); hood(g,'navy','navy',.92); strings(g,'blue'); kangaroo(g,'navy'); return g
    mk('Torso_CoolerHoodie-',hoodie,(('Navy',None),('Orange',{'navy':'orange','blue':'amber'}),('Gray',{'navy':'gray','blue':'silver'})))
    def ziphood():
        g=coat(b,open_=True,body='lime',shirt='dgray',shirt_hem=.955,rib='lime',seed=32,zipc='gray',lining='lime',**H); hood(g,'lime','lime',.92); strings(g,'silver'); return g
    mk('Torso_CoolerHoodieZip-',ziphood,(('Yellow',None),('Orange',{'lime':'orange'})))
    J=dict(hip=.012,th=.021,arm=.018,hem=.90,dr=.8,puff=.004,hem_stripe=False)
    def light():
        g=coat(b,open_=True,body='navy',shirt='mgray',shirt_hem=.95,stripes='',arm_stripes='one',seed=33,zipc='silver',lining='navy',**J); chest_stripe(g,'silver'); slash(g,'silver')
        return g
    mk('Torso_CoolerJacketOpen-',light,(('Navy',None),('Orange',{'navy':'orange'})))
    def vis():
        g=coat(b,body='lime',seed=34,zipc='dgray',**J); slash(g,'dgray'); return g
    mk('Torso_CoolerJacketHiVis-',vis,(('Yellow',None),('Orange',{'lime':'orange'})))
    def qz():
        g=coat(b,body='navy',stripes='',arm_stripes=False,rib='navy',zipc='mgray',cut=.6,collar='stand',seed=35,**{k:v for k,v in H.items() if k!='collar'}); return g
    mk('Torso_CoolerQuarterZip-',qz,(('Navy',None),('Gray',{'navy':'gray'})))
    def vesthood(col):
        def f():
            g=coat(b,body='gray',stripes='',arm_stripes=False,rib='gray',zipc=None,seed=36,**H); hood(g,'gray','dgray',.95); strings(g,'silver')
            v=coat(b,th=.028,arm=.034,hem=.955,dr=.45,hip=.026,body=col,vest=True,collar='none',cuff=col,stripes='hv',zipc='dgray',lining='gray',hem_stripe=True,seed=37,puff=.002,jit=.001)
            if col=='lime': xback(v,'silver')
            # what the vest covers is left out, so that it never comes through when somebody bends
            arm=lambda i:sum(w for n,w in g.w[i].items() if n[:5] in('Shoul','Elbow','Wrist'))
            keep=[j for j,f_ in enumerate(g.f) if not all(.985<g.v[i].z<1.28 and abs(g.v[i].x)<.17 and arm(i)<.05 for i in f_)]
            g.f=[g.f[j] for j in keep]; g.c=[g.c[j] for j in keep]
            k=len(g.v); g.v+=v.v; g.f+=[tuple(i+k for i in f_) for f_ in v.f]; g.c+=v.c; g.w+=v.w; return g
        return f
    mk('Torso_CoolerHoodieVest-',vesthood('orange'),(('GrayOrange',None),('NavyOrange',{'gray':'navy','dgray':'navy'})))
    mk('Torso_CoolerHoodieVest-',vesthood('lime'),(('GrayYellow',None),('NavyYellow',{'gray':'navy'})))
    def jeans(): g=pants(b,.010,'denim',tuck=.012,tz=.20,bottom=.125); jean_bits(g,'denim'); return g
    mk('Legs_CoolerJeans-',jeans,(('Blue',None),('DkBlue',{'denim':'blue'}),('Charcoal',{'denim':'dgray'})))
    def cg(): g=pants(b,.015,'khaki',tuck=.012,flare=.004,tz=.20,bottom=.125,seed=41); cargo(g,'khaki',z=.66,d=.013); return g
    mk('Legs_CoolerCargo-',cg,(('Khaki',None),('Charcoal',{'khaki':'dgray'}),('Navy',{'khaki':'navy'})))
    mk('Feet_CoolerBoots-',lambda:boots(b,'tan','leather',tall=False,cuff='brown',laces='brown'),(('Tan',None),('Brown',{'tan':'brown','leather':'dkbrown','brown':'dkbrown'})))
    mk('Hands_CoolerGloves-',lambda:glove(b,'black',palm='dgray',d=.004),(('Black',None),('Tan',{'black':'khaki','dgray':'dgray'})))
    mk('Hands_CoolerFingerless-',lambda:glove(b,'black',d=.004,fingerless=True),(('Black',None),('Gray',{'black':'gray'})))
    return out

T='Torso_';L='Legs_';H_='Hands_';F_='Feet_';A='Hat_';N_='Neck_'
LOOKS={'F':dict(
 freezer=[('Hair_CenterPart-Blonde',[T+'FreezerParkaOpen-Navy',L+'FreezerBib-Navy',H_+'FreezerMittens-Blue',F_+'FreezerBoots-Black',A+'Beanie-Navy',N_+'Scarf-Black']),
  ('Hair_ShortBobFringe-Brown',[T+'FreezerParka-Orange',L+'FreezerBib-Orange',H_+'FreezerMittens-Brown',F_+'FreezerBoots-Black',A+'Beanie-Black']),
  (None,[T+'FreezerBibOver-Yellow',L+'FreezerBibStriped-Yellow',H_+'FreezerMittens-Black',F_+'FreezerBoots-Black',A+'BalaclavaThreeHole-Black']),
  ('Hair_Mem_Red',[T+'FreezerParkaTwoTone-YellowNavy',L+'FreezerBibStriped-Yellow',H_+'FreezerGloves-Black',F_+'FreezerBoots-Black',A+'Beanie-Black'])],
 cooler=[('Hair_CenterPart-Blonde',[T+'CoolerHoodie-Navy',L+'CoolerJeans-Blue',H_+'CoolerFingerless-Black',F_+'CoolerBoots-Tan']),
  ('Hair_ShortBobFringe-Brown',[T+'CoolerHoodieZip-Yellow',L+'CoolerJeans-Charcoal',H_+'CoolerFingerless-Black',F_+'CoolerBoots-Tan']),
  ('Hair_HighPonytail-Chestnut',[T+'CoolerJacketHiVis-Orange',L+'CoolerJeans-DkBlue',H_+'CoolerGloves-Black',F_+'CoolerBoots-Tan']),
  ('Hair_Mem_Black',[T+'CoolerJacketOpen-Navy',L+'CoolerCargo-Charcoal',F_+'CoolerBoots-Brown',A+'Beanie-Gray'])]),
 'M':dict(
 freezer=[('Hair_Reg_Brown',[T+'FreezerParkaOpen-Orange',L+'FreezerBib-Navy',H_+'FreezerGloves-Orange',F_+'FreezerBoots-Black',A+'Beanie-Navy']),
  ('Hair_Reg_Brown',[T+'FreezerParka-Navy',L+'FreezerBibStriped-Navy',H_+'FreezerGloves-Yellow',F_+'FreezerBoots-Black',A+'Beanie-Black',N_+'Scarf-Black']),
  (None,[T+'FreezerBomber-Yellow',L+'FreezerBib-Yellow',H_+'FreezerGloves-Black',F_+'FreezerBoots-Black',A+'Balaclava-Black']),
  (None,[T+'FreezerBibOver-Orange',L+'FreezerBib-Orange',H_+'FreezerMittens-Brown',F_+'FreezerBoots-Black',A+'BalaclavaThreeHole-Navy'])],
 cooler=[('Hair_Reg_Brown',[T+'CoolerHoodie-Orange',L+'CoolerCargo-Navy',H_+'CoolerFingerless-Black',F_+'CoolerBoots-Tan']),
  ('Hair_Reg_Brown',[T+'CoolerJacketOpen-Orange',L+'CoolerCargo-Charcoal',H_+'CoolerGloves-Tan',F_+'CoolerBoots-Brown']),
  ('Hair_Reg_Brown',[T+'CoolerHoodieVest-GrayOrange',L+'CoolerJeans-Blue',H_+'CoolerGloves-Tan',F_+'CoolerBoots-Brown']),
  ('Hair_Reg_Black',[T+'CoolerQuarterZip-Navy',L+'CoolerCargo-Khaki',H_+'CoolerGloves-Black',F_+'CoolerBoots-Brown',A+'Beanie-Navy'])])}
