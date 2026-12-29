using System;
using System.Collections.Generic;
using UnityEngine;

/// Ordinary students walking along fixed paths. They steer (no NavMesh), keep to the right, step round each other and the visitor,
/// get out of the way of a moving car, and stop now and then. Some stand talking, look at a phone or sit on a bench.
public class Crowd : MonoBehaviour
{
    [Serializable] public class Walker
    {
        public Person person; public int path; public float speed = 1.35f, along; public int direction = 1;
        public bool stays; public Vector3 home; public float homeYaw;      // stands or sits in one place
        [NonSerialized] public Transform t; [NonSerialized] public Vector3 pos; [NonSerialized] public float heading, pause, pace, floor, side, nextPause, owed; [NonSerialized] public bool shown, turning;
    }
    [Serializable] public class Path { public Vector3[] points; public bool closed; [NonSerialized] public float[] at; [NonSerialized] public float length; }

    public Walker[] walkers = new Walker[0]; public Path[] paths = new Path[0];
    public float animateWithin = 80, showWithin = 160;
    Explorer visitor; int frame; Vector3 carAt, carSpeed; System.Random rnd = new(41); static readonly RaycastHit[] hits = new RaycastHit[8];
    float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

    void Awake()
    {
        visitor = FindFirstObjectByType<Explorer>(); foreach (var p in paths) Measure(p);
        foreach (var w in walkers)
        {
            w.t = w.person.transform; w.pos = w.t.position; w.heading = w.t.eulerAngles.y; w.floor = w.pos.y; w.pace = w.stays ? 0 : w.speed; w.nextPause = R(8, 60); w.shown = true;
            w.person.phase = R(0, 1); w.person.clock = R(0, 100);
        }
    }

