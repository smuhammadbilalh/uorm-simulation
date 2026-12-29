# Builds the drivable car and the parked campus bus, exports them as OBJ for Unity. Units are metres.
# blender --background --factory-startup --python make_car.py -- <Assets/Models folder> [preview folder]
# Front of every vehicle is Blender -Y, which becomes +Z in Unity. CarBody, CarInterior and CarBus are symmetric left
# to right; the steering wheel and its column are separate files that CarFactory.cs places on the right.
import bpy, bmesh, sys, os, math
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
args = sys.argv[sys.argv.index("--")+1:]; out = args[0]; prev = args[1] if len(args) > 1 else None
mats = {}
LOOK = {"CarPaint":(.86,.87,.88,.12,0),"CarGlass":(.02,.03,.035,.04,0),"CarTrim":(.012,.012,.013,.45,0),"CarGloss":(.008,.008,.01,.08,0),"CarHeadlight":(.95,.97,1,.05,0),
 "CarChrome":(.62,.64,.66,.15,1),"CarTail":(.5,.008,.01,.08,0),"CarAmber":(.85,.3,.02,.1,0),"CarReverse":(.85,.85,.85,.1,0),"CarLining":(.10,.10,.105,.8,0),"CarSeat":(.055,.055,.065,.85,0),
 "CarDash":(.03,.03,.033,.6,0),"CarScreen":(.02,.07,.12,.1,0),"CarPlate":(.85,.85,.82,.4,0),"CarPlateText":(.02,.02,.03,.5,0),"CarTyre":(.015,.015,.016,.85,0),"CarRim":(.55,.56,.58,.25,1),
 "CarDisc":(.25,.25,.26,.4,1),"CarBusBlue":(.015,.09,.40,.15,0),"CarBusGlass":(.015,.022,.028,.05,0)}
def mat(n):
    if n not in mats:
        m = mats[n] = bpy.data.materials.new(n); r, g, b, rough, metal = LOOK[n]
        m.diffuse_color = (r, g, b, 1); m.use_nodes = True; s = m.node_tree.nodes["Principled BSDF"].inputs
        s["Base Color"].default_value = (r, g, b, 1); s["Roughness"].default_value = rough; s["Metallic"].default_value = metal
        if n == "CarGlass": s["Alpha"].default_value = .45; m.surface_render_method = "BLENDED"
    return mats[n]
def clear():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
def link(o): bpy.context.collection.objects.link(o); return o

clear()   # the factory scene holds a cube, a camera and a lamp
# ---------- small solid parts ----------
def mesh(name, v, f, m, smooth=False):
    me = bpy.data.meshes.new(name); me.from_pydata([tuple(p) for p in v], [], f); me.materials.append(mat(m)); me.update()
    for p in me.polygons: p.use_smooth = smooth
    return link(bpy.data.objects.new(name, me))
def rbox(c, s, m, bevel=.02, seg=2, rot=(0,0,0), taper=1, both=False):
    """Rounded box; taper narrows the top. both=True also makes the mirror copy at -x."""
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts:
        k = taper if v.co.z > 0 else 1; v.co = Vector((v.co.x*s[0]*k, v.co.y*s[1], v.co.z*s[2]))
    if bevel > 0: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=min(bevel, min(s)*.49), segments=seg, profile=.5, affect="EDGES")
    from mathutils import Euler
    bm.transform(Matrix.Translation(c) @ Euler([math.radians(a) for a in rot]).to_matrix().to_4x4())
    if both:
        d = bmesh.ops.duplicate(bm, geom=bm.verts[:]+bm.edges[:]+bm.faces[:])["geom"]
        for v in d:
            if isinstance(v, bmesh.types.BMVert): v.co.x = -v.co.x
        bmesh.ops.reverse_faces(bm, faces=[f for f in d if isinstance(f, bmesh.types.BMFace)])
    me = bpy.data.meshes.new("rbox"); bm.to_mesh(me); bm.free(); me.materials.append(mat(m))
    for p in me.polygons: p.use_smooth = bevel > 0
    if bevel > 0: me.set_sharp_from_angle(angle=math.radians(50))
    return link(bpy.data.objects.new("rbox", me))
def lathe_x(prof, seg, m, c=(0,0,0), smooth=True):
    """Spin (radius, x) points round the X axis."""
    n = len(prof); v = []; f = []
    for i in range(seg):
        a = 2*math.pi*i/seg; v += [(c[0]+x, c[1]+r*math.cos(a), c[2]+r*math.sin(a)) for r, x in prof]
    for i in range(seg):
        j = (i+1) % seg
        for k in range(n-1): f.append((i*n+k, i*n+k+1, j*n+k+1, j*n+k))
    o = mesh("lathe", v, f, m, smooth); o.data.set_sharp_from_angle(angle=math.radians(40)); return o
def text(s, size, m, loc, rotz=0, depth=.002):
    cu = bpy.data.curves.new("t", "FONT"); cu.body = s; cu.size = size; cu.extrude = depth; cu.resolution_u = 2; cu.align_x = "CENTER"; cu.align_y = "CENTER"; cu.materials.append(mat(m))
    o = link(bpy.data.objects.new("t", cu)); o.location = loc; o.rotation_euler = (math.pi/2, 0, rotz)
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.convert(target="MESH"); return o

# ---------- cutting shapes exactly into a smooth body ----------
def area(p): return sum(p[i-1][0]*p[i][1]-p[i][0]*p[i-1][1] for i in range(len(p)))/2
def rnd(p, r, seg=4):
    """Round the corners of a convex outline."""
    if area(p) < 0: p = p[::-1]
    q = []
    for i in range(len(p)):
        a, b, c = Vector(p[i-1]), Vector(p[i]), Vector(p[(i+1) % len(p)]); k = min(r, (a-b).length*.45, (c-b).length*.45)
        s, e = b+(a-b).normalized()*k, b+(c-b).normalized()*k
        for j in range(seg+1): t = j/seg; q.append(s*(1-t)**2+b*2*t*(1-t)+e*t*t)
    return q
