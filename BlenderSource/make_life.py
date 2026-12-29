# Small animals for the campus: four kinds of bird, butterflies, a fallen leaf, two dogs and a cat.
# Writes one plain text file of meshes and one picture for all of them; LifeBuilder.cs reads both. Units are metres, axes are Unity's: x right, y up, z forward.
# blender --background --python make_life.py -- <folder for Life.txt and Life.png> [<folder for preview pictures>]
import bpy, sys, os, math
import numpy as np
from mathutils import Vector
args = sys.argv[sys.argv.index('--')+1:]; out = args[0]; prev = args[1] if len(args) > 1 else None
rng = np.random.default_rng(3); S = 1024; pic = np.ones((S, S, 3), np.float32)*.5; meshes = {}; joints = []      # pic[row from bottom, column]
def C(r, g, b): return np.array((r, g, b), np.float32)
def mix(a, b, k): k = np.clip(k, 0, 1)[..., None]; return a*(1-k)+b*k
def sm(a, b, x): t = np.clip((x-a)/(b-a), 0, 1); return t*t*(3-2*t)
def noise(h, w, cy, cx, seed=0):
    """Smooth noise 0..1 with cy by cx cells."""
    g = np.random.default_rng(seed).random((cy+2, cx+2)); y = np.linspace(0, cy, h, endpoint=False); x = np.linspace(0, cx, w, endpoint=False); i = y.astype(int); j = x.astype(int); f = (y-i)[:, None]; e = (x-j)[None, :]; f = f*f*(3-2*f); e = e*e*(3-2*e)
    a = g[np.ix_(i, j)]*(1-e)+g[np.ix_(i, j+1)]*e; b = g[np.ix_(i+1, j)]*(1-e)+g[np.ix_(i+1, j+1)]*e; return (a*(1-f)+b*f).astype(np.float32)
def cell(x, y, w, h): return dict(x=x, y=y, w=w, h=h)
def grid(c): return np.meshgrid((np.arange(c['w'])+.5)/c['w'], (np.arange(c['h'])+.5)/c['h'])
def paint(c, p): pic[c['y']:c['y']+c['h'], c['x']:c['x']+c['w']] = np.clip(p, 0, 1)
def uv(c, u, v): m = 2.0; return ((c['x']+m+(c['w']-2*m)*min(max(u, 0), 1))/S, (c['y']+m+(c['h']-2*m)*min(max(v, 0), 1))/S)

class M:
    def __init__(s): s.v = []; s.t = []; s.f = []
    def add(s, vs, ts, fs): b = len(s.v); s.v += [tuple(map(float, v)) for v in vs]; s.t += ts; s.f += [tuple(b+i for i in f) for f in fs]
def normals(m):
    v = np.array(m.v); n = np.zeros_like(v); f = np.array(m.f); c = np.cross(v[f[:, 1]]-v[f[:, 0]], v[f[:, 2]]-v[f[:, 0]]);
    for k in range(3): np.add.at(n, f[:, k], c)
    # points that sit in the same place share a normal, unless the faces are back to back
    key = {}
    for i, p in enumerate(v): key.setdefault(tuple(np.round(p, 5)), []).append(i)
    r = n.copy()
    for ids in key.values():
        for i in ids: r[i] = sum((n[j] for j in ids if np.dot(n[j], n[i]) > -.2*np.linalg.norm(n[j])*np.linalg.norm(n[i])), np.zeros(3))
    return r/np.maximum(np.linalg.norm(r, axis=1, keepdims=True), 1e-9)

def loft(m, rings, seg, tex, close=True):
    """rings: list of (centre, side vector, up vector, half width, half height, u). tex(u, h) gives the picture point; h is 0 below to 1 above.
    Faces are wound so that cross(b-a, c-a) points out, which is Unity's front."""
    vs, ts, fs = [], [], []
    for c, sd, up, a, b, u in rings:
        for k in range(seg):
            t = 2*math.pi*k/seg; vs.append(np.array(c)+np.array(sd)*(a*math.sin(t))+np.array(up)*(b*math.cos(t))); ts.append(tex(u, .5+.5*math.cos(t)))
    n = len(rings)
    def tri(a, b, c, mid):
        if np.dot(np.cross(vs[b]-vs[a], vs[c]-vs[a]), (vs[a]+vs[b]+vs[c])/3-mid) < 0: b, c = c, b
        fs.append((a, b, c))
    for i in range(n-1):
        mid = (np.array(rings[i][0])+np.array(rings[i+1][0]))/2
        for k in range(seg): a, b, c, d = i*seg+k, i*seg+(k+1) % seg, (i+1)*seg+(k+1) % seg, (i+1)*seg+k; tri(a, b, c, mid); tri(a, c, d, mid)
    if close:
        for i, o in ((0, rings[1]), (n-1, rings[n-2])):
            vs.append(np.array(rings[i][0])); ts.append(tex(rings[i][5], .5)); q = len(vs)-1; mid = np.array(o[0])
            for k in range(seg): tri(i*seg+k, i*seg+(k+1) % seg, q, mid)
    m.add(vs, ts, fs)
