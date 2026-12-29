# Builds the invented students (shirt, polo with backpack, shalwar kameez, headscarf, loose dupatta), rigs them and exports FBX + textures for Unity.
# blender -b --factory-startup -P make_person.py -- <Assets/Models> <preview folder> [Shirt,Casual,Kameez,Scarf,Dupatta] [nobake]
# Bodies are modelled as distance fields (rounded limbs blended together), meshed, simplified, and the fine shape is baked to a normal map.
# Units metres, facing -Y, feet on z = 0. Nobody real is modelled.
import bpy, sys, os, math
import numpy as np
import openvdb as vdb
from mathutils.bvhtree import BVHTree
from mathutils import Vector
A = sys.argv[sys.argv.index("--")+1:]; OUT, PREV = A[0], A[1]; ONLY = A[2].split(",") if len(A) > 2 else ["Shirt", "Casual", "Kameez", "Scarf", "Dupatta"]; FAST = "nobake" in A
os.makedirs(PREV, exist_ok=True); TEX = 1024
LAT = np.random.default_rng(7).random((32, 32, 32), dtype=np.float32)
V = lambda *a: np.array(a, dtype=np.float32)
LONG = ("Kameez", "Scarf", "Dupatta"); VEIL = ("Scarf", "Dupatta")
# invented faces: cranium and face width, jaw width, chin (width, drop), cheek size, nose (wing, tip forward, tip height), brow, lip fullness
FACE = {"Shirt": dict(cw=.0785, fw=.0605, jw=.046, cx=.015, cz=0, ck=.022, nw=.0115, nt=0, nz=0, bk=.014, lip=1, br=1),
        "Casual": dict(cw=.0800, fw=.0645, jw=.044, cx=.017, cz=.003, ck=.026, nw=.0135, nt=-.002, nz=.002, bk=.018, lip=1.18, br=1.25),
        "Kameez": dict(cw=.0765, fw=.0585, jw=.049, cx=.019, cz=-.005, ck=.020, nw=.0112, nt=-.004, nz=-.002, bk=.012, lip=.92, br=1.15),
        "Scarf": dict(cw=.0755, fw=.0570, jw=.039, cx=.013, cz=0, ck=.021, nw=.0100, nt=.002, nz=.001, bk=.020, lip=1.05, br=.7),
        "Dupatta": dict(cw=.0770, fw=.0590, jw=.039, cx=.014, cz=.004, ck=.026, nw=.0108, nt=.004, nz=.003, bk=.021, lip=1.25, br=.8)}

# ---------------------------------------------------------------- distance-field tools
def step(a, b, x):
    t = np.clip((x-a)/(b-a), 0, 1); return t*t*(3-2*t)
def noise(x, y, z):
    x, y, z = np.broadcast_arrays(np.float32(x), np.float32(y), np.float32(z)); r = 0
    i = [np.floor(q).astype(np.int32) for q in (x, y, z)]; f = [q-k for q, k in zip((x, y, z), i)]; f = [t*t*(3-2*t) for t in f]
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1): r = r + LAT[(i[0]+a) & 31, (i[1]+b) & 31, (i[2]+c) & 31]*(f[0] if a else 1-f[0])*(f[1] if b else 1-f[1])*(f[2] if c else 1-f[2])
    return r
def ridge(n): return (1-np.abs(2*n-1))**2
def smin(a, b, k):
    h = np.clip(.5+.5*(b-a)/k, 0, 1); return b+(a-b)*h-k*h*(1-h)
def smax(a, b, k): return -smin(-a, -b, k)
def ell(p, c, r):
    q = [(a-b) for a, b in zip(p, c)]; k0 = np.sqrt(sum((a/b)**2 for a, b in zip(q, r))); k1 = np.sqrt(sum((a/(b*b))**2 for a, b in zip(q, r)))
    return k0*(k0-1)/np.maximum(k1, 1e-6)
def limb(p, pts, k=0):           # chain of rounded cones: (x, y, z, radius)
    d = None
    for a, b in zip(pts[:-1], pts[1:]):
        ab = [b[i]-a[i] for i in range(3)]; L = sum(q*q for q in ab)
        t = np.clip(sum((p[i]-a[i])*ab[i] for i in range(3))/L, 0, 1); rr = a[3]+(b[3]-a[3])*(t*t*(3-2*t))
        e = np.sqrt(sum((p[i]-a[i]-t*ab[i])**2 for i in range(3)))-rr; d = e if d is None else (smin(d, e, k) if k else np.minimum(d, e))
    return d
def prof(z, zs, vs):             # smooth profile through points
    zs, vs = np.array(zs), np.array(vs); m = np.gradient(vs, zs); z = np.clip(z, zs[0], zs[-1]); i = np.clip(np.searchsorted(zs, z)-1, 0, len(zs)-2)
    h = zs[i+1]-zs[i]; t = (z-zs[i])/h
    return ((2*t**3-3*t*t+1)*vs[i]+(t**3-2*t*t+t)*h*m[i]+(3*t*t-2*t**3)*vs[i+1]+(t**3-t*t)*h*m[i+1]).astype(np.float32)
def loft(p, table, n=2.35, fold=None):   # rows: z, half width, front y, back y
    x, y, z = p; T = np.array(table); zs = T[:, 0]; a, f, b = (prof(z, zs, T[:, i]) for i in (1, 2, 3)); c, h = (f+b)/2, (b-f)/2
    if fold is not None:
        g = fold(np.arctan2(x/a, -(y-c)/h), z); a, h = a*(1+g), h*(1+g)
    q = (np.abs(x/a)**n+np.abs((y-c)/h)**n)**(1/n); return (q-1)*np.minimum(a, h)
def field(fn, lo, hi, h):
    lo, hi = np.array(lo), np.array(hi); n = np.ceil((hi-lo)/h).astype(int)+1
    ax = [np.float32(lo[i]+h*np.arange(n[i])) for i in range(3)]; p = (ax[0][:, None, None], ax[1][None, :, None], ax[2][None, None, :])
    d = np.broadcast_to(fn(p), n).astype(np.float32).copy()
    for i in range(3):           # always closed at the edge of the box
        for e in (0, -1):
            s = [slice(None)]*3; s[i] = e; d[tuple(s)] = np.maximum(d[tuple(s)], h)
    g = vdb.FloatGrid(3.0); g.copyFromArray(np.clip(d/h, -3, 3)); v, q = g.convertToQuads(0); return v*h+lo, q
def pick(*obs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
def outward(o):
    pick(o); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode="OBJECT")
def newmesh(name, v, f, mat):
    me = bpy.data.meshes.new(name); me.from_pydata(np.asarray(v).tolist(), [], f if isinstance(f, list) else f.tolist()); me.materials.append(mat); me.shade_smooth(); me.update()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); return o
def cofs(me):
    a = np.empty(len(me.vertices)*3, np.float32); me.vertices.foreach_get("co", a); return a.reshape(-1, 3)
def tris(o): return sum(len(p.vertices)-2 for p in o.data.polygons)

# ---------------------------------------------------------------- body plan (character's left is +x)
S = V(.161, .014, 1.378); E = S+.283*V(math.sin(.23), .03, -math.cos(.23)); U = V(math.sin(.17), -.17, -math.cos(.17)); U = U/np.linalg.norm(U); W = E+.25*U
HIP, KNEE, ANK = V(.092, 0, .91), V(.092, -.012, .49), V(.092, .012, .085); BALL = V(.097, -.115, .02)
def mirror(p): return (np.abs(p[0]), p[1], p[2])
def armpts(rs): # radii at shoulder, mid upper, elbow, mid fore, wrist
    return [(*q, r) for q, r in zip((S, (S+E)/2, E, (E+W)/2, W), rs)]
def armalong(p): # distance along the arm from the shoulder joint
    a = E-S; La = np.linalg.norm(a); a = a/La; s1 = sum((p[i]-S[i])*a[i] for i in range(3)); s2 = sum((p[i]-E[i])*U[i] for i in range(3)); return np.where(s2 > 0, La+s2, np.minimum(s1, La))