def ring(cx, cy, r, seg=20, ry=None): return [Vector((cx+r*math.cos(2*math.pi*i/seg), cy+(ry or r)*math.sin(2*math.pi*i/seg))) for i in range(seg)]
def shrink(p, d):
    q = []
    for i in range(len(p)):
        a, b, c = p[i-1], p[i], p[(i+1) % len(p)]; e, f = (b-a).normalized(), (c-b).normalized(); n = Vector((-e.y, e.x)); m = Vector((-f.y, f.x)); h = (n+m).normalized()
        q.append(b+h*(d/max(.3, h.dot(n))))
    return q
V3 = {"x": lambda a, b: Vector((0, a, b)), "y": lambda a, b: Vector((a, 0, b)), "z": lambda a, b: Vector((a, b, 0))}
def region(bm, faces, poly, axis, rest=None):
    """Split faces along a convex outline seen along an axis; returns the faces inside it. rest collects those outside."""
    S = list(faces); up = V3[axis]
    for i in range(len(poly)):
        a, b = poly[i-1], poly[i]
        if (b-a).length < 1e-5 or not S: continue
        no = up((b-a).y, -(b-a).x).normalized(); co = up(a.x, a.y)
        geom = list({e for f in S for e in f.edges})+list({v for f in S for v in f.verts})+S
        r = bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-5, plane_co=co, plane_no=no)["geom"]
        F = [f for f in set(r+S) if isinstance(f, bmesh.types.BMFace) and f.is_valid]; S = [f for f in F if (f.calc_center_median()-co).dot(no) < 0]
        if rest is not None: s = set(S); rest += [f for f in F if f not in s]
    return S
def paint(faces, m, idx):
    for f in faces: f.material_index = idx[m]
def rim(bm, S, w, depth, m, idx):
    r = bmesh.ops.inset_region(bm, faces=S, use_boundary=False, use_even_offset=True, thickness=w, depth=depth)["faces"]; paint(r, m, idx); return S
def gap(bm, faces, poly, axis, w, m, idx):
    strip = []; region(bm, region(bm, faces, poly, axis), shrink(poly, w), axis, strip); paint(strip, m, idx)
def smooth_shell(rows, crease, cap_first=True, cap_last=True, levels=2):
    """rows: half sections from bottom centre round to top centre. Returns the whole smooth body as an object."""
    n = len(rows[0]); v = []; f = []; full = 2*n-2
    for r in rows: v += [tuple(p) for p in r]+[(-p[0], p[1], p[2]) for p in r[n-2:0:-1]]
    for i in range(len(rows)-1):
        for k in range(full): l = (k+1) % full; f.append((i*full+k, i*full+l, (i+1)*full+l, (i+1)*full+k))
    for on, i in ((cap_first, 0), (cap_last, len(rows)-1)):
        if on:
            for k in range(n//2-1):
                for a, b, c, d in ((k, k+1, n-2-k, n-1-k), (-k % full, (-k-1) % full, (k+2-n) % full, (k+1-n) % full)): f.append(tuple(i*full+q for q in (a, b, c, d)))
    me = bpy.data.meshes.new("shell"); me.from_pydata(v, [], f); me.update(); o = link(bpy.data.objects.new("shell", me))
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    cr = bm.edges.layers.float.new("crease_edge"); bm.verts.ensure_lookup_table()
    for (row0, row1, k, c) in crease:
        for i in range(row0, row1):
            for q in (k, (full-k) % full):
                e = bm.edges.get((bm.verts[i*full+q], bm.verts[(i+1)*full+q]))
                if e: e[cr] = c
    bm.to_mesh(me); bm.free()
    md = o.modifiers.new("s", "SUBSURF"); md.levels = levels; md.render_levels = levels; bpy.context.view_layer.objects.active = o; bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.ops.object.modifier_apply(modifier="s")
    for p in o.data.polygons: p.use_smooth = True
    return o
def half(o):
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.bisect_plane(bm, geom=bm.verts[:]+bm.edges[:]+bm.faces[:], dist=1e-4, plane_co=(0,0,0), plane_no=(-1,0,0), clear_outer=True); return bm
def whole(bm, name, names, base):
    """Mirror the finished half, weld the middle and borrow the shading of the uncut body."""
    d = bmesh.ops.duplicate(bm, geom=bm.verts[:]+bm.edges[:]+bm.faces[:])["geom"]
    for v in d:
        if isinstance(v, bmesh.types.BMVert): v.co.x = -v.co.x
    bmesh.ops.reverse_faces(bm, faces=[f for f in d if isinstance(f, bmesh.types.BMFace)])
    bmesh.ops.remove_doubles(bm, verts=[v for v in bm.verts if abs(v.co.x) < 1e-3], dist=1e-4)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for n in names: me.materials.append(mat(n))
    for p in me.polygons: p.use_smooth = True
    o = link(bpy.data.objects.new(name, me)); md = o.modifiers.new("n", "DATA_TRANSFER"); md.object = base; md.use_loop_data = True; md.data_types_loops = {"CUSTOM_NORMAL"}; md.loop_mapping = "POLYINTERP_NEAREST"
    bpy.context.view_layer.objects.active = o; bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.ops.object.modifier_apply(modifier="n"); return o
def wheel_well(bm, cy, cz, r, idx, depth):
    """Open the arch and line it."""
    S = region(bm, [f for f in bm.faces if f.calc_center_median().x > .3], ring(cy, cz, r, 30), "x"); S = [f for f in S if f.normal.x > .2 or f.calc_center_median().z < .3]
    bmesh.ops.delete(bm, geom=S, context="FACES")
def well_part(o, cy, cz, r, x0, miss=.80):
    """Dark liner behind an arch, from the body edge inwards."""
    n = 26; v = []; f = []
    for i in range(n+1):
        a = math.radians(-12+204*i/n); y, z = cy+r*math.cos(a), cz+r*math.sin(a); h = surf(o, (3, cy+(r+.006)*math.cos(a), cz+(r+.006)*math.sin(a)), (-1,0,0)); v += [((h.x if h and h.x > miss-.2 else miss)+.0015, y, z), (x0, y, z)]
    c = len(v); v.append((x0, cy, cz)); f = [(2*i, 2*i+1, 2*i+3, 2*i+2) for i in range(n)]+[(2*i+1, c, 2*i+3) for i in range(n)]+[(2*n+1, c, 1)]
    for s in (1, -1):
        g = []
        for q in f:
            p = [Vector((v[k][0]*s, v[k][1], v[k][2])) for k in q]; m = sum(p, Vector())/len(p); no = (p[1]-p[0]).cross(p[2]-p[0]); g.append(q if no.dot(Vector((s*.8, cy, cz))-m) > 0 else q[::-1])
        mesh("well", [(p[0]*s, p[1], p[2]) for p in v], g, "CarTrim", False)
def surf(o, origin, d):
    t = BVHTree.FromPolygons([w.co for w in o.data.vertices], [p.vertices for p in o.data.polygons]); return t.ray_cast(Vector(origin), Vector(d))[0]

def finish(name, extra=()):
    """Join everything in the scene except `extra` into one object and export it."""
    obs = [o for o in bpy.context.collection.objects if o.type == "MESH" and o not in extra]
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]; bpy.ops.object.transform_apply(location=True, rotation=True, scale=True) if len(obs) else None
    if len(obs) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.name = name; o.data.name = name
    bpy.ops.wm.obj_export(filepath=os.path.join(out, name+".obj"), export_selected_objects=True, export_materials=True, forward_axis="NEGATIVE_Z", up_axis="Y", export_triangulated_mesh=True)
    o.data.calc_loop_triangles(); c = {}
    for t in o.data.loop_triangles: k = o.data.materials[t.material_index].name; c[k] = c.get(k, 0)+1
    print(c); print("SAVED", name, "triangles", len(o.data.loop_triangles), "size", tuple(round(d, 3) for d in o.dimensions)); return o