def sheet(m, pts, ts, faces):
    """Flat part seen from both sides: every face twice, on its own points."""
    p = [np.array(q, float) for q in pts]
    m.add(p, list(ts), [tuple(f) for f in faces]); m.add(p, list(ts), [(f[0], f[2], f[1]) for f in faces])

# ------------------------------------------------------------ birds
def bird(name, row, L, span, legs, stout, beak, colour, wingpaint, tail=.30, fan=.11, thick=1.0):
    body, fold, wing = cell(0, row*128, 256, 128), cell(256, row*128, 256, 128), cell(512, row*128, 384, 128); bt = lambda u, h: uv(body, u, h)
    u, h = grid(body); paint(body, colour(u, h)); u, h = grid(fold); paint(fold, wingpaint(u, h, True)); u, h = grid(wing); paint(wing, wingpaint(u, h, False))
    # along the body: share of length, half width, half height
    P = [(.24, .020, .014), (.31, .045, .040), (.41, .088, .082), (.51, .118, .116), (.60, .122, .124), (.68, .104, .112), (.745, .076, .086), (.795, .068, .076), (.84, .070, .076), (.878, .056, .058), (.902, .030, .032)]
    head = .745
    def spine(perched):
        """Centre line as (along, y, z) with the direction there."""
        pts = []; y = z = 0; last = .24
        for t in np.linspace(.24, 1, 60):
            if perched: a = 30+18*sm(.62, .74, t)-52*sm(.76, .86, t)
            else: a = 4+10*sm(.66, .76, t)-20*sm(.78, .86, t)
            a = math.radians(a); y += (t-last)*math.sin(a); z += (t-last)*math.cos(a); last = t; pts.append((t, y, z, a))
        pts = np.array(pts); return lambda t: [np.interp(t, pts[:, 0], pts[:, k]) for k in (1, 2, 3)]
    for perched in (True, False):
        m = M(); sp = spine(perched); y0, z0, _ = sp(.52); lift = (legs+.10*stout if perched else 0)
        def at(t, dx=0, dy=0): y, z, a = sp(t); return np.array((dx*L, (y-y0+lift+dy*math.cos(a))*L, (z-z0-dy*math.sin(a))*L))
        def ring(t, w, q, shift=0): a = sp(t)[2]; return (at(t, 0, shift), (1, 0, 0), (0, math.cos(a), -math.sin(a)), w*L, q*L, t)
        loft(m, [ring(t, w*stout*thick, q*stout) for t, w, q in P], 8, bt)
        b0, bend, deep = beak; loft(m, [ring(.89, deep*.8, deep), ring(.89+(1-.89)*.5*b0, deep*.55, deep*.72, .004), ring(.89+(1-.89)*b0, .002, .002, -bend)], 5, bt)
        # tail: a flat fan
        a = sp(.26)[2]; w = fan*(.55 if perched else 1.15); r = at(.30, 0, .012); back = -np.array((0, math.sin(a*.5), math.cos(a*.5)))*tail*L; sd = np.array((L, 0, 0)); dn = np.array((0, -.006*L, 0))
        pts = [r-sd*.035, r+sd*.035, r+back*.6-sd*w*.75, r+back*.6+dn*0, r+back*.6+sd*w*.75, r+back*.96-sd*w, r+back*1.02+dn*0, r+back*.96+sd*w]
        sheet(m, pts, [bt(.29, .55), bt(.29, .62), bt(.12, .45), bt(.12, .6), bt(.12, .75), bt(.01, .4), bt(.01, .6), bt(.01, .8)], [(0, 1, 3), (0, 3, 2), (1, 4, 3), (2, 3, 6), (2, 6, 5), (3, 4, 7), (3, 7, 6)])
        if perched:
            for s in (-1, 1):   # folded wing: a thin shell lying on the flank, its tip past the root of the tail
                R = []
                for t, dy, hh, off in ((.70, .015, .012, .070), (.655, .012, .052, .102), (.57, .015, .078, .122), (.47, .022, .076, .114), (.37, .030, .055, .080), (.27, .034, .032, .046), (.17, .030, .010, .026)):
                    ang = sp(max(t, .24))[2]; q = at(max(t, .24), 0, dy) + (0 if t >= .24 else back/np.linalg.norm(back)*(.24-t)*L); R.append((q+np.array((s*off*stout*thick*L, 0, 0)), (1, 0, 0), (-s*.35, math.cos(ang), -math.sin(ang)), .010*L, hh*stout*L, 1-(t-.17)/.53))
                loft(m, R, 6, lambda k, v: uv(fold, k, v))
                foot = at(.50, s*.045*stout, 0); foot[1] = 0; hip = at(.50, s*.05*stout, -.095*stout); knee = (foot+hip)/2+np.array((0, 0, -.012*L)); g = lambda k, v: bt(.985, .04)
                loft(m, [(hip, (1, 0, 0), (0, 0, 1), .012*L, .012*L, 0), (knee, (1, 0, 0), (0, 0, 1), .008*L, .008*L, 0), (foot, (1, 0, 0), (0, 0, 1), .008*L, .008*L, 0)], 4, g, False)
                for tz, tx in ((.055, 0), (.045, .025), (.045, -.025), (-.03, 0)): e = foot+np.array((tx*L, .002, tz*L)); q = foot+np.array((0, .004*L+.002, 0)); w = np.array((.006*L, 0, 0)); sheet(m, [q-w, q+w, e+w*.4, e-w*.4], [g(0, 0)]*4, [(0, 1, 2), (0, 2, 3)])
        meshes[name+('Perched' if perched else 'Flying')] = m
    # wing in two hinged parts, reaching along +x from the hinge. Same shape and colour on both sides, so turning it over makes the other wing
    half = span/2-.05*L; arm = half*.42; hand = half-arm; ch = .30*L*wingw[name]
    def part(n, stations, x0, w):
        m = M(); pts, ts, fs = [], [], []
        for x, lead, trail in stations:
            for k in range(4): f = k/3; z = lead+(trail-lead)*f; pts.append((x*w, .035*ch*math.sin(math.pi*min(f*1.6, 1)), z*ch)); ts.append(uv(wing, (x0+x*w)/half, 1-(.5-z*.62)))
        for i in range(len(stations)-1):
            for k in range(3): a, b, c, d = i*4+k, i*4+k+1, i*4+k+5, i*4+k+4; fs += [(a, c, b), (a, d, c)]
        sheet(m, pts, ts, fs); meshes[name+n] = m
    pt = pointed[name]; part('Arm', [(0, .42, -.62), (.5, .50, -.58), (1, .56, -.52)], 0, arm); part('Hand', [(0, .56, -.52), (.35, .50, -.44), (.68, .28-.10*pt, -.34-.06*pt), (.88, .02-.16*pt, -.32-.08*pt), (1, -.20-.2*pt, -.30-.2*pt)], arm, hand)
    joints.append((name, arm, .052*L*stout, .04*L*stout, .12*L))
