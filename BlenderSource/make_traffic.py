# Builds the other road users: a small boxy hatchback, a three-wheeled rickshaw, a motorbike with its rider, and a seated driver.
# blender --background --factory-startup --python make_traffic.py -- <Assets/Models folder> [preview folder] [only: small|rickshaw|bike|driver]
# The cutting and export tools are the ones in make_car.py. Front is Blender -Y, which becomes +Z in Unity.
import os
src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_car.py"), encoding="utf-8").read(); exec(src[:src.index("# ================= CAR =")])
only = args[2] if len(args) > 2 else None
LOOK.update({"TrafficGreen":(.02,.20,.07,.2,0),"TrafficCanvas":(.03,.035,.03,.8,0),"TrafficCream":(.75,.68,.45,.4,0),"TrafficShirt":(.45,.55,.68,.85,0),"TrafficTrouser":(.10,.10,.12,.9,0),"TrafficSkin":(.36,.20,.12,.6,0),"TrafficHair":(.012,.010,.009,.6,0),
 "TrafficHelmet":(.55,.02,.02,.1,0),"TrafficShoe":(.02,.015,.012,.5,0),"TrafficEngine":(.35,.35,.36,.4,1)})
def want(n): return not only or only == n
def tube(pts, r, m, seg=8, cap=True):
    """Round bar through the points."""
    pts = [Vector(p) for p in pts]; rs = r if isinstance(r, (list, tuple)) else [r]*len(pts); v = []; f = []; up = None
    for i, p in enumerate(pts):
        d = (pts[min(i+1, len(pts)-1)]-pts[max(i-1, 0)]).normalized(); a = up if up else (Vector((0,0,1)) if abs(d.z) < .9 else Vector((0,1,0))); s = d.cross(a).normalized(); up = s.cross(d).normalized()
        v += [p+(s*math.cos(2*math.pi*k/seg)+up*math.sin(2*math.pi*k/seg))*rs[i] for k in range(seg)]
    for i in range(len(pts)-1): f += [(i*seg+k, i*seg+(k+1) % seg, (i+1)*seg+(k+1) % seg, (i+1)*seg+k) for k in range(seg)]
    if cap: f += [tuple(range(seg))[::-1], tuple(range((len(pts)-1)*seg, len(pts)*seg))]
    o = mesh("tube", v, f, m, True); o.data.set_sharp_from_angle(angle=math.radians(50)); return fix(o)
def fix(o): b = bmesh.new(); b.from_mesh(o.data); bmesh.ops.recalc_face_normals(b, faces=b.faces); b.to_mesh(o.data); b.free(); return o
def bend(pts, n=5):
    """Smooth curve through the points."""
    p = [Vector(q) for q in pts]; o = []
    for i in range(len(p)-1):
        a, b, c, d = p[max(i-1,0)], p[i], p[i+1], p[min(i+2,len(p)-1)]
        for j in range(n): t = j/n; o.append(.5*(2*b+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(3*b-a-3*c+d)*t**3))
    return o+[p[-1]]
def blob(c, r, m, seg=14, rot=(0,0,0)):
    b = bmesh.new(); bmesh.ops.create_uvsphere(b, u_segments=seg, v_segments=max(6, seg//2+2), radius=1)
    from mathutils import Euler
    b.transform(Matrix.Translation(c) @ Euler([math.radians(a) for a in rot]).to_matrix().to_4x4() @ Matrix.Diagonal((*r, 1))); me = bpy.data.meshes.new("blob"); b.to_mesh(me); b.free(); me.materials.append(mat(m))
    for p in me.polygons: p.use_smooth = True
    return link(bpy.data.objects.new("blob", me))
def melt(obs, m, voxel, tris):
    """Fuse overlapping parts into one soft body."""
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    if len(obs) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    r = o.modifiers.new("r", "REMESH"); r.mode = "VOXEL"; r.voxel_size = voxel; s = o.modifiers.new("s", "SMOOTH"); s.iterations = 5; s.factor = .5; bpy.ops.object.modifier_apply(modifier="r"); bpy.ops.object.modifier_apply(modifier="s")
    o.data.calc_loop_triangles(); n = len(o.data.loop_triangles); d = o.modifiers.new("d", "DECIMATE"); d.ratio = min(1, tris/n); bpy.ops.object.modifier_apply(modifier="d")
    o.data.materials.clear(); o.data.materials.append(mat(m))
    for p in o.data.polygons: p.use_smooth = True; p.material_index = 0
    return o
def wheel_x(name, r, w, rim, tread=24, hub=.05):
    """Plain solid wheel round X with its middle at the origin."""
    h = w/2; lathe_x([(rim,-h*.85),(r-.03,-h),(r-.006,-h*.75),(r,-h*.35),(r,h*.35),(r-.006,h*.75),(r-.03,h),(rim,h*.85)][::-1], tread, "CarTyre")
# ---------- preview ----------
def preview(shots, scale=1):
    if not prev: return
    s = bpy.context.scene; s.render.engine = "BLENDER_WORKBENCH" if False else "BLENDER_EEVEE"; s.eevee.taa_render_samples = 8; s.render.resolution_x = 640; s.render.resolution_y = 400
    for m in mats.values(): m.use_backface_culling = True
    w = bpy.data.worlds.get("w") or bpy.data.worlds.new("w"); s.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.55,.62,.70,1); s.view_settings.view_transform = "Standard"
    l = link(bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))); l.data.energy = 2.4; l.rotation_euler = (math.radians(48), 0, math.radians(-35)); mesh("ground", [(-20,-20,0),(20,-20,0),(20,20,0),(-20,20,0)], [(0,1,2,3)], "CarDisc")
    c = link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))); s.camera = c
    for n, loc, at, lens in shots: c.location = loc; c.data.lens = lens; c.rotation_euler = (Vector(at)-Vector(loc)).to_track_quat("-Z", "Y").to_euler(); s.render.filepath = os.path.join(prev, n+".png"); bpy.ops.render.render(write_still=True)