    public static void Measure(Path p)
    {
        p.at = new float[p.points.Length]; for (int i = 1; i < p.points.Length; i++) p.at[i] = p.at[i - 1] + Vector3.Distance(p.points[i - 1], p.points[i]);
        p.length = p.at[p.at.Length - 1];
    }
    public static Vector3 Sample(Path p, float s, out Vector3 dir)
    {
        s = p.closed ? Mathf.Repeat(s, p.length) : Mathf.Clamp(s, 0, p.length); int i = 1; while (i < p.at.Length - 1 && p.at[i] < s) i++;
        dir = (p.points[i] - p.points[i - 1]).normalized; return Vector3.Lerp(p.points[i - 1], p.points[i], (s - p.at[i - 1]) / Mathf.Max(1e-4f, p.at[i] - p.at[i - 1]));
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, .1f); if (dt <= 0) return; frame++;
        var eye = visitor && visitor.cam ? visitor.cam.position : Vector3.zero;
        var car = visitor && visitor.mode == Explorer.Mode.Drive ? visitor.Car : null; if (car) { var v = Flat(car.transform.position - carAt) / dt; carSpeed = v.sqrMagnitude < 4900 ? v : Vector3.zero; carAt = car.transform.position; } else carSpeed = Vector3.zero;
        for (int i = 0; i < walkers.Length; i++)
        {
            var w = walkers[i]; float away = visitor ? (w.pos - eye).magnitude : 0; bool show = away < showWithin + (w.shown ? 4 : 0);
            if (show != w.shown) { w.shown = show; w.person.Show(show); }
            if (w.person.act != Person.Act.Sit) Move(w, i, dt, away < animateWithin);
            if (!show) continue;
            w.t.SetPositionAndRotation(w.pos, Quaternion.Euler(0, w.heading, 0)); w.owed += dt;
            if (away < animateWithin && (away < 30 || (frame + i) % (away < 55 ? 2 : 3) == 0)) { w.person.Animate(w.pace, true, w.owed); w.owed = 0; }
            else if (away >= animateWithin) w.owed = 0;
        }
    }

    void Move(Walker w, int index, float dt, bool near)
    {
        float want = w.speed; var goal = w.pos; bool hurry = false, home = false;
        if (near && carSpeed.sqrMagnitude > 1.5f && Mathf.Abs(carAt.y - w.pos.y) < 3)
        {
            // a car is coming: leave its lane by the shorter side
            float v = carSpeed.magnitude; var go = carSpeed / v; var side = new Vector3(go.z, 0, -go.x); var d = Flat(w.pos - carAt); float front = Vector3.Dot(d, go), off = Vector3.Dot(d, side);
            if (front > -1.5f && front < 5 + v * 2.2f && Mathf.Abs(off) < 2.1f) { hurry = true; goal = w.pos + side * ((off >= 0 ? 1 : -1) * 2.5f) - go * .3f; want = 2.8f; w.pause = 0; }
        }
        if (hurry) { }
        else if (w.stays) { goal = w.home; home = Flat(goal - w.pos).sqrMagnitude < .02f; want = home ? 0 : Mathf.Min(1.2f, .35f + Flat(goal - w.pos).magnitude); }
        else
        {
            var p = paths[w.path];
            if (w.pause > 0) { w.pause -= dt; want = 0; }
            else if ((w.nextPause -= dt) < 0) { w.pause = R(2.5f, 9); w.nextPause = R(25, 90); }
            // walk towards a point about a metre further along the path, in the right-hand lane
            for (int k = 0; k < 24; k++)
            {
                goal = Sample(p, w.along, out var dir) + Vector3.Cross(Vector3.up, dir * w.direction) * .5f;
                if (Flat(goal - w.pos).sqrMagnitude > 1.1f) break;
                w.along += w.direction * .1f;
                if (p.closed) w.along = Mathf.Repeat(w.along, p.length);
                else if (w.along >= p.length || w.along <= 0) { w.along = Mathf.Clamp(w.along, 0, p.length); w.direction = -w.direction; if (R(0, 1) < .5f) w.pause = R(1.5f, 6); break; }
            }
        }
        var ahead = Quaternion.Euler(0, w.heading, 0) * Vector3.forward; var right = new Vector3(ahead.z, 0, -ahead.x); float dodge = 0;
        if (near && !hurry && !home)
        {
            for (int j = 0; j < walkers.Length; j++) if (j != index) Avoid(walkers[j].pos, walkers[j].pace * Mathf.Cos((walkers[j].heading - w.heading) * Mathf.Deg2Rad), .5f, 1.9f);
            if (visitor && (visitor.mode == Explorer.Mode.Walk || visitor.mode == Explorer.Mode.Drive))
            {
                bool car = visitor.mode == Explorer.Mode.Drive; var at = visitor.transform.position;
                if (Mathf.Abs(at.y - w.pos.y) < 3) { Avoid(at, 0, car ? 1.7f : .6f, car ? 4 : 2.2f); }
            }
        }
        void Avoid(Vector3 other, float theirPace, float touch, float see)
        {
            var d = Flat(other - w.pos); float m = d.magnitude; if (m > see) return;
            if (m < touch) { w.pos -= (m > .01f ? d / m : right) * Mathf.Min(touch - m, 1.2f * dt); }      // never stand inside one another
            float front = Vector3.Dot(d, ahead), off = Vector3.Dot(d, right); if (front < .1f || Mathf.Abs(off) > touch + .35f) return;
            dodge -= (off > .15f ? 1 : -1) * (1 - m / see) * 1.3f;                                              // straight ahead: both go right
            if (front < 1.1f && theirPace > .1f) want = Mathf.Min(want, theirPace * .85f);
        }
        w.side = Mathf.MoveTowards(w.side, Mathf.Clamp(dodge, -1.2f, 1.2f), 2.5f * dt);
        var to = Flat(goal - w.pos) + right * w.side; float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, error = Mathf.Abs(Mathf.DeltaAngle(w.heading, yaw));
        if (home) { yaw = w.homeYaw; error = 0; }
        w.pace = Mathf.MoveTowards(w.pace, want * Mathf.Clamp(1.25f - error / 90, .3f, 1), (hurry ? 6 : 1.8f) * dt);
        if (want > 0 || home) w.heading = Mathf.MoveTowardsAngle(w.heading, yaw, Mathf.Min(hurry ? 420 : 150, 25 + Mathf.Abs(Mathf.DeltaAngle(w.heading, yaw)) * (hurry ? 8 : 3)) * dt);
        w.pos += Quaternion.Euler(0, w.heading, 0) * Vector3.forward * (w.pace * dt);
        if (near && (frame + index) % 6 == 0) w.floor = Floor(w.pos, goal.y); else if (!near && !w.stays) w.floor = goal.y;
        w.pos.y = Mathf.MoveTowards(w.pos.y, w.floor, 1.2f * dt);
    }

    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
    /// Height of the walkable surface here (kerbs and steps), ignoring the visitor and cars.
    static float Floor(Vector3 at, float otherwise)
    {
        int n = Physics.RaycastNonAlloc(at + Vector3.up * .9f, Vector3.down, hits, 2.2f, ~0, QueryTriggerInteraction.Ignore); float best = float.MinValue;
        for (int i = 0; i < n; i++) if (hits[i].point.y > best && !(hits[i].collider is CharacterController) && !hits[i].collider.attachedRigidbody && !hits[i].collider.GetComponentInParent<CarController>()) best = hits[i].point.y;
        return best > float.MinValue ? best : otherwise;
    }
}
