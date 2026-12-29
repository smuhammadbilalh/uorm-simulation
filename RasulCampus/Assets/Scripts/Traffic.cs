using System;
using System.Collections.Generic;
using UnityEngine;

/// Cars, a bus, a rickshaw and motorbikes that go round the campus on fixed one-way lanes. Built by TrafficFactory.
/// TrafficBrain decides how far each may go; this class moves, leans, lights and sounds them.
public class Traffic : MonoBehaviour
{
    [Serializable] public class Vehicle : TrafficBrain.Mover
    {
        public Transform t, tilt; public Rigidbody rb; public Transform[] wheels; public float[] radius; public int steering = 2;   // the first `steering` wheels turn
        public Renderer body; public int headSlot = -1, tailSlot = -1; public Light lamp; public bool twoWheels; public int voice; public float pitch = 1;    // voice 0 car, 1 small engine, 2 diesel
        [NonSerialized] public float spin, lean, nod, steer, before, beep, slowing; [NonSerialized] public int lights = -1; [NonSerialized] public AudioSource engine, horn; [NonSerialized] public MaterialPropertyBlock block; [NonSerialized] public bool shown;
    }
    public TrafficBrain.Road[] roads = new TrafficBrain.Road[0];
    public Vehicle[] vehicles = new Vehicle[0];
    /// False takes every moving vehicle off the roads (for tests or a calm tour).
    public static bool Shown = true;
    /// Vehicles moving now, and the smallest gap in metres ever measured between two of them. For the self-test.
    public static int Moving { get; private set; }
    public static float SmallestGap => brain != null ? brain.smallestGap : 0;

    static TrafficBrain brain; static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    Explorer visitor; Crowd crowd; DayNight day; CarController[] cars; Rigidbody[] carBodies; Vector3 visitorWas; int tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { Shown = true; Moving = 0; brain = null; }

    void Awake()
    {
        brain = new TrafficBrain(roads, vehicles);
        visitor = FindFirstObjectByType<Explorer>(); crowd = FindFirstObjectByType<Crowd>(); day = FindFirstObjectByType<DayNight>();
        cars = FindObjectsByType<CarController>(FindObjectsSortMode.None); carBodies = Array.ConvertAll(cars, c => c.GetComponent<Rigidbody>());
        foreach (var v in vehicles) { v.block = new MaterialPropertyBlock(); v.shown = true; v.lights = -1; }
    }