v2 = lambda *p: [Vector(q) for q in p]; C = lambda f: f.calc_center_median()

# ================= SMALL HATCHBACK: 3.45 m long, tall and upright =================
def small():
    global bm, idx
    F, R, A, WR = -1.13, 1.20, .275, .275; Z = (0,)*12; bow = lambda k: [k*x*x for x in (0,.55,.9,1,1,1,1,.95,.8,.66,.3,0)]
    def H(y, w, zb, sh, hc, back=Z):
        p = [(0,zb),(w*.6,zb),(w-.08,zb+.005),(w-.012,zb+.13),(w+.002,zb+(sh-zb)*.52),(w,sh-.13),(w-.022,sh-.035),(w-.065,sh+.006),(w-.12,sh+(hc-sh)*.4),(w-.19,sh+(hc-sh)*.66),(.28,sh+(hc-sh)*.94),(0,hc)]
        return [(x, y+b, z) for (x, z), b in zip(p, back)]
    def K(yl, y8, y9, y11, w, belt, roof, re, zb=.19): return [(0,yl,zb),(w*.6,yl,zb),(w-.08,yl,zb+.005),(w-.012,yl,zb+.13),(w+.002,yl,.53),(w,yl,belt-.17),(w-.022,yl,belt-.045),(w-.055,yl,belt),((w-.055)*.42+re*.58,y8,belt+(roof-.07-belt)*.6),(re,y9,roof-.065),(re*.62,(y9+2*y11)/3,roof-.010),(0,y11,roof)]
    w = .745
    rows = [H(-1.70,.60,.25,.655,.70,bow(.13)), H(-1.665,.69,.21,.72,.765,bow(.10)), H(-1.54,.73,.19,.79,.84,bow(.04)), H(-1.32,w,.19,.855,.905), H(-1.08,w,.19,.895,.945), H(-.86,w,.19,.925,.975,(0,)*9+(-.03,-.10,-.12)),
      K(-.48,-.44,-.30,-.40,w,.95,1.485,.575), K(-.05,-.05,0,-.02,w,.955,1.53,.595), K(.45,.45,.45,.45,w,.96,1.535,.60), K(.92,.92,.90,.92,w,.965,1.525,.595), K(1.36,1.38,1.36,1.42,w,.975,1.49,.575),
      H(1.60,.735,.20,.985,1.0,(0,)*9+(0,.01,.015)), H(1.68,.71,.23,.95,.97,[-b for b in bow(.05)]), H(1.725,.655,.28,.91,.93,[-b for b in bow(.09)])]
    base = smooth_shell(rows, [(5,11,9,.5),(1,12,6,.5),(0,13,2,.4),(10,12,9,.4)])
    for v in base.data.vertices:
        for cy in (F, R):
            d = math.hypot(v.co.y-cy, v.co.z-A)
            if d < .48 and abs(v.co.x) > .55 and v.co.z < .75: v.co.x += math.copysign(.014*math.cos(max(0, d-.33)/.15*math.pi/2)**2, v.co.x)
    base.data.update(); names = ["CarPaint","CarGlass","CarTrim","CarGloss","CarHeadlight","CarChrome","CarTail","CarAmber","CarReverse"]; idx = {n: i for i, n in enumerate(names)}; bm = half(base)
    paint([f for f in bm.faces if f.normal.z < -.55 and C(f).z < .3], "CarTrim", idx)
    side = lambda: [f for f in bm.faces if f.normal.x > .35]; front = lambda: [f for f in bm.faces if C(f).y < -1.15 and f.normal.y < -.02]; back = lambda: [f for f in bm.faces if C(f).y > 1.2 and f.normal.y > .02]; of = lambda m: [f for f in bm.faces if f.material_index == idx[m]]
    paint(region(bm, side(), v2((-1.0,.1),(1.0,.1),(1.0,.27),(-1.0,.27)), "x"), "CarTrim", idx)
    gap(bm, side(), rnd([(-.74,.30),(.14,.30),(.15,.965),(-.76,.965)], .05), "x", .008, "CarTrim", idx); gap(bm, side(), rnd([(.15,.30),(.74,.30),(.90,.60),(.95,.97),(.155,.97)], .05), "x", .008, "CarTrim", idx)
    paint(region(bm, side(), rnd([(-.72,.50),(.72,.50),(.76,.545),(-.72,.545)], .01), "x"), "CarTrim", idx)     # rubbing strip
    gap(bm, [f for f in bm.faces if f.normal.z > .3 and C(f).y < -.8], rnd([(-.5,-1.57),(.46,-1.545),(.60,-1.35),(.635,-1.05),(.635,-.90),(-.5,-.90)], .07), "z", .008, "CarTrim", idx)
    gap(bm, back(), rnd([(-.5,.52),(.50,.52),(.545,.72),(.56,1.42),(-.5,1.42)], .06), "y", .008, "CarTrim", idx)
    def window(S, w=.008, d=-.006): paint(rim(bm, S, w, d, "CarTrim", idx), "CarGlass", idx)
    for p in ([(-.63,.995),(.12,.995),(.12,1.415),(-.14,1.425),(-.36,1.385)], [(.18,.995),(.86,1.0),(.86,1.415),(.18,1.42)], [(.93,1.005),(1.33,1.02),(1.27,1.36),(.93,1.405)]):
        S = region(bm, [f for f in side() if C(f).z > .9], rnd(p, .045), "x"); paint(S, "CarGloss", idx); S = region(bm, S, shrink(rnd(p, .045), .014), "x"); window(S)
    fs = [f for f in bm.faces if f.normal.y < -.25 and C(f).z > .95 and -1.05 < C(f).y < -.1]
    S = region(bm, fs, rnd([(-.9,.965),(.615,.955),(.53,1.435),(-.9,1.475)], .05), "y"); paint(S, "CarGloss", idx); window(region(bm, S, rnd([(-.9,.99),(.585,.98),(.505,1.415),(-.9,1.452)], .05), "y"))
    S = region(bm, [f for f in back() if C(f).z > .98], rnd([(-.9,1.04),(.55,1.04),(.50,1.38),(-.9,1.40)], .06), "y"); paint(S, "CarGloss", idx); window(region(bm, S, rnd([(-.9,1.06),(.53,1.06),(.48,1.362),(-.9,1.38)], .05), "y"))
    # round-cornered lamps, one projector each, amber corner
    S = region(bm, front(), rnd([(.40,.61),(.70,.60),(.72,.77),(.62,.80),(.42,.745)], .045), "y"); S = rim(bm, S, .006, -.008, "CarTrim", idx); paint(S, "CarChrome", idx)
    paint(rim(bm, region(bm, S, ring(.525,.688,.058), "y"), .006, 0, "CarGloss", idx), "CarHeadlight", idx); paint(region(bm, [f for f in of("CarChrome") if C(f).y < -1.2], v2((.625,.5),(.8,.5),(.8,.9),(.625,.9)), "y"), "CarAmber", idx)
    S = region(bm, front(), rnd([(-.5,.625),(.36,.625),(.37,.72),(-.5,.725)], .02), "y"); paint(rim(bm, S, .010, -.012, "CarChrome", idx), "CarGloss", idx)
    for z in (.652,.682): paint(region(bm, [f for f in of("CarGloss") if C(f).y < -1.2 and C(f).z < .8 and C(f).x < .4], v2((-.6,z),(.6,z),(.6,z+.008),(-.6,z+.008)), "y"), "CarChrome", idx)
    S = region(bm, front(), rnd([(-.6,.30),(.42,.30),(.46,.35),(.42,.43),(-.6,.43)], .03), "y"); paint(rim(bm, S, .012, -.02, "CarTrim", idx), "CarGloss", idx)
    paint(region(bm, front(), v2((-.6,.1),(.8,.1),(.8,.275),(-.6,.275)), "y"), "CarTrim", idx); paint(region(bm, back(), v2((-.6,.1),(.8,.1),(.8,.33),(-.6,.33)), "y"), "CarTrim", idx)
    # tall lamps beside the tailgate
    S = region(bm, region(bm, back(), v2((1.50,.4),(2.2,.4),(2.2,1.3),(1.50,1.3)), "x"), rnd([(.585,.66),(.70,.66),(.73,.98),(.60,.98)], .02), "y"); S = rim(bm, S, .005, -.004, "CarTrim", idx); paint(S, "CarTail", idx)
    paint(region(bm, S, v2((.5,.76),(.9,.76),(.9,.82),(.5,.82)), "y"), "CarAmber", idx); paint(region(bm, of("CarTail"), v2((.5,.5),(.9,.5),(.9,.72),(.5,.72)), "y"), "CarReverse", idx)
    for cy in (F, R): wheel_well(bm, cy, A, .328, idx, .5)
    bm.normal_update(); tree = BVHTree.FromPolygons([q.co for q in base.data.vertices], [p.vertices for p in base.data.polygons]); keep = [f for f in bm.faces if f.material_index != idx["CarGlass"] and -.88 < C(f).y < 1.62 and not (C(f).y < -.75 and f.normal.z > .5 and C(f).z < 1)]
    polys = [[q.co-tree.find_nearest(q.co)[1]*.024 for q in f.verts] for f in keep]
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(2.8), use_dissolve_boundaries=False, verts=bm.verts[:], edges=bm.edges[:], delimit={"MATERIAL"}); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    car = whole(bm, "TrafficSmall", names, base); bpy.data.objects.remove(base); v, f = [], []
    for p in polys:
        for s in (1, -1): b = len(v); v.extend((q.x*s, q.y, q.z) for q in (p if s < 0 else p[::-1])); f.append(tuple(range(b, b+len(p))))
    lin = mesh("lining", v, f, "CarLining"); b2 = bmesh.new(); b2.from_mesh(lin.data); bmesh.ops.remove_doubles(b2, verts=b2.verts, dist=.0006); bmesh.ops.dissolve_limit(b2, angle_limit=math.radians(8), use_dissolve_boundaries=False, verts=b2.verts[:], edges=b2.edges[:]); bmesh.ops.triangulate(b2, faces=b2.faces[:]); b2.to_mesh(lin.data); b2.free()
    for cy in (F, R): well_part(car, cy, A, .328, .44)
    hit = lambda o, d: surf(car, o, d)
    yf = hit((0,-3,.515), (0,1,0)).y; yr = hit((0,3,.60), (0,-1,0)).y
    rbox((0,yf-.008,.53), (.42,.02,.11), "CarPlate", .004, 1); text("UOR", .08, "CarPlateText", (0,yf-.019,.527)); rbox((0,yr+.006,.62), (.42,.02,.11), "CarPlate", .004, 1); text("UOR", .08, "CarPlateText", (0,yr+.017,.617), math.pi)
    rbox((.83,-.60,1.03), (.15,.085,.115), "CarPaint", .04, 3, (0,0,8), both=True); rbox((.832,-.556,1.03), (.12,.006,.09), "CarChrome", .002, 1, (0,0,8), both=True); rbox((.725,-.60,.985), (.14,.045,.028), "CarTrim", .01, both=True)
    for y in (.03,.80): x = hit((3,y,.85), (-1,0,0)).x; rbox((x+.013,y,.85), (.026,.15,.024), "CarTrim", .01, 2, both=True)
    for s in (1,-1): rbox((.25*s,-.90,1.005), (.44,.016,.013), "CarTrim", .005, 1, (0,8*s,9*s))
    z = hit((0,-.05,3), (0,0,-1)).z; tube([(.45,-.20,z-.02),(.45,-.02,z+.30)], [.006,.003], "CarTrim", 6)
    finish("TrafficSmall"); wm = None
    if prev:
        for cy in (F, R):
            for s in (1,-1): wheel_x("w", A, .15, .18); bpy.context.view_layer.objects.active.location = (0,0,0); o = [q for q in bpy.context.collection.objects if q.name.startswith("lathe")][-1]; o.location = (s*.66, cy, A)
        preview([("small_front",(3.0,-4.0,1.5),(0,-.1,.7),50),("small_rear",(-3.2,3.9,1.7),(0,.1,.7),50),("small_side",(5.6,.05,1),(0,.05,.75),55)])
    clear()
