# Builds the custom campus props and exports them as OBJ for Unity. Units are metres.
import bpy, sys, os, math
out = sys.argv[sys.argv.index("--")+1]
mats = {}
def mat(n):
    if n not in mats: mats[n] = bpy.data.materials.new(n)
    return mats[n]
def clear():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
def mesh(name, v, f, m, smooth=False):
    me = bpy.data.meshes.new(name); me.from_pydata(v, [], f); me.materials.append(mat(m)); me.update()
    if smooth:
        for p in me.polygons: p.use_smooth = True
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); return o
def lathe(prof, seg, m, x=0, y=0, rot=0, smooth=True):
    v, f, n = [], [], len(prof)
    for i in range(seg):
        a = rot + 2*math.pi*i/seg
        v += [(x+r*math.cos(a), y+r*math.sin(a), z) for r, z in prof]
    for i in range(seg):
        j = (i+1) % seg
        for k in range(n-1): f.append((i*n+k, j*n+k, j*n+k+1, i*n+k+1))
    return mesh("lathe", v, f, m, smooth)
def box(cx, cy, cz, sx, sy, sz, m, rz=0):
    c, s = math.cos(rz), math.sin(rz); v = []
    for z in (-sz/2, sz/2):
        for x, y in ((-sx/2,-sy/2),(sx/2,-sy/2),(sx/2,sy/2),(-sx/2,sy/2)):
            v.append((cx+x*c-y*s, cy+x*s+y*c, cz+z))
    return mesh("box", v, [(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)], m)
def save(name):
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.wm.obj_export(filepath=os.path.join(out, name+".obj"), export_selected_objects=True, export_materials=True, forward_axis="NEGATIVE_Z", up_axis="Y", export_triangulated_mesh=True)
    print("SAVED", name); clear()
def text(s, size, m, depth=0.06, x=0, z=0):
    cu = bpy.data.curves.new("t", "FONT"); cu.body = s; cu.size = size; cu.extrude = depth; cu.offset = 0.012*size; cu.resolution_u = 3
    cu.align_x = "CENTER"; cu.align_y = "CENTER"; cu.materials.append(mat(m))
    o = bpy.data.objects.new("t", cu); o.location = (x, 0, z); o.rotation_euler = (math.pi/2, 0, 0); bpy.context.collection.objects.link(o)
clear()
# fountain: outer pool, inner pool, stacked bowls
lathe([(7.0,0),(7.0,.75),(7.15,.8),(7.15,.95),(6.5,.95),(6.5,.3)], 48, "Marble", smooth=False)
lathe([(3.6,.3),(3.6,1.25),(3.7,1.35),(3.2,1.35),(3.2,.9)], 40, "Marble", smooth=False)
lathe([(6.5,.62),(3.6,.62)], 48, "Water"); lathe([(3.2,1.15),(.01,1.15)], 40, "Water")
lathe([(1.1,.9),(1.0,1.5),(.5,1.8),(.42,2.5),(.6,2.7),(1.9,3.0),(2.05,3.2),(1.9,3.2),(.5,3.0),(.35,3.3),(.3,3.9),(.45,4.05),(1.2,4.3),(1.3,4.45),(1.15,4.45),(.35,4.3),(.22,4.6),(.2,5.0),(.65,5.25),(.7,5.35),(.15,5.3),(.18,5.6),(.05,5.95),(.0,6.0)], 32, "Marble")
for i in range(8):
    a = i*math.pi/4; lathe([(.35,0),(.35,1.1),(.42,1.15),(.42,1.3),(0,1.45)], 12, "Marble", 7.05*math.cos(a), 7.05*math.sin(a))