    Vector3 Eye => visitor && visitor.cam ? visitor.cam.position : Vector3.zero;

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime; Watch(dt); if (tick++ % 25 == 0) ShowSome();
        brain.Step(dt, Eye); int moving = 0;
        foreach (var v in vehicles)
        {
            if (!v.active) continue; if (v.speed > .5f) moving++;
            Vector3 f = brain.At(v, v.axleFront), r = brain.At(v, -v.axleRear), d = (f - r).normalized; var turn = Quaternion.LookRotation(d); var at = r + d * v.axleRear;
            if (v.jumped) { v.jumped = false; v.rb.position = at; v.rb.rotation = turn; v.t.SetPositionAndRotation(at, turn); } else { v.rb.MovePosition(at); v.rb.MoveRotation(turn); }
            var way = brain.At(v, v.axleFront + .6f) - brain.At(v, v.axleFront - .6f); v.steer = Mathf.Clamp(Vector3.SignedAngle(d, way, Vector3.up), -40, 40);
            v.slowing = Mathf.Lerp(v.slowing, (v.before - v.speed) / dt, .15f); v.before = v.speed;
        }
        Moving = moving;
    }

    /// Low quality keeps four vehicles, medium and high all of them.
    void ShowSome()
    {
        int n = !Shown ? 0 : GameSettings.Quality == 0 ? 4 : vehicles.Length;
        for (int i = 0; i < vehicles.Length; i++)
        {
            var v = vehicles[i]; bool on = i < n; if (on == v.shown) continue;
            v.active = on && brain.MakeRoom(v, true); v.shown = v.active; v.t.gameObject.SetActive(v.active);
        }
    }

    /// Everything that is not traffic but must not be run over.
    void Watch(float dt)
    {
        brain.things.Clear();
        if (visitor)
        {
            var at = visitor.transform.position; var pace = (at - visitorWas) / dt; visitorWas = at; if (pace.sqrMagnitude > 100) pace = Vector3.zero; pace.y = 0;
            if (visitor.mode == Explorer.Mode.Walk && at.y > -3 && at.y < 4) brain.things.Add(new TrafficBrain.Thing { at = at, pace = pace, radius = .35f, visitor = true });
        }
        for (int i = 0; i < cars.Length; i++)
        {
            var c = cars[i]; if (!c) continue; var at = c.transform.position; if (at.y > 5) continue; var ahead = c.transform.forward; var pace = carBodies[i].isKinematic ? Vector3.zero : carBodies[i].linearVelocity;
            for (int k = -1; k <= 1; k++) brain.things.Add(new TrafficBrain.Thing { at = at + ahead * (k * 1.15f), pace = pace, radius = .85f, visitor = c.driven });
        }
        if (crowd) foreach (var w in crowd.walkers) { float a = w.heading * Mathf.Deg2Rad; brain.things.Add(new TrafficBrain.Thing { at = w.pos, pace = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * w.pace, radius = .3f }); }
    }

    void Update()
    {
        float dt = Time.deltaTime; if (dt <= 0) return; var eye = Eye; bool dark = day && (day.hour < 6.4f || day.hour > 17.6f);
        foreach (var v in vehicles)
        {
            if (!v.active) continue; float away = (v.t.position - eye).magnitude;
            if (away < 160)
            {
                v.spin += v.speed * dt; if (v.spin > 5000) v.spin = 0;                  // metres rolled
                for (int i = 0; i < v.wheels.Length; i++) v.wheels[i].localRotation = Quaternion.Euler(0, i < v.steering ? v.steer : 0, 0) * Quaternion.Euler(v.spin / v.radius[i] * Mathf.Rad2Deg % 360, 0, 0);
                float side = v.speed * v.speed * Mathf.Tan(v.steer * Mathf.Deg2Rad) / Mathf.Max(1, v.axleFront + v.axleRear);      // sideways acceleration, right turn positive
                v.lean = Mathf.Lerp(v.lean, v.twoWheels ? -Mathf.Atan(side / 9.8f) * Mathf.Rad2Deg : side * .9f, 1 - Mathf.Exp(-5 * dt)); v.nod = Mathf.Lerp(v.nod, Mathf.Clamp(v.slowing * .55f, -1.2f, 2.2f) * (v.twoWheels ? .5f : 1), 1 - Mathf.Exp(-6 * dt));
                if (v.tilt) v.tilt.localRotation = Quaternion.Euler(v.nod, 0, v.lean);
            }
            Lights(v, dark, away); Sound(v, away, dt);
        }
    }

    void Lights(Vehicle v, bool dark, float away)
    {
        bool brake = v.slowing > .5f || v.speed < .1f, beam = dark && away < 90 && GameSettings.Quality > 0; int now = (dark ? 1 : 0) | (brake ? 2 : 0) | (beam ? 4 : 0); if (now == v.lights) return; v.lights = now;
        if (v.lamp) v.lamp.enabled = beam;
        void Glow(int slot, Color c) { if (slot < 0) return; v.block.SetColor(EmissionId, c); v.body.SetPropertyBlock(v.block, slot); }
        Glow(v.headSlot, dark ? new Color(1, .95f, .84f) * 4 : Color.black); Glow(v.tailSlot, brake ? new Color(1, .03f, .02f) * 3.5f : dark ? new Color(.45f, .012f, .01f) : Color.black);
    }

    void Sound(Vehicle v, float away, float dt)
    {
        const float Hear = 55; if (away > Hear) { if (v.engine && v.engine.isPlaying) v.engine.Pause(); return; }
        if (!v.engine)
        {
            AudioSource New(AudioClip c, bool loop) { var g = new GameObject("Sound"); g.transform.SetParent(v.t, false); var s = g.AddComponent<AudioSource>(); s.clip = c; s.loop = loop; s.playOnAwake = false; s.spatialBlend = 1; s.minDistance = 3.5f; s.maxDistance = Hear; s.rolloffMode = AudioRolloffMode.Linear; s.dopplerLevel = .3f; return s; }
            v.engine = New(v.voice == 1 ? CarSounds.Single : CarSounds.Engine, true); v.horn = New(CarSounds.Horn, false); v.horn.pitch = v.voice == 1 ? 1.22f : v.voice == 2 ? .8f : 1.05f; v.engine.time = UnityEngine.Random.value * .9f;
            var soft = v.engine.gameObject.AddComponent<AudioLowPassFilter>(); soft.cutoffFrequency = v.voice == 1 ? 1500 : 900;
        }
        if (!v.engine.isPlaying && !AudioListener.pause) v.engine.Play();
        float push = Mathf.Clamp01(-v.slowing / 1.5f); v.engine.pitch = Mathf.Lerp(v.engine.pitch, v.pitch * (.72f + v.speed * .055f + push * .22f), 1 - Mathf.Exp(-4 * dt)); v.engine.volume = Mathf.Lerp(v.engine.volume, .16f + push * .14f + v.speed * .006f, 1 - Mathf.Exp(-4 * dt));
        // a short, polite horn when the visitor stands in the way
        if (v.heldByVisitor > 3 && (v.beep -= dt) < 0) { v.beep = 7 + UnityEngine.Random.value * 6; v.horn.PlayOneShot(CarSounds.Horn, .45f); }
    }
}