if want("small"): small()

# ================= PEOPLE: built from soft overlapping parts =================
def limb(a, b, c, r0, r1, r2, m): return tube(bend([a, b, c], 4), [r0+(r1-r0)*i/4 if i < 4 else r1+(r2-r1)*(i-4)/4 for i in range(9)], m, 10)
def person(hip, chest, head, hands, feet, knees, elbows, helmet):
    """Seated figure; left and right are mirror images."""
    hip, chest, head = Vector(hip), Vector(chest), Vector(head); P = lambda p, s: (p[0]*s, p[1], p[2]); sh = chest+Vector((0,0,.10))
    parts = [tube(bend([hip+Vector((0,.02,-.05)), hip+(chest-hip)*.5, chest+Vector((0,0,.06)), chest+Vector((0,-.01,.17))], 4), [.145,.15,.15,.145,.14,.14,.145,.155,.16,.158,.15,.13,.07], "TrafficShirt", 14), blob(chest+Vector((0,0,.03)), (.195,.115,.16), "TrafficShirt"), blob(hip, (.175,.155,.12), "TrafficShirt")]
    for s in (1,-1): parts.append(limb((s*.185, sh.y, sh.z), P(elbows, s), [P(elbows, s)[i]*.25+P(hands, s)[i]*.75 for i in range(3)], .062, .050, .040, "TrafficShirt"))
    melt(parts, "TrafficShirt", .016, 1500)
    melt([limb((s*.09, hip.y, hip.z-.02), P(knees, s), (feet[0]*s, feet[1]+.02, feet[2]+.08), .088, .066, .050, "TrafficTrouser") for s in (1,-1)], "TrafficTrouser", .016, 1000)
    for s in (1,-1):
        e, h = Vector(P(elbows, s)), Vector(P(hands, s)); d = (h-e).normalized(); tube([e+(h-e)*.70, h-d*.05], [.032,.027], "TrafficSkin"); blob(h-d*.01, (.036,.05,.032), "TrafficSkin", 10); rbox((feet[0]*s, feet[1]-.05, feet[2]+.03), (.09,.26,.085), "TrafficShoe", .035, 3)
    tube([chest+Vector((0,-.01,.14)), head-Vector((0,0,.09))], [.055,.05], "TrafficSkin", 10)
    if helmet:
        melt([blob(head+Vector((0,.01,.02)), (.135,.155,.145), "TrafficHelmet", 20), blob(head+Vector((0,-.05,-.075)), (.105,.11,.065), "TrafficHelmet", 16)], "TrafficHelmet", .012, 900); blob(head+Vector((0,-.045,.025)), (.118,.118,.062), "CarGloss", 16)
    else:
        melt([blob(head, (.077,.095,.105), "TrafficSkin", 16), blob(head+Vector((0,-.03,-.065)), (.052,.06,.05), "TrafficSkin"), blob(head+Vector((0,-.098,-.02)), (.014,.02,.022), "TrafficSkin", 8)]+[blob(head+Vector((s*.08,.0,-.01)), (.012,.02,.03), "TrafficSkin", 8) for s in (1,-1)], "TrafficSkin", .010, 700)
        melt([blob(head+Vector((0,.022,.035)), (.086,.098,.092), "TrafficHair", 16)], "TrafficHair", .012, 300)