# ================= CAR =================
FRONT, REAR, AXLE, TRACK, WR = -1.17, 1.28, .305, .735, .305     # axles along y, wheel height, half track, wheel radius
def H(y, w, zb, sh, hc, back=(0,)*12):
    p = [(0,zb),(w*.6,zb),(w-.09,zb+.005),(w-.012,zb+.13),(w+.004,zb+(sh-zb)*.52),(w,sh-.13),(w-.03,sh-.035),(w-.085,sh+.008),(w-.15,sh+(hc-sh)*.35),(w-.23,sh+(hc-sh)*.62),(.32,sh+(hc-sh)*.93),(0,hc)]
    return [(x, y+b, z) for (x, z), b in zip(p, back)]
def K(yl, y8, y9, y11, w, belt, roof, re):
    zb = .18; p = [(0,yl,zb),(w*.6,yl,zb),(w-.09,yl,zb+.005),(w-.012,yl,zb+.13),(w+.004,yl,.53),(w,yl,belt-.17),(w-.028,yl,belt-.045),(w-.07,yl,belt),((w-.07)*.45+re*.55,y8,belt+(roof-.07-belt)*.58),(re,y9,roof-.075),(re*.62,(y9+y11*2)/3,roof-.012),(0,y11,roof)]; return p
def bow(k): return [k*(x**2) for x in (0,.55,.9,1,1,1,1,.95,.8,.66,.3,0)]
rows = [
 H(-1.90,.66,.25,.605,.645,bow(.17)), H(-1.855,.765,.205,.655,.70,bow(.15)), H(-1.70,.83,.18,.715,.775,bow(.07)), H(-1.42,.85,.18,.79,.855), H(-1.12,.853,.18,.855,.915),
 H(-.84,.853,.18,.905,.955,(0,0,0,0,0,0,0,0,.0,-.03,-.12,-.15)),
 K(-.42,-.36,-.10,-.24,.853,.945,1.475,.575), K(.05,.05,.14,.10,.855,.955,1.51,.60), K(.52,.52,.52,.52,.855,.965,1.512,.60), K(.98,.98,.92,.95,.853,.985,1.485,.585), K(1.36,1.34,1.30,1.38,.845,1.0,1.43,.555),
 H(1.68,.825,.19,1.0,1.01,(0,0,0,0,0,0,0,0,.0,.03,.05,.06)), H(1.80,.79,.215,.955,.985,[-b for b in bow(.07)]), H(1.87,.71,.26,.90,.93,[-b for b in bow(.13)])]
base = smooth_shell(rows, [(5,11,9,.45),(1,12,6,.55),(0,13,2,.4)])
for v in base.data.vertices:            # gently flared arches
    for cy in (FRONT, REAR):
        d = math.hypot(v.co.y-cy, v.co.z-AXLE)
        if d < .52 and abs(v.co.x) > .6 and v.co.z < .8: v.co.x += math.copysign(.016*math.cos(max(0, d-.36)/.16*math.pi/2)**2, v.co.x)