/// The rules of the road, free of scene objects so that they can be tested on their own.
/// Each vehicle reserves the stretch of lane it needs to stop in. It may only add free lane to its reservation, and enters a junction
/// only when the whole way through it is free, so two vehicles can never meet and a junction can never lock up.
public class TrafficBrain
{
    [Serializable] public class Road
    {
        public Vector3[] points; public int[] zone;          // closed lane in equal steps of about a metre; junction number at each point, 0 for none
        [NonSerialized] public float step, length; [NonSerialized] public float[] limit; [NonSerialized] public int[] exit;    // fastest safe speed; steps until the junction ends
    }
    [Serializable] public class Mover
    {
        public int road; public float along, cruise = 8, front = 1.9f, back = 1.9f, axleFront = 1.2f, axleRear = 1.2f, half = .85f; public bool active = true;
        [NonSerialized] public float speed, ahead, hold = 99, stuck, heldByVisitor; [NonSerialized] public bool jumped = true; [NonSerialized] public List<Vector3> taken;
    }
    public struct Thing { public Vector3 at, pace; public float radius; public bool visitor; }

    public readonly List<Thing> things = new();
    public readonly Road[] roads; public readonly Mover[] movers; public float smallestGap = 99; public int jumps;
    const float Comfort = 2.2f, Pull = 1.5f, Hard = 7, Side = 2.0f, Gap = .45f; int turn;

    public TrafficBrain(Road[] r, Mover[] m)
    {
        roads = r; movers = m;
        foreach (var o in r)
        {
            int n = o.points.Length; o.length = 0; for (int i = 0; i < n; i++) o.length += (o.points[(i + 1) % n] - o.points[i]).magnitude; o.step = o.length / n; o.limit = new float[n]; o.exit = new int[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 a = o.points[(i + n - 3) % n], b = o.points[i], c = o.points[(i + 3) % n]; a.y = b.y = c.y = 0; float bend = Angle(b - a, c - b) / Mathf.Max(.1f, (c - a).magnitude / 2);
                o.limit[i] = Mathf.Max(2.2f, Mathf.Sqrt(Side / Mathf.Max(bend, .005f)));
            }
            for (int i = 2 * n - 1; i >= 0; i--) { float next = o.limit[(i + 1) % n]; o.limit[i % n] = Mathf.Min(o.limit[i % n], Mathf.Sqrt(next * next + 2 * 1.3f * o.step)); }      // slow down before the bend, not in it
            for (int i = 2 * n - 1; i >= 0; i--) { int q = i % n; o.exit[q] = o.zone[q] == 0 ? 0 : o.zone[(q + 1) % n] == o.zone[q] ? Mathf.Min(o.exit[(q + 1) % n] + 1, n) : 1; }
        }
        foreach (var v in m) { v.taken = new(); v.hold = 99; } foreach (var v in m) Mark(v);
    }
    static float Angle(Vector3 a, Vector3 b) => Mathf.Abs(Mathf.Atan2(a.x * b.z - a.z * b.x, a.x * b.x + a.z * b.z));

    int Index(Road r, float s) => (int)(Mathf.Repeat(s, r.length) / r.step) % r.points.Length;
    /// Point of the lane this far in front of the middle of the vehicle.
    public Vector3 At(Mover v, float d)
    {
        var r = roads[v.road]; float s = Mathf.Repeat(v.along + d, r.length) / r.step; int i = (int)s; float t = s - i; int n = r.points.Length; i %= n; return Vector3.LerpUnclamped(r.points[i], r.points[(i + 1) % n], t);
    }
    void Mark(Mover v) { v.taken.Clear(); if (!v.active) return; float end = v.front + v.ahead; for (float d = -v.back; d < end; d += 1.2f) v.taken.Add(At(v, d)); v.taken.Add(At(v, end)); }

    static float Flat(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return x * x + z * z; }
    bool Taken(Mover v, Vector3 p)
    {
        foreach (var o in movers)
        {
            if (o == v || !o.active || o.taken.Count == 0) continue; float near = v.half + o.half + Gap, reach = near + o.front + o.back + o.ahead; if (Flat(p, o.taken[0]) > reach * reach) continue;
            near *= near; foreach (var q in o.taken) if (Flat(p, q) < near) return true;
        }
        return false;
    }