def driver():
    # origin = middle of the seat cushion on the car floor line; the hands reach a wheel 0.39 m ahead
    person((0,.09,.62), (0,.15,.98), (0,.09,1.25), (.155,-.31,.98), (.10,-.62,.28), (.13,-.38,.66), (.27,.0,.84), False); finish("TrafficDriver")
    preview([("driver",(1.6,-1.8,1.4),(0,-.1,.8),50)]); clear()
if want("driver"): driver()

# ================= MOTORBIKE =================
def bike():
    F, R, A = -.62, .62, .29
    n0 = set(); lathe_x([(.235,-.026),(.262,-.034),(.284,-.022),(.29,0),(.284,.022),(.262,.034),(.235,.026)][::-1], 28, "CarTyre"); lathe_x([(.236,-.022),(.236,.022),(.226,.018),(.226,-.018),(.236,-.022)][::-1], 28, "CarChrome")
    lathe_x([(0,-.05),(.022,-.05),(.022,-.03),(.055,-.03),(.055,.03),(.022,.03),(.022,.05),(0,.05)][::-1], 14, "TrafficEngine")
    for i in range(18): a = 2*math.pi*i/18; b = a+(.35 if i % 2 else -.35); s = .022*(1 if i % 4 < 2 else -1); tube([(s, .05*math.cos(a), .05*math.sin(a)), (0, .228*math.cos(b), .228*math.sin(b))], .0022, "CarChrome", 3, False)
    finish("TrafficBikeWheel"); clear()
    # tank, seat, side panels
    melt([blob((0,-.17,.80), (.125,.24,.105), "CarPaint", 20, (8,0,0)), blob((0,-.04,.775), (.095,.16,.085), "CarPaint", 16)], "CarPaint", .014, 1400); lathe = blob((0,-.22,.905), (.032,.032,.012), "CarChrome", 12)
    o = rbox((0,.34,.79), (.235,.66,.085), "CarSeat", .038, 4, (3,0,0)); rbox((.095,.27,.665), (.045,.27,.17), "CarPaint", .02, 3, (0,-6,0), both=True)
    tube([(0,.62,.755),(0,.74,.775)], .008, "CarChrome", 6)
    for s in (1,-1): tube(bend([(s*.12,.45,.745),(s*.12,.68,.765),(s*.06,.76,.78),(0,.77,.78)], 4), .009, "CarChrome", 6)
    # frame, fork, bars
    for s in (1,-1):
        tube([(s*.055,F,A),(s*.055,-.40,.80),(s*.05,-.375,.875)], [.020,.017,.017], "CarChrome", 10); tube([(s*.10,R,A),(s*.10,.10,.40)], .014, "CarTrim", 8); tube([(s*.115,R-.01,A+.02),(s*.115,.50,.70)], [.022,.020], "CarChrome", 10)
        for k in range(6): lathe_x([(.030,-.004),(.030,.004)], 8, "CarTrim") if False else blob((s*.115, R-.03-.075*(k+1)/6*1.3, A+.10+.045*k), (.029,.029,.008), "CarTrim", 8, (18,0,0))
        tube(bend([(0,-.385,.92),(s*.12,-.385,.95),(s*.20,-.33,1.0),(s*.34,-.24,.985)], 4), .011, "CarChrome", 8); tube([(s*.25,-.292,.995),(s*.355,-.232,.984)], .017, "CarTrim", 8); tube([(s*.24,-.33,1.0),(s*.35,-.29,.985)], .005, "CarChrome", 5)
        tube([(s*.23,-.32,1.0),(s*.27,-.33,1.14)], .005, "CarChrome", 5); blob((s*.285,-.325,1.17), (.055,.012,.036), "CarTrim", 12); blob((s*.285,-.316,1.17), (.047,.008,.030), "CarChrome", 12)
        for y, z in ((-.42,.83),(.70,.665)): tube([(s*.04,y,z),(s*.13,y,z)], .007, "CarChrome", 5); blob((s*.155,y,z), (.030,.026,.026), "CarAmber", 10)
        tube([(s*.06,.12,.335),(s*.23,.10,.335)], .012, "CarTrim", 6); tube([(s*.10,.42,.36),(s*.21,.42,.375)], .011, "CarTrim", 6)
    tube([(0,-.385,.80),(0,-.26,.42),(0,.10,.36)], .021, "CarTrim", 10); tube([(0,-.36,.79),(0,.12,.70),(0,.60,.70)], .019, "CarTrim", 10); tube([(0,.12,.70),(0,.12,.36)], .017, "CarTrim", 8)
    # engine lying low, fins, exhaust, chain cover
    rbox((0,.01,.375), (.20,.27,.19), "TrafficEngine", .05, 3); tube([(0,-.10,.40),(0,-.27,.44)], .060, "TrafficEngine", 14)
    for k in range(6): tube([(0,-.13-.024*k,.406+.0055*k),(0,-.140-.024*k,.408+.0055*k)], .078, "TrafficEngine", 14)
    lathe_x([(0,.125),(.062,.125),(.072,.105),(.072,.09)][::-1], 16, "CarChrome", (0,.05,.375)); tube(bend([(-.03,-.29,.44),(-.08,-.33,.33),(-.115,-.18,.245),(-.12,.12,.245)], 4), .016, "CarChrome", 8); tube([(-.125,.10,.25),(-.13,.22,.262),(-.14,.72,.35),(-.14,.75,.355)], [.02,.034,.036,.022], "CarChrome", 12)
    rbox((.115,.36,.325), (.022,.56,.10), "CarPaint", .010, 2, (-3,0,0))
    def guard(cy, a0, a1, m, w=.055, r=.318):
        v = []; f = []; n = 14
        for i in range(n+1):
            a = math.radians(a0+(a1-a0)*i/n)
            for x, d in ((-w,-.022),(-w*.7,0),(0,.007),(w*.7,0),(w,-.022)): v.append((x, cy+(r+d)*math.cos(a), A+(r+d)*math.sin(a)))
        for i in range(n): f += [(i*5+j, i*5+j+1, i*5+j+6, i*5+j+5) for j in range(4)]
        f += [q[::-1] for q in f]; mesh("guard", v, f, m, False)
    guard(F, 35, 165, "CarPaint"); guard(R, -8, 150, "CarPaint", .062, .325)
    # lamp, clock, tail lamp, plates
    rbox((0,-.475,.855), (.155,.13,.15), "CarPaint", .055, 4); b = blob((0,-.537,.855), (.062,.018,.060), "CarHeadlight", 16); rbox((0,-.41,.955), (.15,.06,.055), "CarTrim", .02, 2, (30,0,0)); rbox((0,.745,.70), (.11,.06,.06), "CarTail", .018, 2)
    rbox((0,-.60,.66), (.02,.02,.02), "CarTrim", .004, 1); rbox((0,.80,.60), (.17,.008,.12), "CarPlate", .003, 1, (-12,0,0)); text("UOR", .06, "CarPlateText", (0,.807,.598), math.pi)
    finish("TrafficBike"); bikeob = bpy.context.view_layer.objects.active; bikeob.hide_render = False
    n0 = set(bpy.context.collection.objects); person((0,.27,.87), (0,.16,1.21), (0,.085,1.50), (.30,-.255,1.015), (.185,.08,.325), (.20,-.13,.74), (.31,.02,1.06), True); finish("TrafficRider", n0)
    if prev:
        for y in (F, R): lathe_x([(.226,-.026),(.262,-.034),(.29,0),(.262,.034),(.226,.026)][::-1], 28, "CarTyre", (0,y,A))
        preview([("bike_side",(3.0,-.3,1.1),(0,0,.75),50),("bike_front",(1.7,-2.4,1.4),(0,0,.8),50),("bike_rear",(-1.6,2.5,1.5),(0,0,.8),50)])
    clear()