def head(p, F, ears=True, features=True):
    x, y, z = p; m = mirror(p)
    d = ell(p, (0, .016, 1.650), (F["cw"], .096, .088)); d = smin(d, ell(p, (0, -.022, 1.604), (F["fw"], .066, .080)), .03)
    d = smin(d, ell(p, (0, -.038, 1.550+F["cz"]), (F["jw"], .043, .030)), .035)
    d = smin(d, ell(m, (.040*F["fw"]/.0605, -.052, 1.605), (F["ck"], .022, F["ck"]*.92)), .03)
    if features:
        d = smin(d, limb(m, [(.012, -.0765, 1.6525, .0095), (.045, -.063, 1.654, .009)]), F["bk"])
        d = smax(d, -ell(m, (.0315, -.099, 1.636), (.021, .022, .0145)), .014)
        ty, tz = F["nt"], F["nz"]
        d = smin(d, limb(p, [(0, -.078, 1.648, .0065), (0, -.0875+ty*.6, 1.622, .0075), (0, -.1005+ty, 1.600+tz, F["nw"]*.86)]), .013)
        d = smin(d, ell(m, (F["nw"], -.0895, 1.5965+tz), (.0072, .0095, .0068)), .007)
        d = smax(d, -ell(m, (.0062, -.0955, 1.5895+tz), (.0035, .006, .0038)), .003)
        d = smin(d, ell(m, (.0315, -.0665, 1.6345), (.0158, .0142, .0128)), .006)                                # eyelids
        al = np.sqrt(((m[0]-.0315)/.0142)**2+((z-1.6350)/.0044)**2)-1; d = smax(d, -np.maximum(al*.005, y+.066), .0012)      # opening
        L = F["lip"]; d = smin(d, ell(p, (0, -.056, 1.572), (.030, .0300, .024)), .012); d = smin(d, ell(p, (0, -.066, 1.580), (.017, .0215, .015)), .008)
        d = smin(d, limb(m, [(.0235, -.0795, 1.5645, .0035), (.009, -.0905, 1.5695, .0052*L), (0, -.0915, 1.5680, .0045*L)]), .007)
        d = smin(d, limb(m, [(.0215, -.0795, 1.5630, .0035), (.007, -.0895, 1.5585, .0062*L), (0, -.0905, 1.5582, .0062*L)]), .007)
        d = smax(d, -limb(m, [(.0245, -.084, 1.5638, .0009), (0, -.0985, 1.5640, .0014)]), .003)
        d = smin(d, ell(p, (0, -.0735, 1.534+F["cz"]), (F["cx"], .014, .012)), .02)
    f = F["jw"] < .042; n = limb(p, [(0, .040, 1.36, .070), (0, .030, 1.455, .051 if f else .057), (0, .022, 1.545, .046 if f else .053)]); d = smin(d, n, .022)
    if not f: d = smin(d, limb(m, [(.060, .042, 1.415, .018), (.030, .046, 1.50, .020)]), .03)      # neck muscles
    if ears:
        e = (m[0]-(F["cw"]+.002)-.25*(y-.014), y-.014+.22*(z-1.627), z-1.627); ear = smin(ell(e, (0, -.001, .006), (.0075, .0160, .021)), ell(e, (-.002, -.004, -.014), (.0065, .0095, .013)), .012); ear = smax(ear, -ell(e, (.009, -.004, .004), (.007, .0085, .0145)), .004); d = smin(d, ear, .006)
    return d
CUT = {"Shirt": dict(top=.017, front=.010, side=.0035, back=.0055, L=(.026, .044), nape=0), "Casual": dict(top=.018, front=.004, side=.0075, back=.0095, L=(.032, .054), nape=-.006),
       "Kameez": dict(top=.021, front=.006, side=.011, back=.013, L=(.032, .050), nape=-.012), "Dupatta": dict(top=.009, front=0, side=.010, back=.008, L=(.035, .050), nape=0)}
def hairline(y): return prof(y, [-.10, -.075, -.052, -.042, -.034, -.026, -.010, -.002, .012, .030, 0.044, .060, .12], [1.698, 1.697, 1.690, 1.670, 1.632, 1.617, 1.617, 1.640, 1.655, 1.648, 1.604, 1.584, 1.584])
def lineof(p, style):            # height above the edge of the hair, with recessed temples and an uneven edge
    x, y, z = p; H = hairline(y)+CUT[style]["nape"]*step(.03, .06, y)
    if style == "Dupatta": H = np.where(y < -.03, 1.690-.9*np.maximum(np.abs(x)-.020, 0)*step(-.03, -.05, y), H)
    else: H = H+.010*np.exp(-((np.abs(x)-.045)/.016)**2)*step(-.045, -.062, y)
    return z-H+.007*(noise(x*70+9, y*70, z*25)-.5)
def thick(p, style):
    x, y, z = p; c = CUT[style]; up = step(1.672, 1.712, z); fr = step(-.01, -.065, y)*up; bk = step(.03, .08, y)
    t = (c["side"]*(1-bk)+c["back"]*bk)*(1-up)+c["top"]*up+c["front"]*fr
    if style == "Shirt": t = t+.005*fr*step(-.05, .04, x)
    if style == "Casual": t = t*(1+.28*step(.034, -.02, x)*up)-.006*np.exp(-((x-.036)/.006)**2)*up*step(.06, .02, y)
    if style == "Kameez": t = t+.006*(noise(x*42+5, y*42, z*42)-.5)*step(1.62, 1.66, z)
    if style == "Dupatta": t = t-.002*np.exp(-(x/.003)**2)*up
    return t*step(-.001, .016+.016*fr, lineof(p, style))-.0025*step(.004, -.004, lineof(p, style))
def shell(p, style): return head(p, FACE[style], False, False)-thick(p, style)
def hair(p, style):
    x, y, z = p; d = np.maximum(shell(p, style), -lineof(p, style)-.002); st = noise(x*150, y*34, z*70); return d-.0022*(st-.5)*step(.002, .02, lineof(p, style))
def flow(p, style):              # which way the hair lies
    x, y, z = p; o = np.ones_like(x); up = step(1.690, 1.722, z); c = (.012, .066, 1.735); q = np.stack([x-c[0], y-c[1], z-c[2]], 1); q /= np.linalg.norm(q, axis=1)[:, None]+1e-6
    side = np.stack([0*o, .30*o, -1*o], 1)+q*.5; fr = step(-.02, -.06, y)
    if style == "Shirt": t = np.stack([.25*o+.5*fr, -1+.35*fr, .8*fr], 1)
    elif style == "Casual": t = np.stack([np.where(x > .036, 1., -1.), -.45*o, .15*o], 1)
    elif style == "Kameez": a = (noise(x*24, y*24, z*24)-.5)*4.2; t = np.stack([np.sin(a), -np.cos(a)*.9, .25*o], 1)
    else: t = np.stack([np.sign(x)*1., .55*o, -.35*o], 1); side = np.stack([0*o, .8*o, -.55*o], 1)
    w = np.maximum(up, step(-.055, -.075, y)*step(1.675, 1.69, z)); return side*(1-w)[:, None]+t*w[:, None]
def cards(style, count):         # overlapping strips of strands that follow the shell
    g = np.random.default_rng(5); c = CUT[style]; P = np.zeros((0, 3))
    while len(P) < count:
        q = g.normal(size=(6000, 3)); q /= np.linalg.norm(q, axis=1)[:, None]; q = q*np.array([.10, .115, .105])+np.array([0, .016, 1.650]); q = drop(q, style, 0*q[:, 0])
        l = lineof(q.T, style); ok = (l > .0015) & (q[:, 2] > 1.55); edge = l < .016; keep = ok & (g.random(len(q)) < np.where(edge, .70, .22)*np.where(edge & (q[:, 1] < -.03), 1.6, 1)*np.where(q[:, 2] > 1.70, 1.25, 1))
        if style == "Dupatta": keep &= q[:, 1] < .0
        P = np.concatenate([P, q[keep]])
    P = P[g.permutation(len(P))[:count]]; up = step(1.675, 1.715, P[:, 2]); L = (c["L"][0]*(1-up)+c["L"][1]*up)*g.uniform(.75, 1.25, count); wd = g.uniform(.011, .019, count)*(1-.25*(1-up)); rise = g.uniform(.0008, .0050, count)*(1+.9*up); n0 = grad(P, style)
    fr = step(-.04, -.07, P[:, 1])*up; rise = rise+fr*g.uniform(0, .009, count)*(style != "Dupatta")
    rows, nrm, N = [], [], 3; p = P.copy(); d = flow(P.T, style)+g.normal(size=(count, 3))*.20; tw = g.normal(size=count)*.35
    for k in range(N+1):
        t = k/N; n = grad(p, style); f = flow(p.T, style)*.65+d*.35; f -= n*(f*n).sum(1)[:, None]; f /= np.linalg.norm(f, axis=1)[:, None]+1e-6; s = np.cross(n, f); s2 = s*np.cos(tw)[:, None]+n*np.sin(tw)[:, None]; w = wd*(1-.45*t)/2
        rows.append(np.stack([p-s2*w[:, None], p+s2*w[:, None]], 1)); nrm.append(np.stack([n-s*.35, n+s*.35], 1)); p = drop(p+f*(L/N)[:, None], style, -.0015+rise*math.sin(min(t+1/N, 1)*2.1)/.95)
    if style == "Dupatta":       # a strip may disappear under the cloth but not come through it
        q = np.stack(rows, 1); e = scarf(q.reshape(-1, 3).T, True).reshape(count, N+1, 2).min(2); under = np.cumsum(e < .001, 1) > 0; good = (e[:, 0] > .001) & ~((under & (e > 0)).any(1)) & (q[:, 0, :, 1].max(1) < -.012)
        rows = [k[good] for k in rows]; nrm = [k[good] for k in nrm]; count = int(good.sum())
    v = np.stack(rows, 1).reshape(-1, 3); nn = np.stack(nrm, 1).reshape(-1, 3); nn /= np.linalg.norm(nn, axis=1)[:, None]; F_, UV = [], []; tile = g.integers(0, 4, count)
    for i in range(count):
        b = i*(N+1)*2
        for k in range(N): F_.append((b+2*k+1, b+2*k, b+2*k+2, b+2*k+3)); u0, u1 = tile[i]/4+.004, tile[i]/4+.246; UV += [(u1, 1-k/N), (u0, 1-k/N), (u0, 1-(k+1)/N), (u1, 1-(k+1)/N)]
    return v, F_, nn, np.array(UV, np.float32)