save("Fountain")
# gazebo: eight-sided, two-tier roof
R8 = math.pi/8
lathe([(4.6,0),(4.6,.25),(0,.25)], 32, "Marble", smooth=False)
for i in range(8):
    a = R8 + i*math.pi/4; x, y = 3.5*math.cos(a), 3.5*math.sin(a)
    box(x, y, 1.65, .18, .18, 2.8, "DarkWood", a)
    if i != 6:
        b = a+math.pi/4; x2, y2 = 3.5*math.cos(b), 3.5*math.sin(b); mx, my = (x+x2)/2, (y+y2)/2; L = math.hypot(x2-x, y2-y); r = math.atan2(y2-y, x2-x)
        for z in (.45, 1.15): box(mx, my, z, L, .08, .08, "DarkWood", r)
        for k in range(1, 9): box(x+(x2-x)*k/9, y+(y2-y)*k/9, .8, .05, .05, .7, "DarkWood", r)
lathe([(4.3,2.95),(4.3,3.12),(1.7,4.15),(1.7,3.95),(4.1,2.95)], 8, "RoofCream", rot=R8, smooth=False)
lathe([(1.5,4.0),(1.5,4.45)], 8, "DarkWood", rot=R8, smooth=False)
lathe([(1.95,4.4),(1.95,4.52),(.25,5.25),(.2,5.25),(1.8,4.4)], 8, "RoofCream", rot=R8, smooth=False)
lathe([(.25,5.2),(.3,5.4),(.1,5.6),(.06,6.0),(0,6.1)], 10, "DarkWood")
save("Gazebo")
# bollard light on white plinth
box(0,0,.35,.5,.5,.7,"Marble"); box(0,0,1.25,.26,.26,1.0,"LampGlow"); box(0,0,1.85,.36,.36,.14,"BlackMetal"); box(0,0,.76,.34,.34,.12,"BlackMetal")
for sx in (-1,1):
    for sy in (-1,1): box(sx*.14, sy*.14, 1.28, .05, .05, 1.05, "BlackMetal")
for k in range(4):
    for s in (-1,1): box(0, s*.14, .95+k*.22, .3, .03, .03, "BlackMetal"); box(s*.14, 0, .95+k*.22, .03, .3, .03, "BlackMetal")
save("Bollard")
# twin-arm street light, 9 m
lathe([(.14,0),(.12,.6),(.08,.7),(.05,9)], 10, "Steel")
for s in (-1,1):
    for k in range(5): box(s*(.2+k*.36), 0, 8.7+.35*math.sin((k+.5)/5*math.pi/2), .4, .06, .06, "Steel")
    box(s*2.05, 0, 9.03, .75, .24, .09, "Steel"); box(s*2.05, 0, 8.97, .6, .18, .04, "LampGlow")
save("StreetLight")
# bench
for k in range(5): box(0, -.2+k*.1, .45, 1.7, .08, .035, "BlackMetal")
for k in range(4): box(0, .28+k*.03, .58+k*.11, 1.7, .03, .08, "BlackMetal")
for s in (-1,1): box(s*.7, 0, .22, .06, .45, .44, "BlackMetal"); box(s*.82, .02, .68, .05, .5, .05, "BlackMetal")
save("Bench")
# lettering
for n, s, z in (("SignGate","UNIVERSITY OF RASUL",1.15),("SignA","ACADEMIC BLOCK-A",1.05),("SignB","ACADEMIC BLOCK-B",1.05),("SignAdmin","ADMINISTRATION BLOCK",.95)):
    text(s, z, "SignDark" if n in ("SignGate","SignAdmin") else "SignGrey"); 
    for o in list(bpy.context.collection.objects): o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.convert(target="MESH"); save(n)
# crest: navy shield with initials
sh = [(-.8,1),(-.4,1.12),(0,1.22),(.4,1.12),(.8,1),(.78,.1),(.55,-.55),(0,-1.1),(-.55,-.55),(-.78,.1)]
n = len(sh); v = [(x,-.08,z) for x,z in sh]+[(x,.05,z) for x,z in sh]
mesh("shield", v, [tuple(range(n-1,-1,-1)), tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)], "Navy")
text("UOR", .72, "SignWhite", .12, 0, .15)
bpy.ops.object.select_all(action="DESELECT")
for o in bpy.context.collection.objects:
    if o.type == "FONT": o.select_set(True); bpy.context.view_layer.objects.active = o
bpy.ops.object.convert(target="MESH"); save("Crest")