if want("bike"): bike()

# ================= RICKSHAW: one wheel in front, two behind =================
def thin(bm): bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(3), use_dissolve_boundaries=False, verts=bm.verts[:], edges=bm.edges[:], delimit={"MATERIAL"}); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
def rickshaw():
    F, R, A = -.98, .82, .225
    def S(y, w, z0, z1, top):    # half section of the tub: narrow floor, straight side, rounded top edge
        return [(0,y,z0),(w*.5,y,z0),(w*.85,y,z0+.01),(w,y,z0+.09),(w,y,(z0+z1)/2),(w*.99,y,z1-.10),(w*.95,y,z1-.02),(w*.85,y,z1),(w*.6,y,z1+top*.5),(0,y,z1+top)]
    names = ["TrafficGreen","CarTrim","TrafficCream","CarHeadlight","CarTail","CarAmber","CarChrome"]; idx = {n: i for i, n in enumerate(names)}
    # nose: from the lamp up to the windscreen
    base = smooth_shell([S(-1.14,.12,.42,.62,.02), S(-1.10,.20,.38,.74,.03), S(-.98,.32,.36,.88,.03), S(-.80,.46,.34,.98,.02), S(-.66,.56,.33,1.01,.01), S(-.60,.575,.33,1.0,.0)], [(0,5,6,.4)])
    bm = half(base); sd = lambda: [f for f in bm.faces if f.normal.x > .2]
    paint(region(bm, sd(), v2((-1.3,.60),(-.5,.66),(-.5,.72),(-1.3,.66)), "x"), "TrafficCream", idx); S1 = region(bm, [f for f in bm.faces if f.normal.y < -.1], ring(0,.665,.085,20), "y"); paint(rim(bm, S1, .012, .012, "CarChrome", idx), "CarHeadlight", idx)
    paint(region(bm, [f for f in bm.faces if f.normal.y < -.1], ring(.33,.80,.038,12), "y"), "CarAmber", idx)
    thin(bm); whole(bm, "nose", names, base); bpy.data.objects.remove(base)
    # rear body over the back wheels
    base = smooth_shell([S(.30,.60,.34,.80,.0), S(.36,.635,.33,.82,.0), S(.60,.645,.33,.84,.0), S(1.10,.645,.33,.86,.0), S(1.30,.63,.36,.86,.0), S(1.38,.60,.42,.83,.0)], [(0,5,6,.5),(0,5,2,.4)])
    bm = half(base); sd = lambda: [f for f in bm.faces if f.normal.x > .3]
    paint(region(bm, sd(), v2((0,.68),(1.6,.68),(1.6,.74),(0,.74)), "x"), "TrafficCream", idx); bk = [f for f in bm.faces if f.normal.y > .3 and C(f).y > 1.2]
    paint(region(bm, bk, rnd([(.44,.60),(.55,.60),(.55,.76),(.44,.76)], .02), "y"), "CarTail", idx); wheel_well(bm, R, A+.03, .275, idx, .4)
    thin(bm); o = whole(bm, "rear", names, base); bpy.data.objects.remove(base); well_part(o, R, A+.03, .275, .40, .60)
    # floor, benches, bulkhead
    rbox((0,-.16,.355), (1.12,1.0,.05), "CarTrim", .01, 1); rbox((0,-.10,.52), (.62,.36,.30), "TrafficGreen", .03, 2); rbox((0,-.10,.705), (.66,.40,.09), "CarSeat", .035, 3); rbox((0,.115,.90), (.62,.06,.32), "CarSeat", .025, 2, (-8,0,0))
    rbox((0,.80,.90), (1.14,.52,.12), "CarSeat", .045, 3, (-3,0,0)); rbox((0,1.10,1.18), (1.12,.10,.52), "CarSeat", .04, 3, (-9,0,0)); rbox((0,-.60,.68), (1.12,.05,.62), "CarTrim", .01, 1)
    # hood: ribs and canvas in one arched shell, back panel with a small window
    def arch(y, w, z, lift, n=12): return [Vector((w*math.copysign(min(1, abs(math.cos(a))**.45), math.cos(a)), y, z+lift*math.sin(a)**.55)) for a in [math.pi*i/n for i in range(n+1)]]
    R0 = [arch(-.66,.585,1.46,.20), arch(-.55,.605,1.46,.235), arch(0,.63,1.45,.27), arch(.6,.64,1.44,.27), arch(1.18,.635,1.42,.24), arch(1.30,.61,1.40,.19)]; n = 13; v = [p for r in R0 for p in r]+[p-Vector((0,0,.018)) for r in R0 for p in r]; N = len(R0)*n; f = []
    for i in range(len(R0)-1):
        for k in range(n-1): q = (i*n+k, i*n+k+1, (i+1)*n+k+1, (i+1)*n+k); f += [q, tuple(N+j for j in q[::-1])]
    for k in range(n-1): f += [(k, N+k, N+k+1, k+1), ((len(R0)-1)*n+k+1, N+(len(R0)-1)*n+k+1, N+(len(R0)-1)*n+k, (len(R0)-1)*n+k)]
    o = mesh("hood", v, f, "TrafficCanvas", True); o.data.set_sharp_from_angle(angle=math.radians(45)); fix(o)
    for s in (1,-1):       # side curtains behind the door opening, and the edge of the hood
        cv = [(s*.625,.62,.84),(s*.63,1.22,.86),(s*.60,1.33,.86),(s*.61,1.30,1.41),(s*.635,1.16,1.44),(s*.64,.56,1.46)]; cf = [(0,1,4,5),(1,2,3,4)]; mesh("curtain", cv, cf+[q[::-1] for q in cf], "TrafficCanvas", False)
        tube([(s*.565,-.63,1.0),(s*.575,-.60,1.47)], .017, "CarTrim", 8); tube([(s*.615,.33,.80),(s*.625,.30,1.47)], .015, "CarTrim", 8); tube([(s*.60,-.66,1.47),(s*.635,.1,1.46),(s*.645,1.2,1.44)], .012, "TrafficCream", 6); tube([(s*.60,.42,1.02),(s*.60,.05,1.02),(s*.60,.05,.36)], .010, "CarChrome", 6)
        tube([(s*.57,-.66,1.10),(s*.72,-.70,1.16)], .006, "CarTrim", 5); rbox((s*.76,-.70,1.17), (.12,.02,.085), "CarTrim", .009, 2); rbox((s*.76,-.688,1.17), (.10,.004,.068), "CarChrome", .001, 1)
    bw = [(-.60,1.335,.84),(.60,1.335,.84),(.605,1.305,1.41),(.40,1.302,1.555),(-.40,1.302,1.555),(-.605,1.305,1.41)]; bf = [(0,1,2,5),(5,2,3,4)]; mesh("back", bw, bf+[q[::-1] for q in bf], "TrafficCanvas", False); rbox((0,1.328,1.22), (.52,.012,.20), "CarBusGlass", .004, 1, (-3,0,0))
    # windscreen
    gl = [(-.545,-.645,1.02),(.545,-.645,1.02),(.555,-.612,1.46),(-.555,-.612,1.46)]; mesh("screen", gl, [(0,1,2,3)], "CarGlass"); tube([(-.56,-.65,1.015),(.56,-.65,1.015)], .016, "CarTrim", 8); tube([(-.57,-.613,1.47),(.57,-.613,1.47)], .016, "CarTrim", 8); tube([(0,-.66,1.44),(.16,-.668,1.10)], .006, "CarTrim", 5)
    # steering bar, front fork and guard, plate, bumper
    tube([(0,-.62,.62),(0,-.50,.97)], .022, "CarTrim", 8); tube([(-.30,-.40,1.0),(0,-.50,.98),(.30,-.40,1.0)], .013, "CarChrome", 8)
    for s in (1,-1): tube([(s*.30,-.40,1.0),(s*.38,-.36,1.0)], .018, "CarTrim", 8); tube([(s*.075,F,A),(s*.075,-.86,.52)], .018, "CarTrim", 8); rbox((s*.30,1.40,.55), (.10,.03,.05), "CarReverse", .01, 2)
    vv = []; ff = []
    for i in range(13):
        a = math.radians(20+150*i/12)
        for x, d in ((-.09,-.04),(-.07,0),(.07,0),(.09,-.04)): vv.append((x, F+(.265+d)*math.cos(a), A+(.265+d)*math.sin(a)))
    for i in range(12): ff += [(i*4+j, i*4+j+1, i*4+j+5, i*4+j+4) for j in range(3)]
    mesh("guard", vv, ff+[q[::-1] for q in ff], "TrafficGreen", False); tube(bend([(-.58,1.36,.40),(-.40,1.45,.40),(.40,1.45,.40),(.58,1.36,.40)], 3), .020, "CarChrome", 8); rbox((0,1.405,.62), (.34,.012,.11), "CarPlate", .003, 1); text("UOR", .075, "CarPlateText", (0,1.413,.618), math.pi)
    finish("TrafficRickshaw"); n0 = set(bpy.context.collection.objects); person((0,-.06,.81), (0,-.02,1.14), (0,-.07,1.41), (.335,-.37,1.02), (.16,-.44,.39), (.17,-.42,.80), (.31,-.06,.94), False); finish("TrafficRickshawDriver", n0); n0 = set(bpy.context.collection.objects)
    wheel_x("w", A, .10, .13); lathe_x([(0,.030),(.05,.034),(.06,.020),(.115,.030),(.132,.044)][::-1], 20, "CarRim"); lathe_x([(.132,-.044),(.115,-.030),(.06,-.020),(.05,-.034),(0,-.030)][::-1], 20, "CarRim")
    for i in range(4):
        a = 2*math.pi*(i+.5)/4
        for s in (1,-1): blob((s*.030,.04*math.cos(a),.04*math.sin(a)), (.006,.007,.007), "CarTrim", 6)
    finish("TrafficRickshawWheel", n0)
    if prev:
        w = bpy.context.view_layer.objects.active; w.location = (0,F,A)
        for s in (1,-1): o = link(bpy.data.objects.new("w2", w.data)); o.location = (s*.555,R,A)
        preview([("rick_front",(2.3,-3.0,1.5),(0,.05,.85),50),("rick_rear",(-2.4,3.2,1.6),(0,.1,.85),50),("rick_side",(4.2,.1,1.1),(0,.1,.85),55)])
    clear()
if want("rickshaw"): rickshaw()