def grad(q, style):
    e = .002; g = np.stack([shell((q+np.eye(3)[i]*e).T, style)-shell((q-np.eye(3)[i]*e).T, style) for i in range(3)], 1); return g/(np.linalg.norm(g, axis=1)[:, None]+1e-9)
def drop(q, style, h):
    for _ in range(3): q = q-grad(q, style)*(shell(q.T, style)-h)[:, None]
    return q
def strands(path):               # four tiles of hair strands, root at the top, alpha gaps and uneven tips
    W_, H_ = 512, 512; a = np.zeros((H_, W_)); c = np.zeros((H_, W_)); g = np.random.default_rng(11); v = np.arange(H_)/(H_-1); X = np.arange(W_)+.5
    for t in range(4):
        for i in range(46):
            x0 = g.uniform(.04, .96); x1 = np.clip(x0+g.normal()*.10, .03, .97); b = g.normal()*.05; end = g.uniform(.62, 1.0); w = g.uniform(1.0, 2.3); tone = g.uniform(.45, 1.0); x = (t+x0+(x1-x0)*v+b*np.sin(v*math.pi))*W_/4; wv = w*np.clip((end-v)/.35, 0, 1)**.6*(.6+.4*np.clip(v/.05, 0, 1)); al = np.clip(wv[:, None]-np.abs(X[None]-x[:, None])+.5, 0, 1)
            al[:, :int(t*W_/4)+1] = 0; al[:, int((t+1)*W_/4)-1:] = 0; c = c*(1-al)+tone*al; a = np.maximum(a, al)
    c = np.where(a > .01, c, .7); im = np.stack([c, c, c, a], 2)[::-1].astype(np.float32); i = bpy.data.images.new("hs", W_, H_, alpha=True); i.alpha_mode = "CHANNEL_PACKED"; i.pixels.foreach_set(im.ravel()); i.filepath_raw = path; i.file_format = "PNG"; i.save(); bpy.data.images.remove(i)
def hand(p, bare=False):
    q = (np.abs(p[0])-W[0], p[1]-W[1], p[2]-W[2]); T = V(0, -1, 0); T = T-np.dot(T, U)*U; T /= np.linalg.norm(T); N = np.cross(T, U); N = N if N[0] < 0 else -N
    l = tuple(sum(q[i]*k[i] for i in range(3)) for k in (U, T, N)); u, v, w = l
    b = [np.abs(u-.046)-.036, np.abs(v)-(.030+.05*np.clip(u-.03, -.03, .05)), np.abs(w)-.0045]; d = np.sqrt(sum(np.maximum(k, 0)**2 for k in b))+np.minimum(np.maximum(np.maximum(b[0], b[1]), b[2]), 0)-.0095
    fl = (u, v, w*1.35); d = smin(d, limb(fl, [(-.07, 0, 0, .031), (0, 0, 0, .0262), (.02, 0, 0, .025)]), .02)
    if bare: d = smin(d, limb((np.abs(p[0]), p[1], p[2]), [(*(S+(E-S)*.45), .042), (*(S+(E-S)*.80), .037), (*E, .0355), (*(E+(W-E)*.28), .0385), (*(E+(W-E)*.65), .031), (*W, .0245)], .012), .02)
    d = smin(d, ell(l, (.03, .022, .010), (.028, .015, .012)), .012); fg = None
    for bv, L, r, c in ((.0295, .072, .0088, .34), (.0104, .080, .0092, .38), (-.0088, .075, .0088, .43), (-.0262, .058, .0078, .50)):
        a = [.082-abs(bv-.01)*.18, bv, 0]; pts = [(*a, r)]; ang = c
        for k, s in enumerate((.42, .32, .26)):
            a = [a[0]+L*s*math.cos(ang), a[1]+bv*.03, a[2]+L*s*math.sin(ang)]; pts.append((*a, r*(1-.09*(k+1)))); ang += c*1.25
        e = limb(l, pts); fg = e if fg is None else smin(fg, e, .0018)
    d = smin(d, fg, .008); return smin(d, limb(l, [(.018, .024, .008, .0125), (.050, .038, .019, .0105), (.076, .038, .028, .0092), (.097, .032, .034, .0078)]), .010)
TORSO = [(.78, .162, -.114, .122), (.90, .166, -.118, .134), (1.00, .160, -.113, .116), (1.09, .150, -.108, .092), (1.18, .154, -.113, .096), (1.28, .166, -.121, .110), (1.35, .166, -.114, .117), (1.395, .150, -.094, .111), (1.43, .122, -.072, .101), (1.465, .088, -.050, .090), (1.52, .060, -.040, .080)]
KAM = [(.46, .222, -.150, .168), (.60, .213, -.144, .163), (.75, .201, -.136, .154), (.90, .188, -.125, .144), (1.00, .172, -.118, .122), (1.09, .162, -.112, .102)]+TORSO[4:]
SCK = [(.46, .220, -.150, .168), (.60, .211, -.144, .166), (.75, .201, -.137, .160), (.90, .189, -.126, .147), (1.00, .168, -.115, .120), (1.09, .150, -.107, .094), (1.18, .149, -.118, .094), (1.27, .156, -.136, .103), (1.35, .156, -.112, .108), (1.395, .142, -.090, .102), (1.43, .114, -.070, .094), (1.465, .082, -.050, .086), (1.52, .060, -.040, .078)]
def cloth(p, style):             # folds: rings at the elbow, drag lines from shoulder blades and waist, slack above the hem
    x, y, z = p; ax = np.abs(x); s = armalong(mirror(p)); onarm = step(.17, .215, ax)*step(1.42, 1.36, z); el = np.exp(-((s-.285)/.075)**2)+.7*np.exp(-((s-.48)/.05)**2)+.45*np.exp(-((s-.06)/.06)**2)+.18
    a = ridge(noise(s*21+y*24+x*6, y*15+5, x*9+z*4))*el*onarm; back = step(-.01, .05, y); warp = noise(x*6+3, y*6, z*6)
    w = np.exp(-((z-1.07)/.085)**2)+.25; b = ridge(noise(x*7+warp*2, y*8+4, z*19-ax*30+warp*2))*w*(1-onarm)                                      # across the waist
    c = ridge(noise(x*24+warp*3, y*5, z*5+ax*9))*back*np.exp(-((z-1.24)/.11)**2)*(1-onarm); h = ridge(noise(x*19+warp*2, y*19, z*3.5))*step(1.05, .84, z)*(1-onarm)*(style not in LONG)
    blade = np.exp(-((ax-.078)/.036)**2-((z-1.315)/.055)**2)*back; spine = np.exp(-(x/.022)**2)*back*np.exp(-((z-1.22)/.16)**2)
    return .0085*a+.0066*b+.0046*c+.0058*h+.0050*blade-.0045*spine+.0024*(noise(x*17, y*17, z*13)-.5)
