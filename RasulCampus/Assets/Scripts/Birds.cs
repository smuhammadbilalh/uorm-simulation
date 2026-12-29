using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// Small life: flocks that circle, land, peck and fly up when disturbed; butterflies at flower beds; falling leaves; dust; sleeping dogs and cats.
/// Everything that moves is drawn as instances of a few shared meshes, without game objects. Filled in by LifeBuilder.
public class Birds : MonoBehaviour
{
    /// One kind of bird. `arm` is the distance from shoulder to elbow, `flap` the wing beats per second, `shy` the distance in metres at which it flies up.
    [Serializable] public class Kind { public string name; public Mesh perched, flying, arm, hand; public float elbow; public Vector3 shoulder; public float flap = 5, speed = 9, shy = 6, radius = 22, height = 14; public bool hops; }
    /// Places that were checked in the editor to be level and free, one per bird.
    [Serializable] public class Spot { public Vector3[] at; }
    [Serializable] public class Flock { public int kind, count; public Vector3 home; public float height; public Spot[] spots; }

    public Kind[] kinds = new Kind[0]; public Flock[] flocks = new Flock[0]; public Material coat;
    public Mesh butterflyA, butterflyB, leaf;
    public Vector3[] flowers = new Vector3[0];
    /// x, z of the trunk, height of the crown in y, reach of the crown in w.
    public Vector4[] trees = new Vector4[0];
    public ParticleSystem[] dust = new ParticleSystem[0];
    public Transform[] sleepers = new Transform[0];

    /// Raised when a flock flies up: where, and the kind's name. Ambience answers with wing beats and calls.
    public static event Action<Vector3, string> Startled;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => Startled = null;

    enum Doing { Flying, Landing, Standing }
    class Bird { public Doing doing; public Vector3 pos, vel, spot, goal, own; public float yaw, turn, roll, beat, power, wait, act, pitch, peck, size; }
    class Group { public Flock f; public Kind k; public Bird[] birds; public Doing doing; public float clock, angle, check, sway; public int spot = -1; public bool roosting; public Vector3 centre; }
    class Flutter { public Vector3 pos, vel, goal; public float beat, sit, size, yaw, seed; public bool second; }
    class Fall { public Vector3 pos; public float floor, wait, seed, yaw, lie; public bool down; }

    const int Most = 96; const float Near = 170;
    Group[] groups; Flutter[] flutters; Fall[] falls; Matrix4x4[][] perched, flying, arms, hands; int[] nPerched, nFlying; readonly Matrix4x4[] wingsA = new Matrix4x4[Most], wingsB = new Matrix4x4[Most], leaves = new Matrix4x4[Most];
    Explorer visitor; DayNight sky; Crowd crowd; CarController[] cars; readonly System.Random rnd = new(9); Vector3 eye; float hour, lit = -1; bool shadows; Vector3[] sleeping; ParticleSystemRenderer[] dustLook;
    float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
    static float Ease(float speed, float dt) => 1 - Mathf.Exp(-speed * dt);

