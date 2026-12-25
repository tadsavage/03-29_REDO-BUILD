import bpy,sys
S=bpy.app.driver_namespace
def load(p):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=p); r={}
    arms=[o for o in bpy.data.objects if o.type=='ARMATURE']
    for o in bpy.data.objects:
        if o.type=='MESH':
            c=[tuple(round(x,4) for x in o.matrix_world@v.co) for v in o.data.vertices]
            r[o.name]=(len(c),len(o.data.polygons),tuple(sorted(m.name for m in o.data.materials if m)),hash(tuple(c)),max((len(v.groups) for v in o.data.vertices)),min(len(v.groups) for v in o.data.vertices),
              hash(tuple(tuple(sorted((o.vertex_groups[g.group].name,round(g.weight,3)) for g in v.groups)) for v in o.data.vertices)))
    b={a.name:{x.name:tuple(round(y,4) for y in x.head_local) for x in a.data.bones} for a in arms}
    return r,b
import glob
a,ab=load(sys.argv[-2]); n,nb=load(sys.argv[-1])
print('##meshes',len(a),len(n),'missing',set(a)-set(n),'added',{k:n[k] for k in set(n)-set(a)})
print('##changed',[(k,[i for i in range(7) if a[k][i]!=n[k][i]]) for k in a if a[k]!=n[k]]); print('##armatures',list(ab),list(nb),'bones same',ab==nb)