    public void Step(float dt, Vector3 eye)
    {
        turn++;
        for (int i = 0; i < movers.Length; i++)
        {
            var v = movers[i]; if (!v.active) { v.taken.Clear(); continue; }
            if ((turn + i) % 4 == 0) { Reserve(v); Look(v, dt * 4); }
            var r = roads[v.road]; float room = Mathf.Min(v.ahead - .2f, v.hold), want = Mathf.Min(v.cruise, r.limit[Index(r, v.along + v.axleFront)]); want = Mathf.Min(want, Mathf.Sqrt(2 * Comfort * Mathf.Max(0, room)));
            float brake = room < v.speed * v.speed / (2 * Comfort) - .5f ? Hard : Comfort * 1.4f;
            v.speed = want > v.speed ? Mathf.Min(want, v.speed + Pull * dt) : Mathf.Max(want, v.speed - brake * dt); if (want < .25f && v.speed < .25f) v.speed = 0;
            float move = Mathf.Min(v.speed * dt, v.ahead); v.along = Mathf.Repeat(v.along + move, r.length); v.ahead -= move; v.hold -= move;
            v.stuck = v.speed < .1f ? v.stuck + dt : 0;
            if (v.stuck > 25 && Flat(At(v, 0), eye) > 70 * 70) { v.stuck = 15; if (MakeRoom(v, false)) jumps++; }       // out of sight: carry on beyond whatever is in the way
            Mark(v);
        }
        if (turn % 10 == 0) Measure();
    }

    void Reserve(Mover v)
    {
        var r = roads[v.road]; float want = v.speed * v.speed / (2 * Comfort) + v.speed * .9f + 6, d = v.ahead;
        while (d < want)
        {
            float next = d + 1; int i = Index(r, v.along + v.front + next); if (Taken(v, At(v, v.front + next))) break;
            if (r.zone[i] != 0 && r.zone[Index(r, v.along + v.front + d)] != r.zone[i])
            {   // a junction: all of it, with room to leave it behind, or nothing
                float need = next + r.exit[i] * r.step + v.front + v.back + 1; bool free = true; for (float e = next; e <= need && free; e++) free = !Taken(v, At(v, v.front + e));
                if (!free) break; d = need; continue;
            }
            d = next;
        }
        v.ahead = d;
    }

    /// Distance that can be driven before somebody on foot or another car is in the way.
    void Look(Mover v, float dt)
    {
        float far = v.speed * v.speed / (2 * Comfort) + v.speed + 7; var mid = At(v, 0); v.hold = 99; bool visitor = false; float reach = far + v.front + 4;
        foreach (var t in things)
        {
            if (Mathf.Abs(t.at.y - mid.y) > 3 || Flat(t.at, mid) > (reach + t.radius) * (reach + t.radius)) continue; float near = v.half + t.radius + .3f; near *= near;
            for (float d = -.8f; d < far && d < v.hold + 1.8f; d += .8f)
            {
                var p = At(v, v.front + d); float time = Mathf.Min(Mathf.Max(0, d) / Mathf.Max(v.speed, 1.5f), 1.3f);
                if (Flat(p, t.at) < near || Flat(p, t.at + t.pace * time) < near) { v.hold = d - 1.8f; visitor = t.visitor; break; }
            }
        }
        v.heldByVisitor = visitor && v.speed < .3f ? v.heldByVisitor + dt : 0;
    }

    /// Moves a vehicle forward along its lane to the first place with nobody on it. False when there is none.
    public bool MakeRoom(Mover v, bool here)
    {
        float from = v.along, ahead = v.ahead; bool was = v.active; v.active = true; v.ahead = 0; var r = roads[v.road];
        for (float j = here ? 0 : 6; j < (here ? r.length : 120); j += 3)
        {
            v.along = Mathf.Repeat(from + j, r.length); bool free = r.zone[Index(r, v.along + v.front)] == 0 && r.zone[Index(r, v.along - v.back)] == 0;
            for (float d = -v.back - 2; d < v.front + 3 && free; d++) { var p = At(v, d); free = !Taken(v, p); foreach (var t in things) if (free && Flat(p, t.at) < (v.half + t.radius + .6f) * (v.half + t.radius + .6f)) free = false; }
            if (free) { v.speed = 0; v.jumped = true; v.stuck = 0; Mark(v); return true; }
        }
        v.along = from; v.ahead = ahead; v.active = was; return false;
    }

    void Measure()
    {
        for (int i = 0; i < movers.Length; i++) for (int j = i + 1; j < movers.Length; j++)
        {
            Mover a = movers[i], b = movers[j]; if (!a.active || !b.active || Flat(At(a, 0), At(b, 0)) > 400) continue;
            for (float s = -a.back; s <= a.front; s += .8f) for (float t = -b.back; t <= b.front; t += .8f) smallestGap = Mathf.Min(smallestGap, Mathf.Sqrt(Flat(At(a, s), At(b, t))) - a.half - b.half);
        }
    }
}