def top(p, style):
    x, y, z = p; m = mirror(p); long = style in LONG; T = {"Shirt": TORSO, "Casual": TORSO, "Kameez": KAM}.get(style, SCK); hem = .505 if long else .795
    if long: fold = lambda a, z: step(1.02, .50, z)*(.030*np.sin(a*9+2.2*np.sin(a*2)+z*3)+.018*np.sin(a*17+1.3)*step(.8, .5, z))
    else: fold = lambda a, z: step(.95, .79, z)*.010*np.sin(a*8+1)
    b = loft(p, T, 2.35, fold); rs = {"Shirt": (.048, .0475, .0455, .0415, .036), "Kameez": (.053, .054, .052, .050, .046), "Casual": (.052, .056, .055, .05, .04)}.get(style, (.047, .048, .048, .047, .045)); ce = .200 if style == "Casual" else .522
    s = armalong(m); arm = limb(m, armpts(rs), .01); arm = smax(arm, s-ce, .003); d = smin(b, arm, .010+.036*step(.20, .02, s))-cloth(p, style); th = .008
    d = smax(d, hem+(0 if long else (.018 if style == "Shirt" else .003)*np.cos(np.arctan2(x, y)*2))-z, .003)
    if long:                     # open skirt with side slits
        d = smax(d, -np.where(z < .97, b+th, 1), .002); sl = np.abs(y-.012)-.014*step(.80, .52, z)-.001; d = smax(d, -np.maximum(np.maximum(sl*.7, z-.78), .10-np.abs(x)), .003)
    else: d = smax(d, -np.where(z < hem+.06, b+th, 1), .002)
    d = smax(d, -np.maximum(limb(m, armpts(tuple(r-.007 for r in rs)), .01), ce-.035-s), .002)       # hollow cuffs
    if style == "Shirt": d = d+np.where(np.abs(x) > .2, np.exp(-((s-.462)/.0035)**2)*.0024-.0016*step(.464, .470, s), 0); d = d+.0016*np.exp(-((z-1.352-.02*np.cos(x*14))/.0025)**2)*(y > 0)*(np.abs(x) < .16)-.0030*np.exp(-(x/.010)**2)*(y > 0)*step(1.352, 1.33, z)*step(1.12, 1.30, z)
    d = smax(d, z-1.462-.30*(y-.03), .006); nk = np.sqrt((x/.0600)**2+((y-.027)/.064)**2)-1; d = smax(d, -np.maximum(nk*.06, 1.435-z), .004)
    d = d-.0016*step(.0165, .0145, np.abs(x))*(y < -.02)*(z > {"Shirt": .80, "Casual": 1.30}.get(style, 1.12))
    zc = z-.20*(y-.03); r = np.sqrt(x**2+((y-.026)/1.08)**2)
    if not long:                 # stand and turned-down leaf
        zt = 1.490 if style == "Shirt" else 1.483; leaf = np.maximum(zt-zc, 0); ro = .0665+.012*step(0, .010, leaf)+leaf*.22; ring = np.maximum(np.maximum(.0600-r, r-.0670), np.maximum(1.425-zc, zc-zt+.006)); ring = np.maximum(ring, np.where(y < 0, .006-np.abs(x), -1)); d = smin(d, ring, .003); tube = np.maximum(.0600-r, r-ro); tube = np.maximum(tube, np.maximum(zt-.040-.35*np.maximum(.045-np.abs(x), 0)*(y < 0)-zc, zc-zt)); tube = np.maximum(tube, np.where(y < 0, (.006+leaf*.45-np.abs(x)), -1)); d = smin(d, tube, .0015)
    elif style == "Kameez":
        tube = np.maximum(np.abs(r-.0655)-.0034, np.maximum(1.445-zc, zc-1.484)); d = smin(d, np.maximum(tube, np.where(y < 0, .004-np.abs(x), -1)), .005)
    return d
def legs(p, style):
    x, y, z = p; m = mirror(p)
    if style not in LONG:
        d = limb(m, [(.082, .004, .92, .066), (.086, -.006, .72, .070), (.090, -.012, .49, .0575), (.092, .012, .34, .0565), (.093, .014, .12, .0500), (.093, .014, .02, .0510)], .02)
        d = smin(d, smax(loft(p, [(.80, .140, -.080, .095), (.88, .148, -.094, .106), (.97, .144, -.094, .098), (1.05, .138, -.088, .080)]), .815-z, .03), .02); hem, hi = .036, .99
        k = np.exp(-((z-.13)/.075)**2)+.56*np.exp(-((z-.49)/.09)**2)*(1+(y > 0))+.9*np.exp(-((z-.83)/.07)**2)+.12; f = ridge(noise(m[0]*14+(x > 0)*5, y*13, z*24+y*13))*k*.0092
    else:
        d = limb(m, [(.098, .006, .90, .088), (.098, -.002, .70, .090), (.099, -.004, .49, .080), (.100, .010, .30, .076), (.095, .014, .13, .063), (.094, .014, .06, .0585)], .02); hem, hi = .050, .66
        k = .35+step(.60, .15, z); f = ridge(noise(m[0]*22+(x > 0)*7, y*22, z*5+y*5))*k*.0100+ridge(noise(m[0]*9, y*9+3, z*26))*np.exp(-((z-.13)/.08)**2)*.006
        f = f-.0025*np.exp(-((z-.092)/.003)**2)
    d = smax(smax(d-f, hem-z, .003), z-hi, .003); c = np.sqrt((m[0]-.094)**2+(y-.014)**2)-.048; return smax(d, -np.maximum(c, z-hem-.03), .002)
def shoe(p, style):
    x, y, z = p; X = np.abs(x); q = (X, y, z); s = style not in LONG
    up = limb(q, [(.090, .048, .040, .037), (.093, -.02, .043, .038), (.099, -.10, .034, .0385), (.103, -.158, .026, .029)], .02)
    up = smin(up, limb(q, [(.091, .022, .060, .036), (.092, .024, .102 if s else .085, .037)]), .025); up = smax(up, z-(.094 if s else .074)-.25*np.maximum(y, 0), .006)
    fp = limb((X, y, 0), [(.090, .046, 0, .039), (.093, -.02, 0, .036), (.100, -.10, 0, .0445), (.104, -.158, 0, .034)], .02); th = .026 if s else .017
    sole = smax(fp-(.002 if s else .001), np.abs(z-th/2)-th/2, .004); d = smin(np.maximum(up, .006-z), sole, .002)
    if s: d = d-.0022*(np.sin((y+.10)*2*math.pi/.017) > .1)*step(.020, .016, np.abs(X-.096))*step(-.115, -.105, y)*step(-.018, -.03, y)*(z > .045)
    return d
def scarf(p, loose=False):
    x, y, z = p; m = mirror(p); h = ell(p, (0, .022, 1.656), (.0915, .1105, .0985)) if not loose else ell(p, (0, .030, 1.655), (.098, .112, .102)); h = smin(h, ell(p, (0, .000, 1.585), (.080, .088, .078)), .04)
    h = smin(h, limb(p, [(0, .012, 1.42, .098), (0, .008, 1.535, .076)]), .045); op = np.sqrt((x/.0585)**2+((z-1.6090)/.0790)**2)-1 if not loose else np.sqrt((x/(.072+.05*step(1.60, 1.50, z)))**2+((z-1.615)/.106)**2)-1; op0 = np.where(y < .02, op*.055, 1); op = np.maximum(op*.055, y+(.018 if not loose else .012)); h = smax(h, -op, .012)
    arm = limb(m, armpts((.047, .048, .048, .047, .045)), .01); tr = loft(p, SCK); b = smin(tr, arm, .045)-.011-.004*step(1.18, 1.36, z)+.040*step(.005, .10, armalong(m))*step(-.01, .03, tr-arm)
    a = np.arctan2(x, -(y-.02)); low = 1.235-.07*np.cos(a-.5)-.085*step(.9, 2.6, np.abs(a))+.02*np.sin(a*3+1) if not loose else 1.17+.10*np.sin(a*.5+.6)+.02*np.sin(a*4)
    dr = smax(b, low-z, .006); dr = smax(dr, z-1.47, .02); d = smin(h, dr, .05); calm = step(.0, .03, op0)
    f = ridge(noise(np.sin(a)*5+z*4, np.cos(a)*5, z*13-np.abs(np.sin(a))*7+4))*step(1.60, 1.50, z)*.0105+ridge(noise(x*14, y*16+z*16, z*7+2))*step(1.52, 1.60, z)*.0035
    tail = limb(p, [(.062, -.118, 1.40, .030), (.070, -.150, 1.29, .034), (.074, -.140, 1.12, .038), (.076, -.133, .98, .040)], .02); tail = smax(tail, np.abs(y-prof(z, [.95, 1.12, 1.20, 1.29, 1.38, 1.45], [-.128, -.127, -.137, -.153, -.128, -.09]))-.007, .004); tail = smax(tail, .985-z, .003)-.004*ridge(noise(x*60, 1, z*3))
    d = smin(d-f*calm, tail, .012) if not loose else d-f*calm*1.15; inner = smax(b+.024, z-1.40, .02); return smax(d, -np.where(z < 1.33, inner, 1), .003)