base.data.update()
names = ["CarPaint","CarGlass","CarTrim","CarGloss","CarHeadlight","CarChrome","CarTail","CarAmber","CarReverse","CarLining"]; idx = {n: i for i, n in enumerate(names)}
bm = half(base); C = lambda f: f.calc_center_median(); v2 = lambda *p: [Vector(q) for q in p]
paint([f for f in bm.faces if f.normal.z < -.55 and C(f).z < .3], "CarTrim", idx)
side = lambda: [f for f in bm.faces if f.normal.x > .35]; front = lambda: [f for f in bm.faces if C(f).y < -1.2 and f.normal.y < -.02]; back = lambda: [f for f in bm.faces if C(f).y > 1.2 and f.normal.y > .02]
# sills
paint(region(bm, side(), v2((-1.0,.1),(1.0,.1),(1.0,.255),(-1.0,.255)), "x"), "CarTrim", idx)
# doors, bonnet, tailgate
gap(bm, side(), rnd([(-.74,.285),(.19,.285),(.20,.99),(-.80,.99),(-.81,.6)], .05), "x", .008, "CarTrim", idx)
gap(bm, side(), rnd([(.20,.285),(.80,.285),(.98,.62),(1.07,.99),(.205,.99)], .05), "x", .008, "CarTrim", idx)
gap(bm, [f for f in bm.faces if f.normal.z > .3 and C(f).y < -.8], rnd([(-.5,-1.735),(.50,-1.70),(.655,-1.50),(.725,-1.1),(.735,-.90),(-.5,-.90)], .08), "z", .008, "CarTrim", idx)
gap(bm, back(), rnd([(-.5,.50),(.50,.50),(.555,.72),(.585,1.04),(-.5,1.04)], .06), "y", .008, "CarTrim", idx)
# windows: gloss black surround with glass inside
glass = []
def window(S, w=.008, d=-.006): S = rim(bm, S, w, d, "CarTrim", idx); paint(S, "CarGlass", idx); glass.extend(S)
dlo = region(bm, [f for f in side() if C(f).z > .9], rnd([(-.70,.975),(1.15,1.015),(1.30,1.10),(1.06,1.365),(.80,1.41),(.10,1.425),(-.10,1.395)], .06), "x"); paint(dlo, "CarGloss", idx)
for p in ([(-.60,.99),(.175,1.0),(.155,1.402),(.09,1.402),(-.09,1.372)], [(.245,1.0),(.93,1.013),(.905,1.375),(.80,1.392),(.225,1.402)], [(.975,1.02),(1.14,1.035),(1.225,1.105),(1.04,1.335),(.95,1.36)]):
    dlo = [f for f in bm.faces if f.material_index == idx["CarGloss"]]; window(region(bm, dlo, rnd(p, .035), "x"))
fs = [f for f in bm.faces if f.normal.y < -.25 and C(f).z > .93 and -1.1 < C(f).y < .1]
S = region(bm, fs, rnd([(-.9,.955),(.685,.945),(.535,1.405),(-.9,1.455)], .05), "y"); paint(S, "CarGloss", idx); window(region(bm, S, rnd([(-.9,.985),(.645,.975),(.505,1.385),(-.9,1.432)], .05), "y"))
rs = [f for f in bm.faces if f.normal.y > .25 and C(f).z > .98 and C(f).y > 1.25]
S = region(bm, rs, rnd([(-.9,1.055),(.62,1.055),(.50,1.375),(-.9,1.395)], .06), "y"); paint(S, "CarGloss", idx); window(region(bm, S, rnd([(-.9,1.08),(.575,1.08),(.465,1.355),(-.9,1.372)], .05), "y"))
# head lamps: dark bezel, two round projectors, a light strip
S = region(bm, front(), rnd([(.425,.592),(.62,.565),(.79,.615),(.815,.70),(.70,.725),(.44,.655)], .02), "y"); S = rim(bm, S, .005, -.008, "CarTrim", idx); paint(S, "CarGloss", idx)
for x, r in ((.565,.034),(.672,.036)):
    T = region(bm, [f for f in S if f.is_valid], ring(x, .628, r), "y"); S = [f for f in bm.faces if f.material_index == idx["CarGloss"] and C(f).y < -1.2]
    T = rim(bm, T, .005, .0, "CarChrome", idx); paint(T, "CarHeadlight", idx)
S = [f for f in bm.faces if f.material_index == idx["CarGloss"] and C(f).y < -1.2]; paint(region(bm, S, v2((.48,.662),(.77,.70),(.77,.712),(.48,.674)), "y"), "CarHeadlight", idx)
# grilles and fog lamps
S = region(bm, front(), rnd([(-.5,.592),(.405,.592),(.418,.645),(-.5,.638)], .015), "y"); S = rim(bm, S, .007, -.012, "CarChrome", idx); paint(S, "CarGloss", idx)
S = region(bm, front(), rnd([(-.6,.285),(.46,.285),(.53,.335),(.47,.445),(-.6,.445)], .03), "y"); S = rim(bm, S, .012, -.022, "CarTrim", idx); paint(S, "CarGloss", idx)
for z in (.325,.362,.399): paint(region(bm, [f for f in bm.faces if f.material_index == idx["CarGloss"] and C(f).y < -1.2 and C(f).z < .47], v2((-.6,z),(.6,z),(.6,z+.010),(-.6,z+.010)), "y"), "CarChrome", idx)
S = region(bm, front(), rnd([(.575,.325),(.70,.34),(.735,.42),(.60,.445)], .03), "y"); S = rim(bm, S, .008, -.012, "CarTrim", idx); paint(S, "CarGloss", idx)
paint(rim(bm, region(bm, S, ring(.655,.385,.032), "y"), .004, 0, "CarChrome", idx), "CarHeadlight", idx)
paint(region(bm, front(), v2((-.6,.1),(.8,.1),(.8,.262),(-.6,.262)), "y"), "CarTrim", idx)
# tail lamps, rear bumper insert
S = region(bm, region(bm, back(), v2((1.60,.5),(2.2,.5),(2.2,1.2),(1.60,1.2)), "x"), rnd([(.60,.70),(.80,.73),(.83,.93),(.76,.985),(.625,.93)], .025), "y"); S = rim(bm, S, .005, -.004, "CarTrim", idx); paint(S, "CarTail", idx)
S = [f for f in S if f.is_valid]; paint(S, "CarTail", idx)
T = region(bm, S, v2((.5,.765),(.9,.785),(.9,.825),(.5,.805)), "y"); paint(T, "CarAmber", idx); S = [f for f in bm.faces if f.material_index == idx["CarTail"]]
paint(region(bm, S, v2((.5,.725),(.9,.745),(.9,.785),(.5,.765)), "y"), "CarReverse", idx)
S = region(bm, back(), rnd([(-.6,.235),(.56,.235),(.60,.31),(.52,.365),(-.6,.365)], .03), "y"); paint(rim(bm, S, .008, -.008, "CarTrim", idx), "CarTrim", idx)
T = region(bm, back(), rnd([(.575,.40),(.70,.41),(.70,.435),(.575,.425)], .008), "y"); paint(T, "CarTail", idx)
for cy in (FRONT, REAR): wheel_well(bm, cy, AXLE, .362, idx, .5)
# inside lining: an offset, reversed copy of the shell without the glass, and window reveals
keep = [f for f in bm.faces if f.material_index != idx["CarGlass"] and -.88 < C(f).y < 1.80 and not (C(f).y < -.70 and f.normal.z > .5 and C(f).z < 1.0)]
glassedge = [e for e in bm.edges if len(e.link_faces) == 2 and sum(f.material_index == idx["CarGlass"] for f in e.link_faces) == 1]
tree = BVHTree.FromPolygons([w.co for w in base.data.vertices], [p.vertices for p in base.data.polygons])
bn = [w.normal.copy() for w in base.data.vertices]
def nrm(p):
    c, n, i, d = tree.find_nearest(p); q = Vector()
    for k in base.data.polygons[i].vertices: q += bn[k]/((base.data.vertices[k].co-p).length+.004)
    return q.normalized()