wingw = dict(Crow=1.02, Pigeon=.92, Myna=1.0, Sparrow=1.05); pointed = dict(Crow=0, Pigeon=1, Myna=.6, Sparrow=.3)
def eye(p, u, h, r=.016, at=(.862, .60), white=None):
    d = np.hypot((u-at[0])*2, (h-at[1])*.55*1.2)
    if white is not None: p = mix(p, white, 1-sm(r*1.5, r*2.1, d))
    p = mix(p, C(.01, .01, .01), 1-sm(r*.8, r*1.15, d)); g = np.hypot((u-at[0]-.004)*2, (h-at[1]-.018)*.66); return mix(p, C(.8, .8, .8), 1-sm(r*.2, r*.35, g))
def barbs(u, h, n=0): return .86+.28*noise(*u.shape, 40, 30, 5+n)
def quills(u, h, folded, k=.16):
    """Edges of flight feathers: along the wing when folded, across it when spread."""
    f = (h*7+u*1.2) if folded else (u*15+(1-h)*2.4*u); e = np.abs(f % 1-.5)*2; amt = sm(.1, .5, u) if folded else sm(.62, .40, h); return 1-k*2*sm(.72, 1, e)*amt
def crow(u, h):
    p = mix(C(.030, .031, .036), C(.20, .185, .175), sm(.63, .71, u)*(1-sm(.80, .835, u))); p = mix(p, C(.11, .10, .10), sm(.40, .60, u)*(1-sm(.63, .70, u))*(1-sm(.25, .5, h))); p = p*barbs(u, h)[..., None]; p = mix(p, C(.035, .034, .034), sm(.895, .905, u)); return eye(p, u, h)