def pack(p):                     # backpack with padded straps
    x, y, z = p; m = mirror(p)
    def rb(c, h, q): k = [np.abs(a-b)-(e-q) for a, b, e in zip(p, c, h)]; return np.sqrt(sum(np.maximum(a, 0)**2 for a in k))+np.minimum(np.maximum(np.maximum(k[0], k[1]), k[2]), 0)-q
    d = rb((0, .182, 1.215), (.138, .066, .215), .045)+.012*step(1.33, 1.44, z); d = smin(d, rb((0, .252, 1.130), (.112, .032, .100), .026), .006); d = d-.0035*ridge(noise(x*9, y*12+z*9, z*11))*(np.abs(x) < .16)
    hd = np.sqrt((np.sqrt(x**2+(z-1.425)**2)-.030)**2+(y-.150)**2)-.006; d = smin(d, hd, .006)
    b = smin(loft(p, TORSO), limb(m, armpts((.052, .056, .055, .05, .04)), .01), .046)-.005; b = smax(b, z-1.468-.30*(y-.03), .02); xs = .090+.022*step(1.36, 1.18, z)*(y < 0)+.012*step(1.40, 1.30, z)*(y > 0); st = np.maximum(np.maximum(b-.011, .001-b), np.abs(m[0]-xs)-.0215); st = np.maximum(st, np.where(y < .02, 1.135-z, 1.355-z)); return smin(d, st-.0015, .004)

# ---------------------------------------------------------------- skeleton and weights
BONES = [("Hips", None, (0, .01, .96), (0, .01, 1.05)), ("Spine", "Hips", (0, .012, 1.05), (0, .01, 1.19)), ("Chest", "Spine", (0, .01, 1.19), (0, .025, 1.455)), ("Neck", "Chest", (0, .028, 1.455), (0, .016, 1.55)), ("Head", "Neck", (0, .016, 1.55), (0, .016, 1.75))]
for n, s in (("Left", 1), ("Right", -1)):
    q = lambda v: (float(v[0])*s, float(v[1]), float(v[2])); toe = V(.103, -.185, .02)
    BONES += [(n+"Shoulder", "Chest", q((.03, .012, 1.425)), q(S)), (n+"UpperArm", n+"Shoulder", q(S), q(E)), (n+"Forearm", n+"UpperArm", q(E), q(W)), (n+"Hand", n+"Forearm", q(W), q(W+.18*U)),
              (n+"Thigh", "Hips", q(HIP), q(KNEE)), (n+"Shin", n+"Thigh", q(KNEE), q(ANK)), (n+"Foot", n+"Shin", q(ANK), q(BALL)), (n+"Toe", n+"Foot", q(BALL), q(toe))]
BI = {b[0]: i for i, b in enumerate(BONES)}
def weights(P, part, style):
    n = len(P); w = np.zeros((n, len(BONES))); p = (P[:, 0], P[:, 1], P[:, 2]); x, y, z = p; m = mirror(p); L = x > 0
    def side(name, k): w[:, BI["Left"+name]] += np.where(L, k, 0); w[:, BI["Right"+name]] += np.where(L, 0, k)
    if part in ("Eye", "Hair", "Cards"): w[:, BI["Head"]] = 1; return w
    if part == "Pack": w[:, BI["Chest"]] = 1; return w
    if part == "Hand": s = armalong(m); k = step(-.022, .012, s-.533); e = step(.245, .325, s); side("Hand", k); side("Forearm", (1-k)*e); side("UpperArm", (1-k)*(1-e)); return w
    if part == "Shoe": k = step(-.095, -.135, y); side("Toe", k); side("Foot", 1-k); return w
    zz = z
    if part == "Head": zz = z-.6*np.minimum(y, 0)
    if part == "Scarf": zz = np.where(z < 1.45, z, z-.6*np.minimum(y, 0))
    legw = np.zeros(n); lf = L.astype(float)
    if part == "Legs": legw = step(.97, .84, z); lf = step(-.014, .014, x)
    elif part == "Top" and style not in LONG: legw = step(.98, .83, z); lf = step(-.03, .03, x)
    elif part == "Top": legw = step(1.0, .70, z)*.96; lf = step(-.06, .06, x)
    arm = np.zeros(n)
    if part in ("Top", "Scarf"):
        s = armalong(m); da = limb(m, armpts((.055, .053, .05, .046, .04)), .01); dt = loft(p, TORSO); arm = step(-.030, .035, dt-da)*step(.10, .17, m[0])*step(-.08, .01, s); legw = legw*(1-arm)
    sh = step(.54, .44, z)*(part == "Legs"); w[:, BI["LeftThigh"]] = legw*lf*(1-sh); w[:, BI["RightThigh"]] = legw*(1-lf)*(1-sh); w[:, BI["LeftShin"]] = legw*lf*sh; w[:, BI["RightShin"]] = legw*(1-lf)*sh
    rest = 1-legw; a1, a2, a3, a4 = step(.96, 1.09, z), step(1.12, 1.26, z), step(1.45, 1.50, zz)*(.35 if part == "Top" else 1), step(1.51, 1.565, zz)*(part != "Top")
    if part in ("Top", "Scarf"):
        k = step(.245, .325, s); side("UpperArm", rest*arm*(1-k)); side("Forearm", rest*arm*k)
        clav = step(.05, .15, m[0])*step(1.28, 1.40, z)*.7*(1-arm)*(1-a3); side("Shoulder", clav*rest); arm = arm+clav
    for b, c in zip(("Hips", "Spine", "Chest", "Neck", "Head"), [(1-a1), a1*(1-a2), a2*(1-a3), a3*(1-a4), a4]): w[:, BI[b]] += rest*(1-arm)*c
    o = np.argsort(-w, 1); w[np.arange(n)[:, None], o[:, 4:]] = 0; return w/np.maximum(w.sum(1, keepdims=True), 1e-6)

# ---------------------------------------------------------------- colour: every palette gives one texture
C = lambda h: np.array([int(h[i:i+2], 16)/255 for i in (0, 2, 4)])
PAL = {"Shirt": [dict(top="8aa9c6", low="3d485e", skin="ba8b69", hair="17120f", shoe="e0ded8", sole="f1f0ec"), dict(top="e3e2dd", low="3a3c42", skin="ae7f5e", hair="120e0c", shoe="26231f", sole="cfcac0", check="7b8fae"), dict(top="8f3f46", low="83765f", skin="c09272", hair="1f1713", shoe="4a3122", sole="2a211b"), dict(top="6c8266", low="444952", skin="ab7b56", hair="0f0c0b", shoe="d8d6d0", sole="efeee9")],
       "Casual": [dict(top="52807a", low="5a6b87", skin="b68663", hair="15100e", shoe="d9d7d1", sole="efeee9", pack="3c4350"), dict(top="b8b3a6", low="484c56", skin="bf9171", hair="1f1713", shoe="35302b", sole="d8d5cd", pack="54402f"), dict(top="4a5f96", low="5b6470", skin="a87853", hair="0f0c0b", shoe="8d2f2a", sole="efeee9", pack="6a6f73")],
       "Kameez": [dict(top="e4e2db", low="e4e2db", skin="b78866", hair="15100e", shoe="3a2417", sole="1e140e", coat="3d4048", beard=.55), dict(top="6c8bae", low="6c8bae", skin="ab7c5a", hair="130f0d", shoe="2a1c14", sole="17100c", beard=.18), dict(top="5a5f66", low="5a5f66", skin="bb8c6a", hair="1a1310", shoe="4a2e1c", sole="21160f", beard=.7), dict(top="b0a184", low="b0a184", skin="a27350", hair="0e0b0a", shoe="2e1f16", sole="18110d", coat="5a483c", beard=.25)],
       "Scarf": [dict(top="3f7a81", low="ddd7ca", skin="c09473", hair="1a1411", shoe="33251f", sole="1b1512", scarf="383a42"), dict(top="7c2f48", low="4a4654", skin="b6896a", hair="1a1411", shoe="2a2424", sole="1a1616", scarf="d0c0ad"), dict(top="c0a883", low="e2ddd2", skin="b08262", hair="1a1411", shoe="6a4a35", sole="33241a", scarf="6b7f5e"), dict(top="3b3d44", low="3b3d44", skin="c29776", hair="1a1411", shoe="232023", sole="141314", scarf="44454d")],
       "Dupatta": [dict(top="b5623f", low="e2dccf", skin="bb8d6c", hair="17110e", shoe="5a3a28", sole="2a1c14", scarf="d9b36c"), dict(top="52699c", low="52699c", skin="ad7f5e", hair="1f1713", shoe="2a2424", sole="1a1616", scarf="c9cfdc"), dict(top="d6cfc2", low="6a7b6a", skin="c29675", hair="15100e", shoe="4a3122", sole="2a1c14", scarf="8d3f55")]}