quads = [(e.verts[0].co.copy(), e.verts[1].co.copy(), nrm(e.verts[0].co), nrm(e.verts[1].co)) for e in glassedge]
polys = [[(v.co - nrm(v.co)*.028) for v in f.verts] for f in keep]
bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(2.6), use_dissolve_boundaries=False, verts=bm.verts[:], edges=bm.edges[:], delimit={"MATERIAL"})   # cuts leave slivers; shading comes from the uncut body
bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
car = whole(bm, "CarBody", names, base); bpy.data.objects.remove(base)
v, f = [], []
def add(ps):
    for s in (1, -1): b = len(v); v.extend((p.x*s, p.y, p.z) for p in (ps if s < 0 else ps[::-1])); f.append(tuple(range(b, b+len(ps))))
for p in polys: add(p)
for a, b, n, m in quads: q = [a, b, b-m*.028, a-n*.028]; add(q); add(q[::-1])
lin = mesh("lining", v, f, "CarLining"); b2 = bmesh.new(); b2.from_mesh(lin.data); bmesh.ops.remove_doubles(b2, verts=b2.verts, dist=.0006); bmesh.ops.dissolve_limit(b2, angle_limit=math.radians(6), use_dissolve_boundaries=False, verts=b2.verts[:], edges=b2.edges[:]); bmesh.ops.triangulate(b2, faces=b2.faces[:]); b2.to_mesh(lin.data); b2.free()
for cy in (FRONT, REAR): well_part(car, cy, AXLE, .362, .50)
# plates (no number), mirrors, handles, wipers, aerial, exhaust, rear spoiler lamp
yf = surf(car, (0,-3,.515), (0,1,0)).y; yr = surf(car, (0,3,.66), (0,-1,0)).y
rbox((0,yf-.008,.515), (.44,.02,.115), "CarPlate", .004, 1); text("UOR", .085, "CarPlateText", (0,yf-.019,.512))
rbox((0,yr+.006,.66), (.44,.02,.115), "CarPlate", .004, 1); text("UOR", .085, "CarPlateText", (0,yr+.017,.657), math.pi)
rbox((0,yr+.012,.745), (.50,.03,.03), "CarChrome", .01)
rbox((.945,-.545,1.035), (.18,.09,.12), "CarPaint", .045, 4, (0,0,8), both=True); rbox((.946,-.497,1.035), (.145,.006,.092), "CarChrome", .002, 1, (0,0,8), both=True); rbox((.82,-.545,.985), (.16,.05,.03), "CarTrim", .012, both=True)
for y in (.07,.93): x = surf(car, (3,y,.845), (-1,0,0)).x; rbox((x+.014,y,.845), (.028,.17,.026), "CarPaint", .011, 3, both=True); rbox((x+.001,y,.843), (.006,.12,.05), "CarTrim", .002, 1, both=True)
rbox((.30,-.885,.995), (.52,.018,.014), "CarTrim", .005, 1, (0,8,9)); rbox((-.30,-.885,.995), (.52,.018,.014), "CarTrim", .005, 1, (0,-8,-9))
z = surf(car, (0,1.12,3), (0,0,-1)).z; rbox((0,1.12,z+.012), (.035,.13,.06), "CarPaint", .015, 3, (-5,0,0), .5)
sp = [(-.10,-.012),(-.02,.006),(.10,.004),(.155,-.008),(.158,-.022),(.10,-.034),(-.02,-.05)]; vv = []; ff = []; N = 16; P = len(sp)
for i in range(N+1):
    x = (i/N*2-1)*.50; e = 1-abs(i/N*2-1)**6*.45; h = surf(car, (x,1.29,3), (0,0,-1)).z; vv += [(x, 1.30+dy*e, h-max(0,dy)*.32+dz) for dy, dz in sp]
for i in range(N): ff += [(i*P+j, (i+1)*P+j, (i+1)*P+(j+1) % P, i*P+(j+1) % P) for j in range(P)]
ff += [tuple(range(P))[::-1], tuple(range(N*P, N*P+P))]
o = mesh("spoiler", vv, ff, "CarPaint", True); b2 = bmesh.new(); b2.from_mesh(o.data); bmesh.ops.recalc_face_normals(b2, faces=b2.faces); b2.to_mesh(o.data); b2.free(); o.data.set_sharp_from_angle(angle=math.radians(50))
z = surf(car, (0,1.29,3), (0,0,-1)).z; rbox((0,1.456,z-.066), (.34,.012,.012), "CarTail", .003, 1)
rbox((.42,1.80,.225), (.09,.14,.045), "CarChrome", .02, 3)
car = finish("CarBody"); body = car

# ---------- interior ----------
def seat(x, y, w=.50):
    rbox((x,y,.50), (w,.50,.17), "CarSeat", .06, 3, (-6,0,0)); rbox((x,y+.27,.82), (w*.96,.14,.62), "CarSeat", .06, 3, (-14,0,0), .86); rbox((x,y+.375,1.19), (.25,.09,.17), "CarSeat", .04, 3, (-10,0,0))
    for s in (-1,1): rbox((x+s*w*.44,y+.235,.78), (.075,.17,.44), "CarSeat", .035, 2, (-14,0,0)); rbox((x+s*w*.45,y-.01,.545), (.07,.44,.15), "CarSeat", .03, 2, (-6,0,0))
    rbox((x,y+.02,.34), (.38,.38,.20), "CarDash", .01, 1)
