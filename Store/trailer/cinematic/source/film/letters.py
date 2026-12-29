# Extruded, bevelled 3D words for the film. Usage: blender -b -P letters.py -- outdir WORD...
import bpy,sys,struct,os
a=sys.argv[sys.argv.index('--')+1:];out=a[0];font=bpy.data.fonts.load('C:/Windows/Fonts/seguibl.ttf')
for word in a[1:]:
    cu=bpy.data.curves.new(word,'FONT');cu.body=word;cu.font=font;cu.align_x='CENTER';cu.extrude=.13;cu.bevel_depth=.012;cu.bevel_resolution=2;cu.resolution_u=10;cu.space_character=1.13 if word=='RASUL' else 1.04
    ob=bpy.data.objects.new(word,cu);bpy.context.collection.objects.link(ob);bpy.context.view_layer.update()
    me=bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()));me.calc_loop_triangles()
    par=list(range(len(me.vertices)))
    def find(i):
        while par[i]!=i:par[i]=par[par[i]];i=par[i]
        return i
    # the bevel, front and back are not joined by vertices: join by position
    at={}
    for v in me.vertices:
        k=tuple(round(c,4) for c in v.co)
        if k in at:par[find(v.index)]=find(at[k])
        else:at[k]=v.index
    for e in me.edges:par[find(e.vertices[0])]=find(e.vertices[1])
    parts={}
    for t in me.loop_triangles:parts.setdefault(find(t.vertices[0]),[]).append(t)
    top=max(v.co.y for v in me.vertices);letters=[]
    for tris in parts.values():
        vs=[];ns=[]
        for t in tris:
            for i in (0,2,1):                       # mirrored axis, so turn the triangle round
                c=me.vertices[t.vertices[i]].co;n=t.normal;vs.append((c.x/top,c.y/top,c.z/top));ns.append((n.x,n.y,n.z))
        letters.append((min(v[0] for v in vs),vs,ns))
    letters.sort(key=lambda l:l[0])
    with open(os.path.join(out,word+'.bin'),'wb') as f:
        f.write(struct.pack('<i',len(letters)))
        for _,vs,ns in letters:
            f.write(struct.pack('<i',len(vs)))
            for v,n in zip(vs,ns):f.write(struct.pack('<6f',v[0],v[1],-v[2],n[0],n[1],-n[2]))
    print('WORD',word,len(letters),'letters',sum(len(l[1]) for l in letters),'verts width',max(v[0] for l in letters for v in l[1])-letters[0][0])