    void Awake()
    {
        visitor = FindFirstObjectByType<Explorer>(); sky = FindFirstObjectByType<DayNight>(); crowd = FindFirstObjectByType<Crowd>(); cars = FindObjectsByType<CarController>(FindObjectsSortMode.None); if (!visitor) { enabled = false; return; }
        groups = new Group[flocks.Length];
        for (int i = 0; i < flocks.Length; i++)
        {
            var g = groups[i] = new Group { f = flocks[i], k = kinds[flocks[i].kind], angle = R(0, 6.28f), clock = R(2, 22), sway = R(0, 100), birds = new Bird[flocks[i].count] }; g.centre = Centre(g);
            for (int b = 0; b < g.birds.Length; b++) g.birds[b] = new Bird { pos = g.centre + Any(6), vel = Any(1).normalized * g.k.speed, beat = R(0, 1), power = 1, own = Any(1), size = R(.94f, 1.06f) };
            if (i % 2 == 0) Land(g); if (g.doing == Doing.Landing) { foreach (var b in g.birds) { b.pos = b.spot; b.doing = Doing.Standing; b.yaw = b.turn = R(0, 360); b.act = R(0, 2); } g.clock = R(15, 50); }     // some are already on the ground
        }
        Matrix4x4[][] Room() { var o = new Matrix4x4[kinds.Length][]; for (int i = 0; i < o.Length; i++) o[i] = new Matrix4x4[Most]; return o; }
        perched = Room(); flying = Room(); arms = Room(); hands = Room(); nPerched = new int[kinds.Length]; nFlying = new int[kinds.Length];
        flutters = new Flutter[14]; for (int i = 0; i < flutters.Length; i++) flutters[i] = new Flutter { second = i % 3 == 0, seed = R(0, 100), pos = Vector3.one * 1e6f };
        falls = new Fall[40]; for (int i = 0; i < falls.Length; i++) falls[i] = new Fall { wait = R(0, 14), seed = R(0, 100) };
        sleeping = new Vector3[sleepers.Length]; for (int i = 0; i < sleepers.Length; i++) if (sleepers[i]) sleeping[i] = sleepers[i].localScale;
        dustLook = new ParticleSystemRenderer[dust.Length]; for (int i = 0; i < dust.Length; i++) if (dust[i]) dustLook[i] = dust[i].GetComponent<ParticleSystemRenderer>();
    }
    Vector3 Any(float r) => new(R(-r, r), R(-r, r) * .5f, R(-r, r));

    void Update()
    {
        if (!visitor || !visitor.cam || !coat) return;
        float dt = Mathf.Min(Time.deltaTime, .05f); eye = visitor.cam.position; hour = sky ? sky.hour : 10; int q = GameSettings.Quality; shadows = q == 2;
        bool inside = Doorway.Inside, day = hour > 6.2f && hour < 18.1f; Dust(q, inside); if (inside) return;
        for (int i = 0; i < kinds.Length; i++) nPerched[i] = nFlying[i] = 0;
        // Low keeps every other flock, at half strength
        for (int i = 0; i < groups.Length; i++) if (q > 0 || i % 2 == 0) Run(groups[i], q == 0 ? (groups[i].birds.Length + 1) / 2 : groups[i].birds.Length, dt);
        for (int i = 0; i < kinds.Length; i++)
        {
            Draw(kinds[i].perched, perched[i], nPerched[i], shadows); Draw(kinds[i].flying, flying[i], nFlying[i], shadows); Draw(kinds[i].arm, arms[i], nFlying[i] * 2, false); Draw(kinds[i].hand, hands[i], nFlying[i] * 2, false);
        }
        if (q > 0 && day) Butterflies(q == 2 ? flutters.Length : flutters.Length / 2, dt);
        if (q > 0) Leaves(q == 2 ? falls.Length : falls.Length / 3, dt);
        for (int i = 0; i < sleepers.Length; i++) if (sleepers[i] && (sleepers[i].position - eye).sqrMagnitude < 900) { float b = Mathf.Sin(Time.time * 1.9f + i * 2.1f); sleepers[i].localScale = Vector3.Scale(sleeping[i], new Vector3(1 + .008f * b, 1 + .016f * b, 1)); }   // breathing
    }

    void Draw(Mesh mesh, Matrix4x4[] at, int n, bool shadow)
    {
        if (n == 0 || !mesh) return;
        var p = new RenderParams(coat) { shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true, worldBounds = new Bounds(eye, Vector3.one * 500), layer = gameObject.layer };
        Graphics.RenderMeshInstanced(p, mesh, 0, at, n);
    }

    // ---------------------------------------------------------------- flocks

    /// The moving point a flying flock gathers round.
    static Vector3 Centre(Group g)
    {
        float r = g.k.radius * (.8f + .35f * Mathf.PerlinNoise(g.sway, g.clock * .03f)); var c = g.f.home + new Vector3(Mathf.Cos(g.angle) * r, g.f.height + 3 * Mathf.Sin(g.angle * 1.7f + g.sway), Mathf.Sin(g.angle) * r);
        if (g.roosting) c += new Vector3(Mathf.Cos(g.sway), .12f, Mathf.Sin(g.sway)) * 240; return c;
    }