def paint(P, N, part, ao, style, pal):   # P, N: k x 3, part: names; returns colour and smoothness
    k = len(P); col = np.zeros((k, 3)); sm = np.full(k, .12); x, y, z = P.T; ax = np.abs(x); f = style in VEIL; FC = FACE[style]; flat = lambda c: np.tile(c, (k, 1))
    def mix(a, b, t): return a+(b-a)*np.asarray(t, float)[:, None]
    def g(cx, cy, cz, r): return np.exp(-((ax-cx)**2+(y-cy)**2+(z-cz)**2)/(r*r))
    mott = noise(x*90, y*90, z*90)-.5; big = noise(x*22+7, y*22, z*22)-.5
    skin = flat(C(pal["skin"]))*(1+np.array([.03, 0, -.06])*step(1.655, 1.69, z)[:, None]*(y < 0)[:, None]-np.array([.05, .06, .05])*step(1.585, 1.55, z)[:, None]); red = skin*np.array([1.03, .80, .76]); lipc = C(pal["skin"])*(np.array([.93, .62, .60]) if f else np.array([.86, .66, .62])); hc = C(pal["hair"])
    # head
    t = part == "Head"; c = skin*(1+.05*mott+.05*big)[:, None]; c = mix(c, red, np.clip(.55*g(.040, -.068, 1.598, .020)+.5*g(0, -.103, 1.600, .013)+.6*g(.080, .012, 1.625, .022), 0, .8))
    c = c*(1-.16*g(.030, -.076, 1.622, .012)-.12*np.exp(-((ax-.0315)/.02)**2-((z-1.643)/.007)**2)*(y < -.05))[:, None]
    zl = 1.5640; lw = np.clip(1-(ax/.0245)**2, 0, 1); up = zl+.0085*lw**.8*(1-.20*np.exp(-(ax/.004)**2)); lo = zl-.0100*lw**.7; e = .0012
    c = mix(c, flat(lipc), step(lo-e, lo+e, z)*step(up+e, up-e, z)*(y < -.07)*(lw > .01)*.85); c = c*(1-.55*np.exp(-((z-zl)/.0010)**2)*(ax < .024)*(y < -.07))[:, None]
    if not f:                    # shaved jaw or short beard, with moustache
        b = pal.get("beard", .16); jaw = step(1.596, 1.576, z-.50*np.maximum(ax-.030, 0)); lips = step(lo-.004, lo-.001, z)*step(up+.0030, up+.0010, z)*(ax < .026)
        over = step(up+.001, up+.004, z)*(ax < .024); mou = step(1.5905, 1.585, z)*step(1.569, 1.572, z)*step(.034, .028, ax)
        be = np.maximum(jaw*(1-over), mou)*(1-lips)*step(1.500, 1.518, z-.3*(y+.03))*step(.022, -.002, y); c = mix(c, flat(hc*1.15), np.clip(be*b*(.75+.7*noise(x*500, y*300, z*160)), 0, .93))
    al = np.sqrt(((ax-.0315)/.0142)**2+((z-1.6350)/.0044)**2); ring = (np.exp(-((al-1.08)/.13)**2)*(z > 1.6345)+.35*np.exp(-((al-1.10)/.12)**2)*(z <= 1.6345))*(y < -.06); c = mix(c, flat(C("1a1210")), np.clip(ring*(.95 if f else .8), 0, 1))
    bt = np.clip((ax-.0135)/.036, 0, 1); bz = 1.6515+.0070*np.sin(bt*2.1)-.0030*bt; bw = (.0032*FC["br"])*(1-.55*bt); br = np.exp(-((z-bz)/bw)**4)*step(.0115, .0155, ax)*step(.052, .046, ax)*(y < -.035)
    c = mix(c, flat(hc), np.clip(br*(.62+.5*noise(x*420+z*300, 3, z*420)), 0, .92)); c = mix(c, flat(hc), (step(-.007, .010, lineof((x, y, z), style))*np.clip(.52+.75*noise(x*520, y*240, z*200), 0, .97) if style in CUT else 0*x)); c = c*(1+.07*(noise(x*420, y*420, z*420)-.5))[:, None]; col[t] = c[t]; sm[t] = (.31+.13*np.exp(-(ax/.022)**2)*(y < -.05)+.10*np.exp(-((z-zl)/.008)**2)*(ax < .024)*(y < -.07))[t]
    # eyes
    t = part == "Eye"; r = np.sqrt((ax-.0315)**2+(z-1.6350)**2); c = mix(flat(C("c6beb5")), flat(C("3a2114")), step(.0066, .0060, r)); c = mix(c, flat(C("0a0706")), step(.0027, .0022, r)); c = mix(c, flat(C("1c110c")), .8*np.exp(-((r-.0057)/.0006)**2))
    c = c*(1-.45*step(1.6375, 1.6405, z))[:, None]; sx = x-np.sign(x)*.0315; c = mix(c, np.ones((k, 3)), .85*np.exp(-((sx-.0022)/.0011)**2-((z-1.6370)/.0011)**2)); col[t] = c[t]; sm[t] = .9
    t = part == "Hand"; c = skin*(1+.05*mott+.05*big)[:, None]; col[t] = c[t]; sm[t] = .30
    t = part == "Hair"; st = noise(x*260+14*noise(x*28+3, y*7, z*14), y*20, z*50); c = flat(hc)*(.65+.95*st**1.5)[:, None]*1.1
    if style in CUT: c = mix(skin*.9, c, np.clip(step(-.004, .017, lineof((x, y, z), style))*1.25+.9*(noise(x*520, y*240, z*200)-.5), 0, 1))
    col[t] = c[t]; sm[t] = .17
    # clothes
    fab = 1+.05*big+.05*(noise(x*700, y*700, z*220)-.5)+.05*(noise(x*220, y*220, z*700)-.5); m = mirror((x, y, z)); s = armalong(m); onarm = (ax > .20) & (z > .85)
    t = part == "Top"; c = flat(C(pal["top"]))
    if "check" in pal: q = C(pal["check"]); u = np.where(onarm, s, z); v = np.where(np.abs(N[:, 1]) > .5, x, y+.07); c = mix(c, flat(q), .55*(np.mod(u, .028) < .0035)); c = mix(c, flat(q), .45*(np.mod(v, .028) < .0035))
    zp = {"Shirt": .80, "Casual": 1.30}.get(style, 1.12); seam = np.exp(-((ax-.0155)/.0011)**2)*(y < 0)*(z > zp)*.30
    if style == "Shirt": seam = seam+.30*np.exp(-((s-.462)/.0014)**2)*onarm+.30*np.exp(-((z-1.350-.02*np.cos(x*14))/.0016)**2)*(y > 0)*(ax < .16)+.30*np.exp(-((z-.806-.018*np.cos(np.arctan2(x, y)*2))/.0014)**2)
    if style == "Casual": seam = seam+.30*np.exp(-((s-.183)/.0014)**2)*(ax > .17)+.30*np.exp(-((z-.815)/.0014)**2)
    ta = limb(m, armpts((.052, .054, .050, .045, .04)), .01); tb = loft((x, y, z), TORSO); seam = seam+.24*np.exp(-((tb-ta-.004)/.0022)**2)*(ax > .13)*(z > 1.24)   # armhole
    c = c*(1-np.clip(seam, 0, .6))[:, None]
    if not f: bd = np.sqrt((x/.0048)**2+((np.mod(z-.035, .082)-.041)/.0048)**2); bt = (bd < 1)*(y < -.02)*(z > {"Shirt": .84, "Casual": 1.31}.get(style, 1.15))*(z < 1.46); c = mix(c, flat(C("d9d6cf") if C(pal["top"]).mean() < .75 else C("8e8c88")), bt*.9)
    else: em = (np.abs(z-.535) < .013) | ((np.abs(s-.505) < .010) & onarm); pat = .5+.5*np.sin(np.arctan2(x, -y)*60)*np.sin(z*420); c = mix(c, flat(C(pal["scarf"])*.6+.35*C("c9a860")), em*(.35+.5*pat))
    if "coat" in pal:            # sleeveless waistcoat over the kameez
        vv = np.maximum(.004, (z-1.20)*.30)*(z > 1.20)+.0025; off = limb(m, armpts((.056, .055, .052, .050, .046)), .01) > loft((x, y, z), KAM)+.002; coat = (z > .88) & (off | (s < .012)) & ((y > 0) | (ax > vv)) & (z < 1.452); cc = flat(C(pal["coat"]))
        bd = np.sqrt(((x-.014)/.006)**2+((np.mod(z, .075)-.0375)/.006)**2) < 1; cc = mix(cc, flat(C(pal["coat"])*2.2), bd & (y < 0) & (z < 1.19) & (z > .93)); pk = np.exp(-((z-1.02)/.0016)**2)*((ax > .055) & (ax < .12) & (y < 0)); cc = cc*(1-.6*pk-.4*np.exp(-((ax-vv)/.002)**2)*(y < 0))[:, None]; c = np.where(coat[:, None], cc, c)
    c = c*fab[:, None]; col[t] = c[t]; sm[t] = .13
    if "pack" in pal:
        t = part == "Pack"; q = C(pal["pack"]); c = flat(q)*(1+.10*big+.10*(np.sin(x*2600)*np.sin(z*2600)))[:, None]; body = (y > .11) & (z > 1.0); zip_ = np.exp(-((y-.196)/.0022)**2)*(z > 1.06)+np.exp(-((z-1.205)/.0024)**2)*(y > .245)*(ax < .098); c = mix(c, flat(q*.35+.02), np.clip(zip_*body, 0, 1)*.9)
        c = mix(c, flat(q*1.5+.05), .5*np.exp(-((np.abs(y-.196)-.0058)/.0012)**2)*body*(z > 1.06)); c = mix(c, flat(q*.7), (1-body)*.8); c = mix(c, flat(q*1.8+.04), .6*(np.abs(ax-.0205-.09) < .0008)*(1-body)); col[t] = c[t]; sm[t] = .22
    t = part == "Legs"; c = flat(C(pal["low"]))*fab[:, None]
    if style not in LONG: c = c*(1-.25*np.exp(-((z-.050)/.0014)**2))[:, None]*(1+.10*np.exp(-((z-.80)/.10)**2)*(y > 0))[:, None]; c = c*(1-.22*np.exp(-(y/.0014)**2)*(ax > .09))[:, None]*(1+.10*np.exp(-((z-.62)/.12)**2)*(y < 0))[:, None]
    col[t] = c[t]; sm[t] = .13
    t = part == "Shoe"; th = .024 if style not in LONG else .015; c = mix(flat(C(pal["shoe"]))*(1+.10*big)[:, None], flat(C(pal["sole"])), step(th+.001, th-.001, z)); col[t] = c[t]; sm[t] = .30 if style not in LONG else .48
    if f: t = part == "Scarf"; c = flat(C(pal["scarf"]))*fab[:, None]; col[t] = c[t]; sm[t] = .16
    return np.clip(col*(.68+.32*ao)[:, None], 0, 1), sm