def crow_w(u, h, folded): return (C(.032, .034, .042)*(quills(u, h, folded, .22)*barbs(u, h, 1))[..., None])*1.1
def myna(u, h):
    p = mix(C(.24, .135, .075), C(.035, .030, .030), sm(.66, .72, u)); p = mix(p, C(.60, .56, .50), (1-sm(.36, .46, u))*(1-sm(.40, .55, h))*sm(.22, .28, u)); p = mix(p, C(.04, .035, .03), 1-sm(.20, .24, u)); p = mix(p, C(.85, .83, .78), 1-sm(.035, .05, u)); p = p*barbs(u, h, 2)[..., None]
    p = mix(p, C(.86, .60, .04), 1-sm(.020, .030, np.hypot(u-.876, (h-.58)*.30))); p = mix(p, C(.88, .62, .06), sm(.892, .90, u)); return eye(p, u, h, .013)
def myna_w(u, h, folded):
    p = C(.20, .115, .065)*np.ones(u.shape+(1,), np.float32)
    if folded: p = mix(p, C(.035, .028, .025), sm(.45, .62, u)); p = mix(p, C(.85, .84, .80), sm(.40, .47, u)*(1-sm(.54, .60, u))*(1-sm(.22, .34, h)))
    else: p = mix(p, C(.035, .028, .025), np.maximum(sm(.5, .62, u), sm(.45, .30, h)*.7)); p = mix(p, C(.88, .87, .84), sm(.48, .54, u)*(1-sm(.76, .82, u))*sm(.78, .70, h)*sm(.25, .34, h))
    return p*(quills(u, h, folded)*barbs(u, h, 3))[..., None]
def sparrow(u, h):
    st = noise(*u.shape, 5, 14, 9); p = mix(C(.44, .40, .35), C(.33, .20, .11), sm(.52, .70, h)); p = mix(p, C(.09, .06, .04), sm(.55, .75, st)*sm(.6, .75, h)*(1-sm(.68, .74, u)))
    p = mix(p, C(.30, .28, .27), sm(.80, .83, u)*sm(.64, .74, h)); p = mix(p, C(.30, .12, .05), sm(.70, .76, u)*(1-sm(.85, .87, u))*sm(.50, .60, h)*(1-sm(.80, .9, h))); p = mix(p, C(.60, .57, .52), sm(.76, .80, u)*(1-sm(.88, .89, u))*(1-sm(.44, .54, h))); p = mix(p, C(.03, .025, .02), sm(.70, .78, u)*(1-sm(.20, .30, h)))
    p = mix(p, C(.20, .14, .09), 1-sm(.24, .28, u)); p = p*barbs(u, h, 4)[..., None]; p = mix(p, C(.09, .08, .07), sm(.892, .902, u)); return eye(p, u, h, .016)
def sparrow_w(u, h, folded):
    p = C(.27, .155, .085)*np.ones(u.shape+(1,), np.float32); q = noise(*u.shape, 7, 12, 12); p = mix(p, C(.07, .05, .035), sm(.5, .72, q)); bar = sm(.24, .27, u)*(1-sm(.31, .34, u)) if folded else sm(.55, .59, h)*(1-sm(.64, .68, h))*(1-sm(.5, .6, u)); return mix(p, C(.70, .66, .58), bar*.9)*(quills(u, h, folded, .22))[..., None]
def pigeon(u, h):
    p = mix(C(.36, .39, .44), C(.13, .145, .18), sm(.60, .74, u)); sheen = sm(.64, .70, u)*(1-sm(.79, .82, u)); p = mix(p, C(.06, .22, .16), sheen*sm(.35, .6, h)*.8); p = mix(p, C(.24, .10, .22), sheen*(1-sm(.30, .50, h))*.8); p = mix(p, C(.05, .055, .065), 1-sm(.05, .09, u)); p = mix(p, C(.07, .075, .09), (1-sm(.04, .07, u)))
    p = p*barbs(u, h, 6)[..., None]; p = mix(p, C(.10, .09, .09), sm(.893, .902, u)); p = mix(p, C(.72, .70, .68), (1-sm(.008, .014, np.hypot(u-.905, (h-.72)*.3)))); p = mix(p, C(.50, .12, .10), sm(.965, .975, u)*(1-sm(.06, .10, h))); return eye(p, u, h, .012, white=C(.75, .28, .05))
def pigeon_w(u, h, folded):
    p = C(.42, .45, .50)*np.ones(u.shape+(1,), np.float32)
    if folded: d = u+.18*(h-.5); p = mix(p, C(.05, .05, .06), sm(.40, .43, d)*(1-sm(.48, .51, d))+sm(.56, .58, d)*(1-sm(.63, .65, d))); p = mix(p, C(.10, .11, .13), sm(.72, .84, u))
    else: p = mix(p, C(.07, .07, .08), (sm(.22, .25, h)*(1-sm(.31, .34, h))+sm(.40, .43, h)*(1-sm(.48, .51, h)))*(1-sm(.42, .50, u))); p = mix(p, C(.12, .13, .15), sm(.62, .95, u)*.8); p = mix(p, C(.12, .13, .15), sm(.18, .10, h))
    return p*(quills(u, h, folded)*barbs(u, h, 7))[..., None]