    void Run(Group g, int count, float dt)
    {
        // birds go to their trees at night: they fly off out of sight and come back after dawn
        bool night = hour < 5.7f || hour > 18.7f; float far = (g.f.home - eye).magnitude;
        if (night && !g.roosting) { g.roosting = true; g.clock = 16; if (g.doing != Doing.Flying) Leave(g, g.f.home - eye, false); }
        if (!night && g.roosting) { g.roosting = false; g.clock = R(14, 30); g.centre = Centre(g); foreach (var b in g.birds) { b.doing = Doing.Flying; b.wait = 0; b.pos = g.centre + Any(8); } }
        if (g.roosting && (g.clock -= dt) < 0 || far > Near + g.k.radius) return;

        if (g.doing == Doing.Flying)
        {
            g.angle += dt * g.k.speed * .9f / g.k.radius; g.centre = Centre(g);
            if (!g.roosting && (g.clock -= dt) < 0) Land(g);
        }
        else
        {
            if ((g.check -= dt) < 0) { g.check = .2f; for (int i = 0; i < count; i++) if (g.birds[i].doing != Doing.Flying && Threat(g.birds[i].pos, g.k.shy, out var from)) { Leave(g, g.birds[i].pos - from, true); break; } }
            if (g.doing != Doing.Flying && (g.clock -= dt) < 0) Leave(g, Any(1), false);
        }
        int kind = g.f.kind;
        for (int i = 0; i < count; i++)
        {
            var b = g.birds[i]; if (b.doing == Doing.Standing) Stand(g, b, dt); else Fly(g, b, dt); if ((b.pos - eye).sqrMagnitude > Near * Near) continue;
            if (b.doing == Doing.Standing) { if (nPerched[kind] < Most) perched[kind][nPerched[kind]++] = Matrix4x4.TRS(b.pos, Quaternion.Euler(b.pitch, b.yaw, 0), Vector3.one * b.size); continue; }
            int n = nFlying[kind]; if (n * 2 + 1 >= Most) continue; nFlying[kind]++;
            var turn = Quaternion.Euler(b.pitch, b.yaw, b.roll); flying[kind][n] = Matrix4x4.TRS(b.pos, turn, Vector3.one * b.size);
            // wings beat from the shoulder, and the tips follow a little later; the left wing is the right one turned over
            float wave = b.beat * 2 * Mathf.PI, up = 9 + (6 + 34 * Mathf.Sin(wave)) * b.power, tip = 3 + (30 * Mathf.Sin(wave - 1.1f) - 4) * b.power; var s = g.k.shoulder;
            for (int side = 0; side < 2; side++)
            {
                var a = turn * Quaternion.AngleAxis(side == 0 ? up : 180 - up, Vector3.forward); var at = b.pos + turn * new Vector3(side == 0 ? s.x : -s.x, s.y, s.z) * b.size;
                arms[kind][n * 2 + side] = Matrix4x4.TRS(at, a, Vector3.one * b.size); hands[kind][n * 2 + side] = Matrix4x4.TRS(at + a * new Vector3(g.k.elbow * b.size, 0, 0), turn * Quaternion.AngleAxis(side == 0 ? tip : 180 - tip, Vector3.forward), Vector3.one * b.size);
            }
        }
    }

    bool Threat(Vector3 at, float shy, out Vector3 from)
    {
        from = eye; var v = visitor.transform.position;
        if (visitor.mode == Explorer.Mode.Walk) { from = v; if (Within(at, v, shy * (visitor.Speed > 3 ? 1.6f : visitor.Speed < .3f ? .6f : 1))) return true; }
        else if (visitor.mode == Explorer.Mode.Drone && Within(at, eye, shy * 1.5f)) return true;
        foreach (var c in cars) if (c && c.SpeedKmh > 4) { from = c.transform.position; if (Within(at, from, shy + 6)) return true; }
        if (crowd) foreach (var w in crowd.walkers) { from = w.pos; if (Within(at, from, shy * .4f)) return true; }
        return false;
    }
    static bool Within(Vector3 a, Vector3 b, float d) => (a - b).sqrMagnitude < d * d;