# ---------------------------------------------------------------- mesh, unwrap, bake, rig, export
def matfor(name):
    m = bpy.data.materials.new(name); m.use_nodes = True; return m
def decimated(o, target, name):
    c = o.copy(); c.data = o.data.copy(); c.name = name; bpy.context.collection.objects.link(c); m = c.modifiers.new("d", "DECIMATE"); m.ratio = min(1, target/tris(o)); m.use_collapse_triangulate = True
    pick(c); bpy.ops.object.modifier_apply(modifier="d"); c.data.shade_smooth(); return c
def doubled(me, n=1024):         # texels claimed by more than one triangle
    u = np.empty(len(me.loops)*2, np.float32); me.uv_layers.active.data.foreach_get("uv", u); u = u.reshape(-1, 2)*n-.5; hits = np.zeros((n, n), np.uint8)
    for p in me.polygons:
        a, b, c = u[p.loop_indices[0]], u[p.loop_indices[1]], u[p.loop_indices[2]]; D = (b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
        if abs(D) < 1e-6: continue
        x0, x1, y0, y1 = int(max(min(a[0], b[0], c[0]), 0)), int(min(max(a[0], b[0], c[0])+1, n-1)), int(max(min(a[1], b[1], c[1]), 0)), int(min(max(a[1], b[1], c[1])+1, n-1)); X, Y = np.meshgrid(np.arange(x0, x1+1), np.arange(y0, y1+1))
        w0 = ((b[1]-c[1])*(X-c[0])+(c[0]-b[0])*(Y-c[1]))/D; w1 = ((c[1]-a[1])*(X-c[0])+(a[0]-c[0])*(Y-c[1]))/D; hits[y0:y1+1, x0:x1+1] += (np.minimum(np.minimum(w0, w1), 1-w0-w1) > .02)
    return int((hits > 1).sum())
def build(style):
    bpy.ops.wm.read_factory_settings(use_empty=True); mats = {}; bare = style == "Casual"; veil = lambda p: scarf(p, style == "Dupatta")
    specs = [("Head", lambda p: head(p, FACE[style]), (-.102, -.125, 1.40), (.102, .125, 1.76), .0018, 3300), ("Hand", lambda p: hand(p, bare), None, None, .0024 if bare else .0018, 1900 if bare else 1300),
             ("Top", lambda p: top(p, style), (-.52, -.21, .47), (.52, .21, 1.53), .0042, 3300 if style != "Casual" else 2900), ("Legs", lambda p: legs(p, style), (-.23, -.16, .02), (.23, .18, 1.02), .0042, 1700), ("Shoe", lambda p: shoe(p, style), (-.16, -.21, -.008), (.16, .10, .14), .0030, 800)]
    if style in CUT: specs.append(("Hair", lambda p: hair(p, style), (-.112, -.125, 1.54), (.112, .145, 1.785), .0021, 1000))
    if style in VEIL: specs.append(("Scarf", veil, (-.25, -.21, .95), (.25, .20, 1.78), .0036, 2300))
    if style == "Casual": specs.append(("Pack", pack, (-.21, -.19, .97), (.21, .31, 1.52), .0038, 1300))
    high, low = {}, []
    for name, fn, lo, hi, h, target in specs:
        mats[name] = matfor(name); vs, fs, off = [], [], 0
        if name == "Hand": up = .40 if bare else .05; inn = .16 if bare else .075; boxes = [((W[0]-inn, W[1]-.12, W[2]-.21), (W[0]+.09, W[1]+.10, W[2]+up)), ((-W[0]-.09, W[1]-.12, W[2]-.21), (-W[0]+inn, W[1]+.10, W[2]+up))]
        elif name == "Shoe": boxes = [((.02, lo[1], lo[2]), hi), (lo, (-.02, hi[1], hi[2]))]
        else: boxes = [(lo, hi)]
        for l, u in boxes: v, q = field(fn, l, u, h); vs.append(v); fs.append(q.astype(np.int64)+off); off += len(v)
        v, f = np.concatenate(vs), np.concatenate(fs)
        if name in ("Head", "Hair") and (name == "Head" or style in VEIL):      # drop what hair or cloth hides
            q = v.T; keep = v[:, 2] > 1.405
            if style in CUT and name == "Head": keep &= thick(q, style) < .0072
            if style in VEIL: keep &= (veil(q) > -.010) & (v[:, 2] > 1.50)
            f = f[keep[f].all(1)]; used = np.unique(f); idx = np.full(len(v), -1); idx[used] = np.arange(len(used)); v, f = v[used], idx[f]
        o = newmesh("Hi"+name, v, f, mats[name]); m = o.modifiers.new("s", "SMOOTH"); m.factor = .5; m.iterations = 3 if h > .003 else 2; pick(o); bpy.ops.object.modifier_apply(modifier="s"); outward(o)
        high[name] = o; low.append(decimated(o, target, "Lo"+name)); print("PART", style, name, len(f), "quads ->", tris(low[-1]))
    mats["Eye"] = matfor("Eye"); vs, fs = [], []
    for s in (-1, 1):
        n0 = len(vs); R, seg, ring = .01255, 14, 5; vs.append((s*.0315, -.0665-R, 1.6345))
        for i in range(1, ring+1):
            a = i/ring*math.radians(78); vs += [(s*.0315+R*math.sin(a)*math.cos(2*math.pi*j/seg), -.0665-R*math.cos(a), 1.6345+R*math.sin(a)*math.sin(2*math.pi*j/seg)) for j in range(seg)]
        for j in range(seg):
            k = (j+1) % seg; fs.append((n0, n0+1+j, n0+1+k))
            for i in range(ring-1): fs.append((n0+1+i*seg+j, n0+1+(i+1)*seg+j, n0+1+(i+1)*seg+k, n0+1+i*seg+k))
    low.append(newmesh("LoEye", vs, fs, mats["Eye"]))    # wound so that the outside faces -Y
    if low[-1].data.polygons[0].normal.y > 0: low[-1].data.flip_normals()
    pick(*low); bpy.ops.object.join(); body = low[0]; body.name = "Body"; names = [m.name.split(".")[0] for m in body.data.materials]
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.mesh.quads_convert_to_tris(); bpy.ops.object.mode_set(mode="OBJECT"); best = None
    for angle in (62, 54, 46, 38, None):     # take the unwrap with the fewest pieces lying on top of each other
        if angle is None: angle = best[1]
        bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.smart_project(angle_limit=math.radians(angle), island_margin=.002, area_weight=.3, correct_aspect=True, scale_to_bounds=False); bpy.ops.object.mode_set(mode="OBJECT")
        o_ = doubled(body.data); best = min(best or (1e9, 0), (o_, angle))
        if o_ < 40: break
    print("UNWRAP angle", angle, "texels used twice", o_)
    me = body.data; uv = np.empty(len(me.loops)*2, np.float32); me.uv_layers.active.data.foreach_get("uv", uv); uv = uv.reshape(-1, 2); lt = np.array([p.loop_indices[:] for p in me.polygons]); pm = np.array([p.material_index for p in me.polygons]); lv = np.array([l.vertex_index for l in me.loops])
    co = cofs(me); nz = np.array([p.normal[:] for p in me.polygons])
    # more texture where people look; then repack with the relative sizes kept
    scale = {"Head": 2.1, "Eye": 2.6, "Hand": 1.15, "Hair": 1.2, "Shoe": 1.1, "Top": 1, "Legs": .85, "Scarf": 1, "Pack": .9}
    for i, n in enumerate(names): uv[lt[pm == i].ravel()] *= scale[n]
    me.uv_layers.active.data.foreach_set("uv", uv.ravel()); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, scale=True, margin=.0035, margin_method="ADD"); bpy.ops.object.mode_set(mode="OBJECT"); uv = np.empty(len(me.loops)*2, np.float32); me.uv_layers.active.data.foreach_get("uv", uv); uv = uv.reshape(-1, 2)
    # normal map from the full-detail shapes, one part at a time so that neighbours do not interfere
    img = bpy.data.images.new("Person%s_n" % style, TEX, TEX, is_data=True); img.generated_color = (.5, .5, 1, 1)
    if not FAST:
        sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 1
        for m in mats.values(): n = m.node_tree.nodes.new("ShaderNodeTexImage"); n.image = img; m.node_tree.nodes.active = n
        dup = body.copy(); dup.data = body.data.copy(); bpy.context.collection.objects.link(dup); pick(dup)
        bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.separate(type="MATERIAL"); bpy.ops.object.mode_set(mode="OBJECT"); parts = list(bpy.context.selected_objects)
        for o in parts:
            n = o.data.materials[o.data.polygons[0].material_index].name.split(".")[0]
            if n not in high: continue
            pick(o, high[n]); bpy.ops.object.bake(type="NORMAL", use_selected_to_active=True, cage_extrusion=.006, max_ray_distance=.014, normal_space="TANGENT", margin=8, use_clear=False)
        for o in parts: bpy.data.objects.remove(o)
    img.filepath_raw = os.path.join(OUT, "Person%s_n.png" % style); img.file_format = "PNG"; img.save()
    # soft contact shade, from rays off the simplified mesh
    bvh = BVHTree.FromPolygons([Vector(c) for c in co], lv[lt].tolist()); vn = np.empty(len(co)*3, np.float32); me.vertices.foreach_get("normal", vn); vn = vn.reshape(-1, 3); g = np.random.default_rng(3).normal(size=(40, 3)); g /= np.linalg.norm(g, axis=1)[:, None]; ao = np.ones(len(co))
    for i, (c, n) in enumerate(zip(co, vn)):
        c0 = Vector(c+n*.003); hit = 0; tot = 0
        for r in g:
            k = float(r@n); h = bvh.ray_cast(c0, Vector(r if k > 0 else -r), .16); k = abs(k); tot += k; hit += k*(1-h[3]/.16) if h[0] is not None else 0
        ao[i] = 1-hit/max(tot, 1e-6)
    # position of every texel, then paint every palette
    ids = np.full((TEX, TEX), -1, np.int32); pos = np.zeros((TEX, TEX, 3), np.float32); nor = np.zeros_like(pos); aot = np.ones((TEX, TEX), np.float32)
    for t in range(len(lt)):
        a, b, c = uv[lt[t]]*TEX-.5; lo_ = np.floor(np.minimum(np.minimum(a, b), c)-1).astype(int); hi_ = np.ceil(np.maximum(np.maximum(a, b), c)+1).astype(int); x0, y0 = np.maximum(lo_, 0); x1, y1 = np.minimum(hi_, TEX-1); D = (b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
        if x1 < x0 or y1 < y0 or abs(D) < 1e-9: continue
        X, Y = np.meshgrid(np.arange(x0, x1+1), np.arange(y0, y1+1)); w0 = ((b[1]-c[1])*(X-c[0])+(c[0]-b[0])*(Y-c[1]))/D; w1 = ((c[1]-a[1])*(X-c[0])+(a[0]-c[0])*(Y-c[1]))/D; w2 = 1-w0-w1; low3 = np.minimum(np.minimum(w0, w1), w2)
        q = (low3 >= -1e-4) | ((low3*math.sqrt(abs(D)) > -1.2) & (ids[y0:y1+1, x0:x1+1] < 0))
        if q.any(): yy, xx = Y[q], X[q]; w = np.stack([w0[q], w1[q], w2[q]], 1); vi = lv[lt[t]]; pos[yy, xx] = w@co[vi]; nor[yy, xx] = nz[t]; aot[yy, xx] = w@ao[vi]; ids[yy, xx] = pm[t]
    mask = ids >= 0; P, N, pt = pos[mask], nor[mask], np.array(names)[ids[mask]]; print("TEXTURE USED %.0f%%" % (100*mask.mean()))
    for j, pal in enumerate(PAL[style]):
        c, s = paint(P, N, pt, np.clip(aot[mask], 0, 1), style, pal); im = np.zeros((TEX, TEX, 4), np.float32); im[mask] = np.concatenate([c, s[:, None]], 1); done = mask.copy()
        for _ in range(6):       # bleed the edges outwards so mip levels stay clean
            acc, cnt = np.zeros_like(im), np.zeros((TEX, TEX), np.float32)
            for sh in ((0, 1), (0, -1), (1, 0), (-1, 0)): r = np.roll(done, sh, (0, 1)); acc += np.roll(im, sh, (0, 1))*r[..., None]; cnt += r
            new = (cnt > 0) & ~done; im[new] = acc[new]/cnt[new][:, None]; done |= new
        im[~done] = np.append(C(pal["top"]), .12); a = bpy.data.images.new("a", TEX, TEX, alpha=True); a.alpha_mode = "CHANNEL_PACKED"; a.pixels.foreach_set(im.ravel()); a.filepath_raw = os.path.join(OUT, "Person%s_%d.png" % (style, j)); a.file_format = "PNG"; a.save(); bpy.data.images.remove(a)
    # armature, weights, one material, lighter far version
    partv = np.empty(len(co), object)
    for t in range(len(lt)): partv[lv[lt[t]]] = names[pm[t]]
    arm = bpy.data.armatures.new("Rig"); rig = bpy.data.objects.new("Rig", arm); bpy.context.collection.objects.link(rig); pick(rig); bpy.ops.object.mode_set(mode="EDIT")
    for n, par, h, t in BONES: b = arm.edit_bones.new(n); b.head, b.tail = h, t; b.parent = arm.edit_bones[par] if par else None
    bpy.ops.object.mode_set(mode="OBJECT"); w = np.zeros((len(co), len(BONES)))
    for n in names: q = partv == n; w[q] = weights(co[q], n, style)
    for n, _, _, _ in BONES: body.vertex_groups.new(name=n)
    for b in range(len(BONES)):
        for i in np.nonzero(w[:, b] > .004)[0]: body.vertex_groups[b].add([int(i)], float(w[i, b]), "REPLACE")
    me.materials.clear(); me.materials.append(matfor("Person"+style)); me.polygons.foreach_set("material_index", [0]*len(me.polygons)); body.name = "LOD0"
    far = decimated(body, 2300, "LOD1"); farther = decimated(body, 700, "LOD2"); extra = []; cv = np.zeros((0, 3)); cf, cn, cu = [], np.zeros((0, 3)), np.zeros((0, 2))
    if style in CUT:             # loose strips of hair, near version only
        cv, cf, cn, cu = cards(style, 150 if style == "Dupatta" else 580); h = newmesh("Cards", cv, cf, matfor("PersonHair")); l = h.data.uv_layers.new(name=me.uv_layers.active.name); l.data.foreach_set("uv", cu.ravel()); h.data.normals_split_custom_set_from_vertices(cn.tolist())
        for n, _, _, _ in BONES: h.vertex_groups.new(name=n)
        h.vertex_groups["Head"].add(list(range(len(cv))), 1, "REPLACE"); extra.append(h); print("CARDS", tris(h))
    for o in (body, far, farther, *extra): o.parent = rig; m = o.modifiers.new("Armature", "ARMATURE"); m.object = rig
    pick(rig, body, far, farther, *extra)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "Person%s.fbx" % style), use_selection=True, object_types={"ARMATURE", "MESH"}, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", add_leaf_bones=False, bake_anim=False, mesh_smooth_type="FACE", use_tspace=False, path_mode="STRIP", use_mesh_modifiers=False)
    np.savez(os.path.join(PREV, "%s.npz" % style), co=co, tri=lv[lt], uv=uv[lt], w=w, bones=np.array([b[2] for b in BONES]), cv=cv, cf=np.array(cf), cn=cn, cu=cu); print("SAVED", style, "LOD0", tris(body), "LOD1", tris(far), "height", co[:, 2].max(), "low", co[:, 2].min())
strands(os.path.join(OUT, "PersonHair.png"))
for s in ONLY: build(s)