bird('Crow', 0, .43, .84, .17, .92, (1, .030, .032), crow, crow_w)
bird('Pigeon', 1, .34, .66, .11, 1.12, (.62, .012, .020), pigeon, pigeon_w)
bird('Myna', 2, .245, .42, .19, 1.02, (.80, .008, .022), myna, myna_w)
bird('Sparrow', 3, .160, .25, .13, 1.18, (.62, .010, .034), sparrow, sparrow_w)

# ------------------------------------------------------------ butterflies and leaf
def flutter(name, c, base, edge, spot):
    u, h = grid(c); r = np.hypot(u, (h-.5)*1.1); p = mix(base, edge, sm(.70, .92, r+.10*noise(c['h'], c['w'], 9, 9, 4))); vein = np.abs((np.arctan2(h-.5, u+.02)*5.5) % 1-.5)*2; p = mix(p, edge, sm(.86, 1, vein)*.55); p = mix(p, spot, 1-sm(.045, .07, np.hypot(u-.66, h-.72))); p = mix(p, edge, 1-sm(.03, .05, u)); paint(c, p)
    # fore wing and hind wing as one outline, hinge along z at x = 0, plus half of the body
    line = [(0, .10), (.35, .46), (.75, .78), (1, .80), (.93, .42), (.66, .10), (.78, -.16), (.72, -.50), (.42, -.70), (.14, -.52), (0, -.22)]; k = .034; m = M(); mid = (.30, .02); pts = [(mid[0]*k, .0012, mid[1]*k)]+[(x*k, .0012 if 0 < x < .9 else 0, z*k) for x, z in line]; ts = [uv(c, mid[0], .5+mid[1]*.6)]+[uv(c, x, .5+z*.6) for x, z in line]
    sheet(m, pts, ts, [(0, i, i % len(line)+1) for i in range(1, len(line)+1)]); d = uv(c, .005, .5); loft(m, [((0, 0, z*k), (1, 0, 0), (0, 1, 0), w*k, w*k, 0) for z, w in ((-.55, .015), (-.2, .05), (.15, .07), (.32, .05), (.42, .01))], 4, lambda a, b: d); meshes[name] = m
flutter('ButterflyA', cell(896, 0, 128, 128), C(.90, .88, .62), C(.10, .08, .05), C(.12, .10, .06)); flutter('ButterflyB', cell(896, 128, 128, 128), C(.86, .33, .05), C(.06, .035, .03), C(.95, .92, .88))
c = cell(896, 256, 128, 128); u, h = grid(c); p = mix(C(.50, .36, .10), C(.36, .20, .07), noise(128, 128, 6, 6, 8)); p = mix(p, C(.44, .45, .13), sm(.55, .8, noise(128, 128, 3, 3, 2))*.6); p = mix(p, C(.62, .50, .26), 1-sm(.012, .03, np.abs(h-.5))); vein = np.abs(((u-np.abs(h-.5)*.9)*8) % 1-.5)*2; paint(c, mix(p, C(.60, .47, .22), sm(.86, 1, vein)*.5))
m = M(); a = [(0, 0), (.12, .09), (.35, .19), (.62, .17), (.85, .07), (1, 0)]; k = .085; pts, ts = [], []
for x, w in a:
    for s in (-1, 0, 1): pts.append((s*w*k, (.10*math.sin(x*3)+abs(s)*w*.45)*k, (x-.5)*k)); ts.append(uv(c, x, .5+s*w*1.9))
sheet(m, pts, ts, [f for i in range(5) for f in ((i*3, i*3+1, i*3+4), (i*3, i*3+4, i*3+3), (i*3+1, i*3+2, i*3+5), (i*3+1, i*3+5, i*3+4))]); meshes['Leaf'] = m

