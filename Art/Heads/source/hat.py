import sys
argv=sys.argv; sys.argv=argv[:-1]+['Z']
src=open('posetest.py').read(); src=src.replace("open('rigparts.py')","open('rigfinal.py')")
sr=open('rigfinal.py').read()
i=src.index("if part=='A':\n    dg="); h=src[:i]
import re
h=re.sub(r"exec\(open\('rigfinal.py'\).read\(\)\)","pass",h); h=re.sub(r"\b\w+,\w+=add\(\)|(?<!def )\badd\(\)","None",h)
exec(sr)
try: exec(h)
except Exception as e: print('##h',repr(e))
exec(src[src.index("sc.render.engine="):src.index("if part=='A':\n    show(*NEW)")])
hats=[o.name for o in bpy.data.objects if '_Hat_' in o.name]; print('##hats',hats)
hairs=[o.name for o in bpy.data.objects if '_Hair_' in o.name]
for n in hats+hairs:
    o=bpy.data.objects[n]; z=[(o.matrix_world@v.co).z for v in o.data.vertices]; print('##z',n,round(min(z),3),round(max(z),3))
sc.render.resolution_x=sc.render.resolution_y=300
H=[next(x for x in hats if 'ardhat' in x),next(x for x in hats if '_Cap' in x)]
new=[n for n in hairs if any(k in n for k in('StackedBob','ShortBobF','BettieW','BluntB','CenterP','HighPony','Pigtails','FlipLob','AsymBob','Shag','PoodleC','Pageboy','LongSwept'))]
for n in new+['Female_Hair_Mem_Black']:
    for k,hh in enumerate(H): show('Female_Head_2.0-LowPoly','Female_Torso_Tshirt-White',n,hh); shot(f'hat_{n[12:]}_{k}',(.62,-1,.25),1.68,.36)