n0 = set(bpy.context.collection.objects)
for s in (-1,1): seat(s*.36, .02)
rbox((0,.92,.48), (1.22,.50,.18), "CarSeat", .06, 3, (-6,0,0)); rbox((0,1.21,.80), (1.20,.14,.60), "CarSeat", .06, 3, (-16,0,0), .93)
for x in (-.38,0,.38): rbox((x,1.315,1.135), (.24,.08,.14), "CarSeat", .035, 2, (-12,0,0))
rbox((0,1.47,.93), (1.20,.32,.03), "CarDash", .01, 1)                                       # parcel shelf
rbox((0,-.66,.865), (1.46,.46,.17), "CarDash", .07, 4, (7,0,0)); rbox((0,-.60,.70), (1.44,.26,.26), "CarDash", .05, 3)   # dashboard
rbox((0,-.86,.62), (1.44,.03,.62), "CarDash", .005, 1)                                      # bulkhead
rbox((0,-.455,.90), (.27,.03,.165), "CarGloss", .012, 2, (-10,0,0)); rbox((0,-.473+.036,.90), (.24,.004,.135), "CarScreen", .001, 1, (-10,0,0))
for x in (-.66,.66): lathe_x([(.001,0)]*2, 3, "CarGloss") if False else rbox((x,-.462,.855), (.13,.03,.085), "CarGloss", .02, 2)
rbox((0,-.40,.63), (.24,.26,.30), "CarDash", .04, 2, (24,0,0)); rbox((0,0,.44), (.20,.85,.20), "CarDash", .04, 2); rbox((0,.24,.575), (.18,.34,.09), "CarSeat", .03, 2)
rbox((0,-.17,.62), (.025,.025,.17), "CarChrome", .008, 1, (-12,0,0)); rbox((0,-.155,.715), (.05,.055,.06), "CarDash", .02, 2)
rbox((0,-.05,1.36), (.24,.03,.07), "CarDash", .02, 2, (10,0,0))
for s in (-1,1): rbox((s*.735,-.10,.70), (.07,.62,.07), "CarDash", .03, 2); rbox((s*.735,.85,.70), (.07,.40,.07), "CarDash", .03, 2)
interior = finish("CarInterior", n0)

# ---------- steering wheel (turns round Y through its own origin) and column (origin = wheel hub) ----------
def torus(R, r, m, seg=32, rs=10):
    vv = []; ff = []
    for i in range(seg):
        a = 2*math.pi*i/seg
        for j in range(rs): b = 2*math.pi*j/rs; q = R+r*math.cos(b); vv.append((q*math.cos(a), r*math.sin(b), q*math.sin(a)))
    for i in range(seg):
        for j in range(rs): ff.append((i*rs+j, i*rs+(j+1) % rs, ((i+1) % seg)*rs+(j+1) % rs, ((i+1) % seg)*rs+j))
    return mesh("torus", vv, ff, m, True)
n0 = set(bpy.context.collection.objects); torus(.178, .0145, "CarTrim"); rbox((0,-.015,-.005), (.135,.05,.115), "CarDash", .025, 3)
for s in (-1,1): rbox((s*.115,-.008,.0), (.13,.02,.034), "CarGloss", .008, 2)
rbox((0,-.008,-.115), (.05,.02,.13), "CarGloss", .008, 2); rbox((0,.0105,0), (.03,.004,.03), "CarChrome", .001, 1); steer = finish("CarSteer", n0)
n0 = set(bpy.context.collection.objects); rbox((0,-.12,-.02), (.09,.20,.10), "CarDash", .03, 2)
rbox((0,-.17,.095), (.36,.16,.13), "CarDash", .05, 3); rbox((0,-.092,.092), (.28,.012,.085), "CarGloss", .02, 2)
for s in (-1,1): torus(.034, .003, "CarChrome", 20, 5).location = (s*.075, -.085, .092); rbox((s*.13,-.045,-.0), (.13,.016,.016), "CarTrim", .006, 1)
rbox((0,-.0845,.092), (.055,.002,.045), "CarScreen", .0005, 1); column = finish("CarColumn", n0)

# ---------- wheel: axle along X, outer face at +x ----------
n0 = set(bpy.context.collection.objects); W = .0975
lathe_x([(.205,-W*.9),(.225,-W),(.262,-W-.004),(.288,-W*.95),(.300,-W*.80),(WR,-W*.62),(WR,-.052),(.298,-.050),(.298,-.043),(WR,-.041),(WR,-.004),(.298,-.003),(.298,.003),(WR,.004),(WR,.041),(.298,.043),(.298,.050),(WR,.052),(WR,W*.62),(.300,W*.80),(.288,W*.95),(.262,W+.004),(.225,W),(.205,W*.9)][::-1], 32, "CarTyre")
lathe_x([(.213,W*.93),(.205,W*.96),(.196,W*.80),(.188,W*.3),(.185,-W*.9)][::-1][::-1], 32, "CarRim")
lathe_x([(.213,-W*.9),(.213,W*.93)], 32, "CarRim")
lathe_x([(.135,.028),(.135,.012),(.05,.012)], 28, "CarDisc"); lathe_x([(.05,.028),(.135,.028)][::-1], 28, "CarDisc"); lathe_x([(.186,-.035),(.02,-.035)][::-1], 28, "CarTrim")
def spoke(a, w0, w1):
    """Tapered, dished spoke from hub to rim."""
    vv = []; pr = [(.030,.072,w0),(.085,.080,w0*.85),(.145,.078,w1),(.197,.083,w1*1.15)]
    for r, x, w in pr:
        for dx, dw in ((-.024,.75),(-.004,1),(0,.72),(0,-.72),(-.004,-1),(-.024,-.75)): vv.append(Vector((x+dx, w*dw, r)))
    ff = [(i*6+j, (i+1)*6+j, (i+1)*6+j+1, i*6+j+1) for i in range(3) for j in range(5)]
    R = Matrix.Rotation(a, 3, "X"); o = mesh("spoke", [R @ q for q in vv], ff, "CarRim", True); o.data.set_sharp_from_angle(angle=math.radians(35))