# ------------------------------------------------------------ dogs and cat: balls and limbs melted together, then coloured from above or from the side
def animal(name, limbs, ears, c, colour, top, voxel, faces, smooth=8):
    """limbs: chains of (x, y, z, r) in Unity axes. The melted skin is mapped flat onto one square of the picture."""
    bpy.ops.wm.read_factory_settings(use_empty=True); vs, fs = [], []
    ball = [(math.sin(a)*math.cos(b), math.sin(a)*math.sin(b), math.cos(a)) for a in np.linspace(0, math.pi, 9)[1:-1] for b in np.linspace(0, 2*math.pi, 12, endpoint=False)]
    import bmesh; bm = bmesh.new()
    def add(x, y, z, r, sq=(1, 1, 1)): g = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1)['verts']; [setattr(q, 'co', Vector((x+q.co.x*r*sq[0], y+q.co.y*r*sq[1], z+q.co.z*r*sq[2]))) for q in g]
    for ch in limbs:
        for i in range(len(ch)-1):
            a, b = np.array(ch[i]), np.array(ch[i+1]); n = max(1, int(np.linalg.norm(a[:3]-b[:3])/(min(a[3], b[3])*.35)))
            for k in range(n+(i == len(ch)-2)): add(*(a+(b-a)*k/n))
    me = bpy.data.meshes.new('a'); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new('a', me); bpy.context.collection.objects.link(o); bpy.context.view_layer.objects.active = o; o.select_set(True)
    r = o.modifiers.new('r', 'REMESH'); r.mode = 'VOXEL'; r.voxel_size = voxel; s = o.modifiers.new('s', 'SMOOTH'); s.factor = .5; s.iterations = smooth
    n = len(o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh().polygons)*2; d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, faces/n); q = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); q.calc_loop_triangles()
    V = np.array([v.co[:] for v in q.vertices]); F = np.array([t.vertices[:] for t in q.loop_triangles]); print(name, len(V), 'points', len(F), 'triangles')
    for e in ears:      # thin cones, hollow side forward
        root, tip, wide, deep = [np.array(k, float) for k in e]; base = len(V); V = np.vstack([V, [root+wide, root-wide, root+deep, tip, root-deep*.6]]); F = np.vstack([F, np.array([(0, 2, 3), (2, 1, 3), (1, 4, 3), (4, 0, 3)])+base])
    if np.sum(np.einsum('ij,ij->i', V[F[:, 0]], np.cross(V[F[:, 1]], V[F[:, 2]]))) < 0: F = F[:, [0, 2, 1]]
    lo, hi = V.min(0), V.max(0); u, h = grid(c); A, B = (2, 0) if top else (2, 1); paint(c, colour(lo[A]+u*(hi[A]-lo[A]), lo[B]+h*(hi[B]-lo[B])))
    m = M(); m.add(V, [uv(c, (v[A]-lo[A])/(hi[A]-lo[A]), (v[B]-lo[B])/(hi[B]-lo[B])) for v in V], [tuple(map(int, f)) for f in F]); meshes[name] = m
def fur(z, y, n, seed): return .82+.36*noise(z.shape[0], z.shape[1], 60, 40, seed)*(.6+.8*noise(z.shape[0], z.shape[1], n, n, seed+1))
def dot(z, y, at, r): return 1-sm(r*.8, r*1.15, np.hypot(z-at[0], y-at[1]))
both = lambda ch: [ch, [(-x, y, z, r) for x, y, z, r in ch]]

# village dog, lying on its chest with the head up. z forward, ground at y = 0
dog = [[(0, .150, -.30, .110), (0, .170, -.14, .118), (0, .185, .04, .128), (0, .190, .17, .122), (0, .235, .245, .088), (0, .335, .300, .060), (0, .412, .335, .062), (0, .418, .365, .060)], [(0, .405, .375, .048), (0, .392, .430, .036), (0, .388, .478, .028)], [(0, .100, -.36, .040), (.06, .035, -.46, .026), (.15, .022, -.48, .020), (.24, .018, -.42, .013)]]
dog += both([(.090, .170, .17, .062), (.120, .085, .075, .044), (.105, .036, .17, .034), (.095, .030, .33, .029), (.092, .030, .405, .034)]) + both([(.085, .150, -.27, .092), (.135, .115, -.16, .072), (.155, .062, -.12, .044), (.160, .036, -.20, .032), (.158, .030, -.10, .030), (.158, .030, -.055, .032)])
ears = [((s*.045, .452, .325), (s*.074, .520, .312), (s*.024, -.012, -.006), (0, .004, .026)) for s in (-1, 1)]
def dogc(z, y):
    p = mix(C(.60, .42, .24), C(.50, .32, .16), sm(.10, .30, y)); p = mix(p, C(.76, .66, .52), (1-sm(.045, .10, y))*.8); p = mix(p, C(.78, .69, .56), sm(.20, .27, z)*(1-sm(.25, .34, y))*.75); p = p*fur(z, y, 9, 21)[..., None]; p = mix(p, C(.16, .11, .08), sm(.430, .475, z)*.75*(y > .3)); p = mix(p, C(.30, .20, .13), sm(.455, .50, y)*.7)
    p = mix(p, C(.02, .02, .02), dot(z, y, (.500, .396), .014)); p = mix(p, C(.05, .03, .02), dot(z, y, (.406, .430), .0075)); return mix(p, C(.10, .07, .05), ((np.abs(y-.374) < .004) & (z > .425))*.8)
animal('DogResting', dog, ears, cell(0, 512, 384, 384), dogc, False, .0125, 1500)