    void Land(Group g)
    {
        int n = g.f.spots.Length; if (n == 0) { g.clock = 60; return; }
        // not the same place twice, and not next to the visitor
        for (int k = 0; k < 6; k++) { int s = rnd.Next(n); if ((s != g.spot || n == 1) && ((g.f.spots[s].at[0] - eye).sqrMagnitude > 14 * 14 || visitor.mode == Explorer.Mode.Menu)) { g.spot = s; break; } if (k == 5) { g.clock = R(5, 10); return; } }
        g.doing = Doing.Landing; g.clock = R(30, 80); var at = g.f.spots[g.spot].at; for (int i = 0; i < g.birds.Length; i++) { var b = g.birds[i]; b.spot = b.goal = at[i % at.Length]; b.doing = Doing.Landing; b.wait = R(0, 3.5f); }
    }

    void Leave(Group g, Vector3 away, bool startled)
    {
        g.doing = Doing.Flying; if (!g.roosting) g.clock = R(14, 34); away.y = 0; away = away.normalized; g.angle = Mathf.Atan2(away.z, away.x); g.centre = Centre(g); bool any = false;
        foreach (var b in g.birds) { any |= b.doing == Doing.Standing; if (b.doing == Doing.Standing) { b.vel = away * R(1.5f, 3) + Any(.8f) + Vector3.up * 2.6f; b.wait = -R(0, startled ? .45f : 2.5f); } else b.wait = 0; b.doing = b.wait < 0 ? Doing.Standing : Doing.Flying; }
        if (any && startled) Startled?.Invoke(g.birds[0].pos, g.k.name);
    }

    void Fly(Group g, Bird b, float dt)
    {
        b.wait -= dt; bool landing = b.doing == Doing.Landing && b.wait <= 0; float t = Time.time + g.sway, top = g.k.speed; Vector3 to; float power;
        if (landing)
        {   // come down along a slope, slow over the last metres, then drop the feet
            to = b.spot - b.pos; float flat = new Vector2(to.x, to.z).magnitude; to.y += Mathf.Min(flat * .42f, 13); float d = to.magnitude; top = Mathf.Lerp(.9f, top, Mathf.InverseLerp(0, 7, d)); power = d < 4 ? 1 : .25f + .3f * Mathf.PerlinNoise(t * .6f, b.size * 40);
            if (flat < .22f && b.pos.y - b.spot.y < .05f) { b.doing = Doing.Standing; b.pos.y = b.spot.y; b.goal = b.spot; b.turn = b.yaw; b.vel = Vector3.zero; b.roll = b.pitch = 0; b.act = R(.4f, 1.5f); return; }
        }
        else
        {
            float loose = 1.4f + g.birds.Length * .16f; var own = new Vector3(Mathf.Sin(t * .31f + b.own.x * 9), .5f * Mathf.Sin(t * .43f + b.own.y * 9), Mathf.Cos(t * .27f + b.own.z * 9)) * loose; to = g.centre + own - b.pos; if (to.magnitude > 5) top *= 1.25f;
            power = b.vel.y > .6f ? 1 : Mathf.SmoothStep(.12f, 1, Mathf.PerlinNoise(t * .5f, b.size * 40) * 1.7f - .1f);     // beat and glide by turns
        }
        var want = to.normalized * Mathf.Min(top, Mathf.Max(landing ? .8f : top * .7f, to.magnitude * 1.6f)); var old = b.vel; b.vel = Vector3.Lerp(b.vel, want, Ease(landing && to.sqrMagnitude < 9 ? 7 : 1.7f, dt)); b.pos += b.vel * dt;
        b.pos.y = Mathf.Max(b.pos.y, landing ? b.spot.y : g.f.home.y + .1f);
        float flatSpeed = new Vector2(b.vel.x, b.vel.z).magnitude, yaw = flatSpeed > .2f ? Mathf.Atan2(b.vel.x, b.vel.z) * Mathf.Rad2Deg : b.yaw, side = Mathf.DeltaAngle(b.yaw, yaw) / Mathf.Max(dt, .001f); b.yaw = yaw;
        b.roll = Mathf.Lerp(b.roll, Mathf.Clamp(-side * .35f, -48, 48), Ease(4, dt)); float nose = Mathf.Clamp(-Mathf.Atan2(b.vel.y, Mathf.Max(flatSpeed, 1.5f)) * Mathf.Rad2Deg, -50, 35); if (landing && (b.spot - b.pos).sqrMagnitude < 9) nose = -34; b.pitch = Mathf.Lerp(b.pitch, nose, Ease(6, dt));
        b.power = Mathf.Lerp(b.power, power, Ease(7, dt)); b.beat = Mathf.Repeat(b.beat + dt * g.k.flap * (.55f + .6f * b.power) * b.size, 1);
    }