for i in range(5):
    for s in (-1,1): spoke(2*math.pi*i/5+s*.155, .017, .0125)
lathe_x([(.062,.045),(.060,.074),(.045,.082),(.030,.084),(.0,.084)][::-1], 24, "CarRim"); lathe_x([(.026,.084),(.024,.088),(.0,.089)][::-1], 20, "CarGloss")
for i in range(5): a = 2*math.pi*(i+.5)/5; lathe_x([(.007,.075),(.006,.084),(0,.084)][::-1], 6, "CarDisc", (0,.044*math.cos(a),.044*math.sin(a)))
wheel = finish("CarWheel", n0)
def normals_out(o):   # every closed-looking part must face outwards
    b = bmesh.new(); b.from_mesh(o.data); s = sum(1 for f in b.faces if f.normal.dot(f.calc_center_median()-Vector((0,0,0))) < -1e-6); print("inward faces", o.name, s, "of", len(b.faces)); b.free()
normals_out(wheel)

# ================= preview =================
def cam(loc, at, lens=50):
    c = bpy.data.objects.get("cam") or link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))); c.location = loc; c.data.lens = lens; c.rotation_euler = (Vector(at)-Vector(loc)).to_track_quat("-Z", "Y").to_euler(); c.data.clip_start = .02; bpy.context.scene.camera = c
def shot(name): bpy.context.scene.render.filepath = os.path.join(prev, name); bpy.ops.render.render(write_still=True)
def stage():
    sc = bpy.context.scene; sc.render.engine = "BLENDER_EEVEE"; sc.eevee.taa_render_samples = 16; sc.render.resolution_x = 640; sc.render.resolution_y = 400; sc.render.image_settings.file_format = "PNG"
    for m in mats.values(): m.use_backface_culling = True
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; nt = w.node_tree; bg = nt.nodes["Background"]; g = nt.nodes.new("ShaderNodeTexGradient"); tc = nt.nodes.new("ShaderNodeTexCoord"); mp = nt.nodes.new("ShaderNodeMapping"); cr = nt.nodes.new("ShaderNodeValToRGB")
    mp.inputs["Rotation"].default_value = (0, math.radians(90), 0); mp.inputs["Location"].default_value = (.5, 0, 0); mp.inputs["Scale"].default_value = (.5, .5, .5); nt.links.new(tc.outputs["Generated"], mp.inputs[0]); nt.links.new(mp.outputs[0], g.inputs[0]); nt.links.new(g.outputs[0], cr.inputs[0]); nt.links.new(cr.outputs[0], bg.inputs[0])
    e = cr.color_ramp.elements; e[0].position = .49; e[0].color = (.12,.10,.08,1); e[1].position = .52; e[1].color = (.75,.8,.85,1); x = cr.color_ramp.elements.new(.9); x.color = (.25,.42,.7,1)
    s = link(bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))); s.data.energy = 2.6; s.data.angle = .02; s.rotation_euler = (math.radians(50), 0, math.radians(-35))
    mesh("ground", [(-30,-30,0),(30,-30,0),(30,30,0),(-30,30,0)], [(0,1,2,3)], "CarDisc"); sc.view_settings.view_transform = "Standard"
if prev:
    stage(); bus_parts = []
    for y in (FRONT, REAR):
        for s in (1,-1): o = link(bpy.data.objects.new("w", wheel.data)); o.location = (s*TRACK, y, AXLE); o.rotation_euler = (0, 0, 0 if s > 0 else math.pi)
    wheel.location = (0,0,-5)
    HUB = (-.36,-.36,.93)     # driver's right when facing -Y is -x in Blender
    for o in (steer, column): o.location = HUB
    steer.rotation_euler = (math.radians(24), 0, 0)
    cam((3.3,-4.4,1.5), (0,-.1,.62)); shot("car_front.png"); cam((-3.6,4.2,1.7), (0,.1,.65)); shot("car_rear.png"); cam((6.2,.05,.95), (0,.05,.7), 55); shot("car_side.png")
    cam((0,-5.5,1.0), (0,0,.7), 60); shot("car_nose.png"); cam((-.36,.03,1.19), (-.33,-1,1.05), 20); shot("car_driver.png"); cam((2.4,-2.6,3.2), (0,0,.7), 45); shot("car_top.png")
clear()
# ================= BUS (parked prop, dark opaque windows) =================
def B(y, w, zb, top, bulge=(0,)*12):
    p = [(0,zb),(w*.55,zb),(w-.06,zb),(w,zb+.08),(w,.95),(w,1.55),(w-.01,2.15),(w-.03,2.72),(w-.09,top-.13),(w-.24,top-.03),(w*.45,top),(0,top+.01)]
    return [(x, y+b, z) for (x, z), b in zip(p, bulge)]