# dog asleep on its side, coloured from above
flat = [[(-.02, .100, -.30, .098), (.01, .108, -.12, .106), (.01, .118, .06, .118), (.00, .112, .17, .108), (.00, .085, .29, .074), (.01, .070, .39, .066), (.012, .068, .42, .062)], [(.03, .062, .445, .046), (.07, .052, .492, .034), (.095, .046, .525, .026)], [(-.08, .075, -.37, .034), (-.15, .028, -.44, .022), (-.19, .018, -.54, .017), (-.17, .014, -.62, .010)],
        [(.04, .085, .17, .054), (.15, .050, .15, .036), (.25, .032, .20, .027), (.36, .026, .24, .023), (.41, .024, .25, .027)], [(.04, .130, .13, .050), (.14, .120, .08, .036), (.24, .070, .10, .027), (.35, .036, .13, .022), (.40, .028, .14, .026)],
        [(.02, .080, -.28, .080), (.13, .060, -.22, .050), (.21, .034, -.31, .030), (.33, .026, -.35, .022), (.39, .024, -.33, .026)], [(.02, .130, -.27, .078), (.13, .125, -.18, .048), (.21, .080, -.26, .030), (.32, .046, -.28, .022), (.38, .034, -.26, .026)]]
def flatc(z, x):
    p = mix(C(.68, .60, .48), C(.34, .22, .13), sm(.10, .02, x+.02*np.sin(z*30))); p = mix(p, C(.72, .66, .56), sm(.20, .32, x)); p = mix(p, C(.10, .075, .06), sm(.45, .72, noise(*z.shape, 4, 5, 31))*sm(.08, .02, x)*(np.abs(z) < .3)); p = p*fur(z, x, 8, 23)[..., None]; p = mix(p, C(.03, .025, .02), dot(z, x, (.540, .110), .016)); return mix(p, C(.05, .035, .03), (np.abs(x-.045-(z-.43)*.7) < .003)*(np.abs(z-.432) < .011)*.8)
animal('DogAsleep', flat, [((-.022, .118, .402), (-.105, .128, .368), (0, .004, .028), (.012, .012, 0))], cell(384, 512, 384, 384), flatc, True, .0125, 1300)

# cat sitting low with its paws tucked in and the tail round the side
cat = [[(0, .080, -.135, .070), (0, .092, -.06, .076), (0, .098, .03, .072), (0, .100, .085, .060), (0, .135, .125, .044), (0, .178, .150, .047), (0, .180, .160, .046)], [(0, .168, .190, .022), (0, .166, .200, .018)], [(.03, .040, -.19, .022), (.095, .020, -.17, .018), (.125, .018, -.08, .017), (.115, .018, .02, .016), (.080, .018, .09, .013)]]
cat += both([(.040, .070, -.11, .058), (.066, .045, -.05, .036), (.060, .018, -.02, .018)]) + both([(.038, .070, .08, .034), (.040, .026, .10, .022), (.026, .018, .135, .019)])
def catc(z, y):
    w = np.sin(z*165+y*50+6*noise(*z.shape, 6, 6, 41)); p = mix(C(.62, .36, .15), C(.44, .20, .06), sm(.1, .8, w)*sm(.04, .08, y)); p = mix(p, C(.82, .72, .58), (1-sm(.03, .06, y))*.8); p = mix(p, C(.84, .75, .62), sm(.085, .11, z)*(1-sm(.12, .16, y))*.8); p = p*fur(z, y, 9, 25)[..., None]
    p = mix(p, C(.84, .76, .66), sm(.182, .198, z)*(1-sm(.170, .182, y))*.8); p = mix(p, C(.55, .22, .18), dot(z, y, (.217, .174), .006)); p = mix(p, C(.55, .60, .12), dot(z, y, (.188, .192), .0085)); return mix(p, C(.01, .01, .01), dot(z, y, (.190, .192), .0045))
animal('CatResting', cat, [((s*.030, .212, .148), (s*.040, .258, .146), (s*.018, -.006, -.004), (0, .002, .016)) for s in (-1, 1)], cell(768, 512, 256, 256), catc, False, .0075, 1100, 6)

# ------------------------------------------------------------ files
os.makedirs(out, exist_ok=True)
with open(os.path.join(out, 'Life.txt'), 'w', newline='\n') as f:
    for j in joints: f.write('kind %s %.4f %.4f %.4f %.4f\n' % j)      # elbow distance, then the shoulder
    for n, m in meshes.items():
        nn = normals(m); f.write(f'mesh {n} {len(m.v)} {len(m.f)}\n'); print(n, len(m.v), len(m.f))
        for v, k, t in zip(m.v, nn, m.t): f.write(' '.join(f'{x:.5g}' for x in (*v, *k, *t))+'\n')
        for t in m.f: f.write('%d %d %d\n' % t)