    /// On the ground: look about, peck, step or hop, turn.
    void Stand(Group g, Bird b, float dt)
    {
        if (b.wait < 0) { b.wait += dt; if (b.wait >= 0 && g.doing == Doing.Flying) { b.doing = Doing.Flying; b.wait = 0; b.power = 1; return; } }
        if ((b.act -= dt) < 0)
        {
            float k = R(0, 1); b.act = R(.5f, 2.6f);
            if (k < .45f) b.peck = rnd.Next(1, 4); else if (k < .75f) { var p = b.spot + new Vector3(R(-.7f, .7f), 0, R(-.7f, .7f)); b.goal = p; b.turn = Mathf.Atan2(p.x - b.pos.x, p.z - b.pos.z) * Mathf.Rad2Deg; } else b.turn = b.yaw + R(-80, 80);
        }
        float bow = 0; if (b.peck > 0) { float was = b.peck; b.peck = Mathf.Max(0, b.peck - dt * 2.6f); bow = 46 * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Repeat(was, 1)), 2); }
        b.pitch = Mathf.Lerp(b.pitch, bow, Ease(26, dt)); var d = b.goal - b.pos; d.y = 0; float far = d.magnitude; b.yaw = Mathf.MoveTowardsAngle(b.yaw, b.turn, 340 * dt);
        if (far > .03f && Mathf.Abs(Mathf.DeltaAngle(b.yaw, b.turn)) < 25 && b.peck <= 0) { b.pos += d / far * Mathf.Min(far, dt * (g.k.hops ? .75f : .32f)); b.beat += dt * 5; b.pos.y = b.spot.y + (g.k.hops ? .045f * Mathf.Abs(Mathf.Sin(b.beat * Mathf.PI)) : 0); if (!g.k.hops) b.pitch += 3 * Mathf.Sin(b.beat * 9) * dt * 20; }
        else b.pos.y = b.spot.y;
    }

    // ---------------------------------------------------------------- butterflies and leaves

    void Butterflies(int count, float dt)
    {
        if (flowers.Length == 0 || eye.y > 40) return; int a = 0, c = 0;
        for (int i = 0; i < count; i++)
        {
            var b = flutters[i];
            if ((b.pos - eye).sqrMagnitude > 34 * 34)
            {   // far behind: start again at another bed near the visitor
                var f = flowers[rnd.Next(flowers.Length)]; float d = (f - eye).sqrMagnitude; if (d > 28 * 28 || d < 9) continue;
                b.pos = f + Vector3.up * R(.5f, 1.2f); b.goal = b.pos; b.size = 0; b.sit = 0;
            }
            b.size = Mathf.MoveTowards(b.size, 1.15f, dt * 2); float t = Time.time + b.seed, open;
            if (b.sit > 0) { b.sit -= dt; open = 40 + 34 * Mathf.Sin(t * 2.3f); b.vel = Vector3.zero; if (b.sit <= 0) Next(b); }
            else
            {
                var to = b.goal - b.pos; if (to.sqrMagnitude < .02f) { if (R(0, 1) < .6f) b.sit = R(1.5f, 6); else Next(b); }
                // never a straight line
                var stray = new Vector3(Mathf.PerlinNoise(t * 1.3f, 1) - .5f, (Mathf.PerlinNoise(t * 2.6f, 5) - .47f) * 1.5f, Mathf.PerlinNoise(t * 1.3f, 9) - .5f) * (to.magnitude > .8f ? 3.4f : .8f);
                b.vel = Vector3.Lerp(b.vel, Vector3.ClampMagnitude(to * 1.4f, 1.1f) + stray, Ease(3.5f, dt)); b.pos += b.vel * dt; b.pos.y = Mathf.Max(b.pos.y, .3f); if (new Vector2(b.vel.x, b.vel.z).sqrMagnitude > .01f) b.yaw = Mathf.LerpAngle(b.yaw, Mathf.Atan2(b.vel.x, b.vel.z) * Mathf.Rad2Deg, Ease(5, dt));
                b.beat = Mathf.Repeat(b.beat + dt * (8 + 3 * Mathf.PerlinNoise(t, 3)), 1); open = 18 + 52 * Mathf.Sin(b.beat * 2 * Mathf.PI);
            }
            var turn = Quaternion.Euler(b.sit > 0 ? 0 : -14, b.yaw, 0); var size = Vector3.one * b.size; var m = b.second ? wingsB : wingsA; ref int n = ref (b.second ? ref c : ref a); if (n + 2 > Most) continue;
            m[n++] = Matrix4x4.TRS(b.pos, turn * Quaternion.AngleAxis(open, Vector3.forward), size); m[n++] = Matrix4x4.TRS(b.pos, turn * Quaternion.AngleAxis(180 - open, Vector3.forward), size);
        }
        Draw(butterflyA, wingsA, a, false); Draw(butterflyB, wingsB, c, false);
        void Next(Flutter b) { for (int k = 0; k < 24; k++) { var f = flowers[rnd.Next(flowers.Length)]; if ((f - b.pos).sqrMagnitude < 100) { b.goal = f + new Vector3(R(-.35f, .35f), R(.40f, .52f), R(-.35f, .35f)); return; } } b.goal = b.pos + Any(1.5f); }
    }

    void Leaves(int count, float dt)
    {
        if (trees.Length == 0 || eye.y > 60) return; int n = 0;
        for (int i = 0; i < count; i++)
        {
            var l = falls[i];
            if (l.wait > 0)
            {
                if ((l.wait -= dt) > 0) continue; var t = trees[rnd.Next(trees.Length)]; float d = new Vector2(t.x - eye.x, t.z - eye.z).sqrMagnitude; if (d > 32 * 32) { l.wait = .05f; continue; }   // try another tree soon
                float a = R(0, 6.28f), r = t.w * Mathf.Sqrt(R(.05f, 1)); l.pos = new Vector3(t.x + Mathf.Cos(a) * r, t.y * R(.55f, .8f), t.z + Mathf.Sin(a) * r); l.yaw = R(0, 360); l.lie = R(8, 20); l.down = false;
                l.floor = Physics.Raycast(l.pos, Vector3.down, out var hit, 30, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y + .012f : .02f;
            }
            float s = Time.time * 1.7f + l.seed, size = 1; Quaternion q;
            if (!l.down)
            {   // rocks from side to side as it sinks
                l.pos += new Vector3(.35f + Mathf.Cos(s * 1.3f) * .9f, -(.75f + .35f * Mathf.Sin(s * 2.6f)), .15f + Mathf.Sin(s) * .7f) * dt; l.yaw += 95 * dt * Mathf.Sin(l.seed); q = Quaternion.Euler(38 * Mathf.Sin(s * 1.3f), l.yaw, 42 * Mathf.Cos(s)); if (l.pos.y <= l.floor) { l.pos.y = l.floor; l.down = true; }
            }
            else { l.lie -= dt; size = Mathf.Clamp01(l.lie); q = Quaternion.Euler(0, l.yaw, 4); if (l.lie <= 0) { l.wait = R(.5f, 6); continue; } }
            leaves[n++] = Matrix4x4.TRS(l.pos, q, Vector3.one * size);
        }
        Draw(leaf, leaves, n, false);
    }

    /// Dust hangs over dry ground by day. Its picture is not lit, so its colour follows the hour here.
    void Dust(int q, bool inside)
    {
        float day = q > 0 && !inside ? Mathf.Clamp01(Mathf.Sin((hour - 6) / 12 * Mathf.PI) * 2.2f) : 0; if (Mathf.Abs(day - lit) < .02f && lit >= 0) return; lit = day;
        for (int i = 0; i < dust.Length; i++) { if (!dust[i]) continue; var m = dust[i].main; m.startColor = new Color(Mathf.Lerp(.5f, 1, day), Mathf.Lerp(.42f, 1, day), Mathf.Lerp(.4f, 1, day), day); if (dustLook[i]) dustLook[i].enabled = day > 0; if (day > 0) { if (!dust[i].isPlaying) dust[i].Play(); } else dust[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
    }
}