def bb(k, lean): return [k*min(x,1.2)**2+max(0,z-1.1)*lean for x, z in ((0,0),(.6,0),(1.1,0),(1.2,0),(1.2,.95),(1.2,1.55),(1.2,2.15),(1.2,2.72),(1.1,2.9),(.95,3),(.5,3),(0,3))]
L = 4.6; BF, BR = -2.75, 2.35; BW = 1.2; WRB = .46
rows = [B(-L,BW-.17,.36,2.98,bb(.10,.05)), B(-L+.05,BW-.05,.33,3.02,bb(.07,.05)), B(-L+.30,BW,.32,3.05), B(-L+.75,BW,.32,3.06)]+[B(y,BW,.32,3.06) for y in (-2.4,0,2.4)]+[B(L-.6,BW,.32,3.06), B(L-.22,BW,.32,3.05), B(L-.04,BW-.04,.33,3.02), B(L,BW-.14,.36,2.98)]
base = smooth_shell(rows, [(0,10,2,.5)]); names = ["CarPaint","CarBusBlue","CarBusGlass","CarTrim","CarGloss","CarHeadlight","CarChrome","CarTail","CarAmber","CarReverse"]; idx = {n: i for i, n in enumerate(names)}
bm = half(base); paint([f for f in bm.faces if f.normal.z < -.5], "CarTrim", idx)
allf = lambda: [f for f in bm.faces if f.normal.z > -.5]; front = lambda: [f for f in bm.faces if f.normal.y < -.35]; back = lambda: [f for f in bm.faces if f.normal.y > .35]
paint(region(bm, allf(), v2((-9,.2),(9,.2),(9,1.12),(-9,1.12)), "x"), "CarBusBlue", idx); paint(region(bm, allf(), v2((-9,1.18),(9,1.18),(9,1.24),(-9,1.24)), "x"), "CarBusBlue", idx)
paint(region(bm, allf(), v2((-9,.2),(9,.2),(9,.42),(-9,.42)), "x"), "CarTrim", idx)
def pane(S): paint(rim(bm, S, .022, -.012, "CarTrim", idx), "CarBusGlass", idx)
for i in range(6): y = -3.05+i*1.16; pane(region(bm, side(), rnd([(y,1.42),(y+1.08,1.42),(y+1.08,2.36),(y,2.36)], .09), "x"))
pane(region(bm, side(), rnd([(-4.12,1.42),(-3.13,1.42),(-3.13,2.36),(-4.12,2.36)], .09), "x"))
gap(bm, side(), rnd([(-4.06,.46),(-3.30,.46),(-3.30,1.38),(-4.06,1.38)], .04), "x", .012, "CarTrim", idx)       # door below the first window
pane(region(bm, front(), rnd([(-1.5,1.32),(1.07,1.32),(1.02,2.50),(-1.5,2.50)], .10), "y")); S = region(bm, front(), rnd([(-1.5,2.60),(.72,2.60),(.72,2.86),(-1.5,2.86)], .04), "y"); paint(S, "CarGloss", idx)
pane(region(bm, back(), rnd([(-1.5,1.50),(.92,1.50),(.90,2.40),(-1.5,2.40)], .10), "y"))
S = region(bm, front(), rnd([(.62,.72),(1.12,.72),(1.12,.95),(.62,.95)], .06), "y"); S = rim(bm, S, .012, -.012, "CarChrome", idx); paint(S, "CarGloss", idx)
for x in (.76,.96): T = region(bm, [f for f in front() if f.material_index == idx["CarGloss"] and C(f).z < 1.2], ring(x,.835,.082), "y"); paint(rim(bm, T, .008, 0, "CarChrome", idx), "CarHeadlight", idx)
S = region(bm, front(), rnd([(-1.5,.66),(.48,.66),(.48,.98),(-1.5,.98)], .04), "y"); paint(rim(bm, S, .012, -.02, "CarChrome", idx), "CarGloss", idx)
for k in range(4): paint(region(bm, [f for f in front() if f.material_index == idx["CarGloss"] and C(f).x < .5 and C(f).z < 1.2], v2((-1,.72+k*.06),(.6,.72+k*.06),(.6,.735+k*.06),(-1,.735+k*.06)), "y"), "CarChrome", idx)
for z0, z1, m in ((.75,.93,"CarTail"),(.93,1.03,"CarAmber"),(.66,.75,"CarReverse")): paint(region(bm, back(), v2((.86,z0),(1.04,z0),(1.04,z1),(.86,z1)), "y"), m, idx)
for cy in (BF, BR): wheel_well(bm, cy, WRB, .56, idx, .5)
bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(2), use_dissolve_boundaries=False, verts=bm.verts[:], edges=bm.edges[:], delimit={"MATERIAL"}); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
bus = whole(bm, "CarBus", names, base); bpy.data.objects.remove(base)
for cy in (BF, BR): well_part(bus, cy, WRB, .56, .70)
for cy in (BF, BR):
    for s in (1,-1):
        X = lambda p: [(r, s*x) for r, x in p][::s]
        lathe_x(X([(.27,1.13),(.40,1.15),(.445,1.14),(WRB,1.10),(WRB,.90),(.43,.86),(.2,.86)][::-1]), 28, "CarTyre", (0,cy,WRB)); lathe_x(X([(.28,1.13),(.265,1.12),(.25,1.05),(.17,1.07),(.13,1.13),(.11,1.16),(0,1.165)][::-1]), 28, "CarRim", (0,cy,WRB))
def on(z, sign): return surf(bus, (.02,sign*9,z), (0,-sign,0)).y
rbox((0,on(.55,-1)-.01,.56), (.5,.02,.13), "CarPlate", .004, 1); text("UOR", .1, "CarPlateText", (0,on(.55,-1)-.021,.557)); rbox((0,on(.62,1)+.01,.62), (.5,.02,.13), "CarPlate", .004, 1); text("UOR", .1, "CarPlateText", (0,on(.62,1)+.021,.617), math.pi)
text("UNIVERSITY OF RASUL", .125, "CarPlate", (0,on(2.73,-1)-.012,2.73), 0, .012)
for s in (1,-1): text("UNIVERSITY OF RASUL", .30, "CarBusBlue", (s*(BW-.026),.45,2.60), s*math.pi/2, .008)
rbox((1.36,-4.52,2.12), (.20,.09,.42), "CarTrim", .04, 3, both=True); rbox((1.22,-4.42,2.36), (.26,.04,.04), "CarTrim", .012, 1, both=True)
for s in (-1,1): rbox((s*.45,on(1.34,-1)-.03,1.42), (.75,.025,.03), "CarTrim", .008, 1, (0,-8*s,0))
rbox((0,1.6,3.10), (1.5,1.7,.20), "CarPaint", .08, 3)
bus = finish("CarBus")
if prev:
    bpy.data.worlds.remove(bpy.context.scene.world); stage(); cam((7.0,-9.0,2.4), (0,-.1,1.4), 45); shot("bus_front.png"); cam((-6.5,9.0,3.2), (0,.1,1.4), 45); shot("bus_rear.png")