bpy.ops.wm.read_factory_settings(use_empty=True)
im = bpy.data.images.new('Life', S, S, alpha=False); srgb = np.where(pic <= .0031308, pic*12.92, 1.055*np.maximum(pic, 1e-6)**(1/2.4)-.055) if False else pic**(1/2.2)
im.pixels.foreach_set(np.dstack([srgb, np.ones((S, S), np.float32)]).astype(np.float32).ravel()); im.filepath_raw = os.path.join(out, 'Life.png'); im.file_format = 'PNG'; im.save()
if not prev: sys.exit()

# ------------------------------------------------------------ preview
sc = bpy.context.scene; sc.render.engine = 'BLENDER_EEVEE'; sc.render.resolution_x, sc.render.resolution_y = 1400, 800; sc.view_settings.view_transform = 'Standard'
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.55, .65, .8, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .7
l = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); l.data.energy = 3; l.data.angle = .02; l.rotation_euler = (.7, .3, .5); bpy.context.collection.objects.link(l)
mt = bpy.data.materials.new('m'); mt.use_nodes = True; nt = mt.node_tree; tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = bpy.data.images.load(os.path.join(out, 'Life.png')); b = nt.nodes['Principled BSDF']; nt.links.new(tx.outputs[0], b.inputs['Base Color']); b.inputs['Roughness'].default_value = .75; mt.use_backface_culling = True
gm = bpy.data.materials.new('g'); gm.use_nodes = True; gm.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.32, .33, .27, 1)
def show(n, at, yaw=0, scale=1, roll=0):
    from mathutils import Matrix, Euler
    m = meshes[n]; me = bpy.data.meshes.new(n); me.from_pydata([(-v[0], -v[2], v[1]) for v in m.v], [], [(a, c, b) for a, b, c in m.f]); lay = me.uv_layers.new(); nn = normals(m)
    for q in me.loops: lay.data[q.index].uv = m.t[q.vertex_index]
    me.normals_split_custom_set_from_vertices([(-k[0], -k[2], k[1]) for k in nn]); me.materials.append(mt); o = bpy.data.objects.new(n, me); o.matrix_world = Matrix.Translation(at) @ Euler((0, 0, yaw)).to_matrix().to_4x4() @ Euler((0, roll, 0)).to_matrix().to_4x4() @ Matrix.Scale(scale, 4); bpy.context.collection.objects.link(o); return o
cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); bpy.context.collection.objects.link(cam); sc.camera = cam
def shot(name, loc, at, lens=50): cam.location = loc; cam.data.lens = lens; cam.rotation_euler = (Vector(at)-Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); sc.render.filepath = os.path.join(prev, name); bpy.ops.render.render(write_still=True)
me = bpy.data.meshes.new('floor'); me.from_pydata([(-30, -30, 0), (30, -30, 0), (30, 30, 0), (-30, 30, 0)], [], [(0, 1, 2, 3)]); me.materials.append(gm); bpy.context.collection.objects.link(bpy.data.objects.new('floor', me))
K = [('Crow', .43, .92, .84), ('Pigeon', .34, 1.12, .66), ('Myna', .245, 1.02, .42), ('Sparrow', .16, 1.18, .25)]
for i, (n, L, st, span) in enumerate(K):
    show(n+'Perched', (i*.42, 0, 0), 1.2); arm = (span/2-.05*L)*.42; y = 1.2+i*.05; q = Vector((i*.75-.5, 6, 1.2)); show(n+'Flying', q)
    for s in (1, -1):       # as Birds.cs poses them: shoulder, then elbow; the left wing is the right one turned over
        f, g = math.radians(18), math.radians(4); sh = q+Vector((-s*.052*L*st, -.12*L, .04*L*st)); roll = f if s > 0 else math.pi-f; show(n+'Arm', sh, 0, 1, roll); el = sh+Vector((-s*math.cos(f)*arm, 0, math.sin(f)*arm)); show(n+'Hand', el, 0, 1, g if s > 0 else math.pi-g)
show('DogResting', (0, 12, 0), 1.0); show('DogAsleep', (1.0, 12, 0), 1.2); show('CatResting', (1.75, 11.9, 0), 1.0)
for i, n in enumerate(('ButterflyA', 'ButterflyB')):
    for s in (1, -1): show(n, (i*.12, 18, .05), .4, 1, .5 if s > 0 else math.pi-.5)
show('Leaf', (.25, 18, .01), 1)
shot('perched.png', (.62, -1.7, .45), (.62, 0, .10), 36); shot('flying.png', (.6, 4.0, 2.0), (.6, 5.95, 1.2), 42); shot('pets.png', (.8, 10.0, .75), (.85, 12, .15), 45); shot('small.png', (.12, 17.6, .25), (.12, 18, .03), 50)
