import sys
part=int(sys.argv[-1]); argv=sys.argv; sys.argv=argv[:-1]+['Z']
src=open('posetest.py').read(); exec(src[:src.index("if part=='A':\n    dg=")].replace("open('rigparts.py')","open('rigfinal.py')"))
s2=src[src.index("sc.render.engine="):src.index("if part=='A':\n    show(*NEW)")]; exec(s2)
exec(open('hair2.py').read()); part=int(argv[-1]); names=list(S)[part::4]; addhair(names)
sc.render.resolution_x=sc.render.resolution_y=400

tb=bpy.data.objects['Female_Torso_Tshirt-White']; dg=bpy.context.evaluated_depsgraph_get(); TB=BVHTree.FromObject(tb,dg); hb=bpy.data.objects['Female_Head_2.0-LowPoly']
fs=bpy.data.objects.new('fillsun',bpy.data.lights.new('fillsun','SUN'));sc.collection.objects.link(fs);fs.data.energy=1.1;fs.rotation_euler=Vector((-.6,.9,.8)).to_track_quat('Z','Y').to_euler()
for n in names:
    h='Female_Hair_'+n; o=bpy.data.objects[h]
    bad=0
    for v in o.data.vertices:
        q,nn,_,d=TB.find_nearest(v.co)
        if (v.co-q).dot(nn)<0 and d<.05: bad+=1
    ti=n not in('BettieWaves-Black','CenterPart-Blonde','PoodleCurls-Gold','Pageboy-Chestnut'); me=o.data; pk=poke([v.co for v in me.vertices],[p.vertices for p in me.polygons],samples(ti),0)
    print('##check',n,[(tuple(round(c*1000) for c in q)) for q in {tuple(x[3]) for x in pk if len(x)>3}][:4],'in shirt',bad,'head poking through',len(pk),'worst mm',round(1000*max([x[2] for x in pk] or [0]),1))
    show('Female_Head_2.0-LowPoly','Female_Torso_Tshirt-White',h)
    shot(f'h_{n}_q',(.62,-1,.10),1.655,.36); shot(f'h_{n}_w',(-.62,-1,.12),1.655,.36); shot(f'h_{n}_s',(1,-.12,.05),1.655,.36); shot(f'h_{n}_b',(.6,1,.2),1.655,.36)
    show('Female_Head_Body','Female_Torso_Tshirt-White',h); shot(f'h_{n}_o',(.62,-1,.12),1.655,.36)
