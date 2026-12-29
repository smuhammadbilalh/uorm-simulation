using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Lays the lanes and puts the moving vehicles on them. Call after everything solid (buildings, trees, parked cars) is in place.
public static class TrafficFactory
{
    static Vector3 W(float x, float y) => CampusBuilder.W(x, y);
    static Vector3 Cross => CampusBuilder.Cross; static Vector3 Garden => CampusBuilder.Garden; static Vector3 Admin => CampusBuilder.Admin;
    static Vector3 Right(Vector3 d) => new(d.z, 0, -d.x);
    static Vector3 AdminAt(float x, float z) { var f = (Garden - Admin).normalized; return Admin + Right(f) * x + f * z; }

    // ---------------------------------------------------------------- lanes. The road points repeat those in CampusBuilder, GroundsBuilder and OldCampusBuilder.

    static float Length(List<Vector3> p) { float l = 0; for (int i = 1; i < p.Count; i++) l += (p[i] - p[i - 1]).magnitude; return l; }
    /// Even steps of about a metre.
    static List<Vector3> Even(List<Vector3> a, bool closed = false)
    {
        if (closed) a = a.Append(a[0]).ToList(); float l = Length(a); int n = Mathf.CeilToInt(l), k = 0; float run = 0; var o = new List<Vector3>();
        for (int i = 0; i < (closed ? n : n + 1); i++) { float s = l * i / n; while (k < a.Count - 2 && run + (a[k + 1] - a[k]).magnitude < s) { run += (a[k + 1] - a[k]).magnitude; k++; } var d = a[k + 1] - a[k]; o.Add(a[k] + d.normalized * (s - run)); }
        return o;
    }
    static List<Vector3> Path(params Vector3[] k) => Even(CampusBuilder.Smooth(k));
    static List<Vector3> Back(List<Vector3> p) { var q = new List<Vector3>(p); q.Reverse(); return q; }
    static int Near(List<Vector3> p, Vector3 at) { int b = 0; for (int i = 1; i < p.Count; i++) if ((p[i] - at).sqrMagnitude < (p[b] - at).sqrMagnitude) b = i; return b; }
    /// The part between two places, cut short at both ends.
    static List<Vector3> Part(List<Vector3> p, Vector3 from, Vector3 to, int cut0, int cut1) { int a = Near(p, from) + cut0, b = Near(p, to) - cut1; if (b - a < 1) throw new Exception("Traffic: road part runs backwards"); return p.GetRange(a, b - a + 1); }
    static List<Vector3> Cut(List<Vector3> p, int cut0, int cut1) => Part(p, p[0], p[^1], cut0, cut1);
    /// Lane on the left of the direction of travel; the offset may start or end at another value and changes over 30 m.
    static List<Vector3> Lane(List<Vector3> p, float off, float first = -1, float last = -1)
    {
        float l = Length(p); int n = p.Count;
        return p.Select((q, i) =>
        {
            var d = (p[Mathf.Min(i + 1, n - 1)] - p[Mathf.Max(i - 1, 0)]).normalized; float s = l * i / (n - 1), o = off;
            if (first >= 0) o = Mathf.Lerp(first, o, Mathf.SmoothStep(0, 1, s / 30)); if (last >= 0) o = Mathf.Lerp(last, o, Mathf.SmoothStep(0, 1, (l - s) / 30)); return q - Right(d) * o;
        }).ToList();
    }
    /// Joins the parts into one closed lane with round corners.
    static List<Vector3> Loop(params List<Vector3>[] parts)
    {
        var o = new List<Vector3>();
        for (int k = 0; k < parts.Length; k++)
        {
            var a = parts[k]; var b = parts[(k + 1) % parts.Length]; o.AddRange(a); Vector3 p = a[^1], q = b[0], u = (a[^1] - a[^2]).normalized, v = (b[1] - b[0]).normalized;
            float chord = (q - p).magnitude, th = Mathf.Max(.02f, Mathf.Abs(Mathf.Atan2(u.x * v.z - u.z * v.x, u.x * v.x + u.z * v.z))), h = chord * (4 / 3f * Mathf.Tan(th / 4)) / (2 * Mathf.Sin(th / 2));
            for (int i = 1; i < 24; i++) { float t = i / 24f, m = 1 - t; o.Add(m * m * m * p + 3 * m * m * t * (p + u * h) + 3 * m * t * t * (q - v * h) + t * t * t * q); }
        }
        return Even(o, true);
    }

    static readonly string[] Names = { "Admin loop", "Outer loop", "Old campus loop", "Long loop", "Garden and Admin loop" };
    /// Five one-way circuits. Narrow roads are only ever used in one direction, away from the cars parked beside them.
    public static List<Vector3>[] Circuits()
    {
        Vector3 toG = (Garden - Cross).normalized, toA = (Admin - Cross).normalized, so = (W(655, 1040) - Cross).normalized, no = (W(712, 760) - Cross).normalized; const float Dual = 3.7f;
        var south = Path(W(625, 1165) + Vector3.forward * 9, W(637, 1090), W(655, 1030), Cross + so * 13); var north = Path(Cross + no * 13, W(712, 760), W(730, 700), W(770, 655));
        var gardenWay = Path(Cross + toG * 13, Garden - toG * 65); var adminWay = Path(Cross + toA * 13, Admin - toA * 34);
        var right = Path(W(906, 885), W(1010, 903), W(1128, 925), W(1158, 908), W(1166, 880), W(1183, 780), W(1200, 690), W(1240, 540), W(1290, 320), W(1328, 140));
        var crossRoad = Path(AdminAt(37, 28), AdminAt(50, 28), W(909, 790), W(921, 671)); var left = Path(W(217, 1050), W(252, 860), W(300, 600), W(352, 370), W(395, 172)); var top = Path(W(305, 155), W(395, 172), W(560, 200), W(640, 221), W(679, 228));
        var link = Path(W(1070, 655), W(1130, 671), W(1199, 692)); var west = Path(W(748, 641), W(673, 625), W(607, 608), W(540, 606), W(405, 600), W(300, 600)); var oldNorth = Path(W(790, 628), W(799, 598), W(815, 515), W(832, 432), W(841, 370), W(851, 290));
        var ring = Path(W(800, 648), W(873, 663), W(911, 668), W(957, 677), W(998, 687), W(1040, 688), W(1062, 675), W(1073, 648), W(1094, 557), W(1115, 465), W(1136, 348), W(1141, 292), W(1119, 261), W(1060, 219), W(1019, 213), W(915, 190), W(832, 173), W(740, 152), W(702, 150), W(686, 166), W(677, 248), W(648, 357), W(638, 432), W(623, 515), W(608, 605));
        var lawn = Path(W(677, 250), W(765, 268), W(851, 290));

        var goOut = Lane(Cut(north, 1, 3), Dual); var goIn = Lane(Cut(Back(north), 5, 1), Dual);                              // boulevard between the crossroads and the old campus
        var crossDown = Back(crossRoad); var court = Lane(new List<Vector3> { AdminAt(29, 28), AdminAt(18, 28), AdminAt(7, 28) }, 1.5f); var adminOut = Lane(Cut(Back(adminWay), 3, 1), Dual);
        var ringEast = Lane(Part(ring, ring[0], W(921, 671), 6, 9), 1.5f); var ringDown = Lane(Part(ring, W(677, 250), W(608, 605), 8, 9), 1.5f); var westIn = Lane(Part(Back(west), W(608, 605), W(748, 641), 9, 4), 1.9f);
        float e = Mathf.Atan2(Cross.z - Garden.z, Cross.x - Garden.x) * Mathf.Rad2Deg; var garden = Enumerable.Range(0, 166).Select(i => Garden + CampusBuilder.Polar(60.4f, e - 15 - i * 2)).ToList();
        var gardenIn = Lane(Cut(gardenWay, 1, 8), Dual); var gardenOut = Lane(Cut(Back(gardenWay), 8, 1), Dual);

        return new[]
        {
            Loop(goOut, ringEast, Lane(Part(crossDown, W(921, 671), AdminAt(37, 28), 9, 1), 1.5f), court, adminOut),
            Loop(goOut, Lane(Part(ring, ring[0], W(1062, 675), 6, 8), 1.5f), Lane(Cut(link, 6, 9), 1.5f), Lane(Part(Back(right), W(1199, 692), right[0], 9, 10), 1.5f), Lane(Part(crossDown, right[0], AdminAt(37, 28), 9, 1), 1.5f), court, adminOut),
            Loop(Lane(Cut(south, 4, 1), Dual, 6.3f), goOut, Lane(Cut(oldNorth, 5, 9), 1.9f), Lane(Cut(Back(lawn), 8, 8), 1.2f), ringDown, westIn, goIn, Lane(Cut(Back(south), 1, 4), Dual, -1, 6.3f)),
            Loop(Lane(Cut(north, 1, 13), Dual), Lane(Cut(west, 11, 9), 1.9f), Lane(Part(left, W(300, 600), W(395, 172), 9, 9), 1.5f), Lane(Part(top, W(395, 172), W(679, 228), 9, 9), 1.5f), Lane(Part(ring, W(679, 228), W(608, 605), 9, 9), 1.5f), westIn, goIn, gardenIn, garden, gardenOut),
            Loop(gardenIn, garden, gardenOut, Lane(Cut(adminWay, 1, 1), Dual, -1, 7), Lane(Cut(Back(adminWay), 1, 1), Dual, 7)),
        };
    }

    /// Junctions: centre and radius.
    static (Vector3 at, float r)[] Junctions => new[] { (Cross, 18f), (new Vector3(107, 0, 366), 18), (W(921, 671), 10), (W(906, 885), 11), (W(608, 605), 11), (W(677, 250), 10), (W(679, 228), 6), (Garden - (Garden - Cross).normalized * 66, 15), (AdminAt(0, 34), 14) };
    public static TrafficBrain.Road Road(List<Vector3> p)
    { var js = Junctions; return new TrafficBrain.Road { points = p.ToArray(), zone = p.Select(q => Array.FindIndex(js, j => new Vector2(q.x - j.at.x, q.z - j.at.z).magnitude < j.r) + 1).ToArray() }; }

    // ---------------------------------------------------------------- vehicles

    public enum Kind { Car, Small, Bus, Rickshaw, Bike }
    static readonly Color White = new(.92f, .92f, .90f), Silver = new(.62f, .64f, .66f), Red = new(.55f, .04f, .05f), Black = new(.03f, .03f, .035f);
    /// Which lane, how fast in km/h, and the colours of paint and shirt. The first four are kept on Low quality.
    static readonly (Kind kind, int road, float kmh, float start, Color paint, Color shirt)[] Fleet =
    {
        (Kind.Small, 2, 32, .02f, White, new Color(.55f, .62f, .70f)), (Kind.Bus, 4, 24, .60f, White, Black), (Kind.Rickshaw, 0, 25, .55f, White, new Color(.62f, .55f, .42f)), (Kind.Bike, 1, 34, .35f, Red, new Color(.80f, .80f, .76f)),
        (Kind.Car, 3, 35, .30f, Silver, new Color(.30f, .36f, .45f)), (Kind.Bike, 2, 30, .45f, Black, new Color(.32f, .42f, .60f)), (Kind.Small, 1, 30, .80f, Red, new Color(.70f, .70f, .68f)),
    };
    public static void Size(Kind k, TrafficBrain.Mover v)
    {
        switch (k)
        {
            case Kind.Car: v.front = v.back = 1.95f; v.axleFront = 1.17f; v.axleRear = 1.28f; v.half = .87f; break;
            case Kind.Small: v.front = v.back = 1.75f; v.axleFront = 1.13f; v.axleRear = 1.2f; v.half = .77f; break;
            case Kind.Bus: v.front = v.back = 4.65f; v.axleFront = 2.75f; v.axleRear = 2.35f; v.half = 1.23f; break;
            case Kind.Rickshaw: v.front = 1.3f; v.back = 1.5f; v.axleFront = .98f; v.axleRear = .82f; v.half = .66f; break;
            case Kind.Bike: v.front = v.back = 1f; v.axleFront = v.axleRear = .62f; v.half = .38f; break;
        }
    }

    public static T[] Start<T>(TrafficBrain.Road[] roads) where T : TrafficBrain.Mover, new()
    {
        var all = Fleet.Select(f => { var v = new T { road = f.road, cruise = f.kmh / 3.6f, active = false }; Size(f.kind, v); return v; }).ToArray(); var brain = new TrafficBrain(roads, all);
        for (int i = 0; i < all.Length; i++) { all[i].along = brain.roads[all[i].road].length * Fleet[i].start; if (!brain.MakeRoom(all[i], true)) throw new Exception("Traffic: no room for vehicle " + i); }
        return all;
    }

    public static void Build(Transform root)
    {
        Physics.SyncTransforms(); var o = new GameObject("Traffic").AddComponent<Traffic>(); o.transform.SetParent(root, false); var lanes = Circuits();
        for (int k = 0; k < lanes.Length; k++) Settle(lanes[k], Fleet.Where(f => f.road == k).Max(f => { var m = new TrafficBrain.Mover(); Size(f.kind, m); return m.half; }), Names[k]);
        o.roads = lanes.Select(Road).ToArray(); o.vehicles = Start<Traffic.Vehicle>(o.roads); var brain = new TrafficBrain(o.roads, o.vehicles);
        for (int i = 0; i < Fleet.Length; i++)
        {
            var v = o.vehicles[i]; Make(Fleet[i].kind, Fleet[i].paint, Fleet[i].shirt, v, o.transform);
            Vector3 f = brain.At(v, v.axleFront), r = brain.At(v, -v.axleRear), d = (f - r).normalized; v.t.SetPositionAndRotation(r + d * v.axleRear, Quaternion.LookRotation(d));
        }
        Debug.Log($"TRAFFIC {o.vehicles.Length} vehicles on {lanes.Length} circuits, {string.Join(", ", o.roads.Select(q => q.points.Length))} m");
    }

    /// Puts the lane on the road surface and eases it sideways round anything solid beside it.
    static void Settle(List<Vector3> p, float half, string name)
    {
        int n = p.Count; Vector3 Way(int i) => (p[(i + 1) % n] - p[(i + n - 1) % n]).normalized; var push = new float[n]; var hits = new Collider[24]; var way = Enumerable.Range(0, n).Select(Way).ToArray();
        string Blocked(int i, float off)
        {
            int c = Physics.OverlapBoxNonAlloc(p[i] + Right(way[i]) * off + Vector3.up * 1.05f, new Vector3(half + .25f, .55f, .8f), hits, Quaternion.LookRotation(way[i]), ~0, QueryTriggerInteraction.Ignore);
            for (int k = 0; k < c; k++) if (!(hits[k] is TerrainCollider) && !(hits[k] is CharacterController) && !(hits[k] is WheelCollider)) return hits[k].name;
            return null;
        }
        for (int i = 0; i < n; i++) { if (Blocked(i, 0) == null) continue; for (float a = .3f; a < 2.2f; a += .3f) { if (Blocked(i, a) == null) { push[i] = a; break; } if (Blocked(i, -a) == null) { push[i] = -a; break; } } }
        var wide = new float[n]; for (int i = 0; i < n; i++) for (int k = -9; k <= 9; k++) { float q = push[(i + k + n) % n]; if (Mathf.Abs(q) > Mathf.Abs(wide[i])) wide[i] = q; }
        var soft = new float[n]; for (int i = 0; i < n; i++) { float s = 0; for (int k = -8; k <= 8; k++) s += wide[(i + k + n) % n]; soft[i] = s / 17; }
        int bad = 0; string what = ""; for (int i = 0; i < n; i++) { var b = Blocked(i, soft[i]); if (b != null) { bad++; if (what == "") what = $"{b} at {p[i]}"; } }
        for (int i = 0; i < n; i++) p[i] += Right(way[i]) * soft[i];
        var high = new float[n];
        for (int i = 0; i < n; i++) foreach (var h in Physics.RaycastAll(new Vector3(p[i].x, 1.6f, p[i].z), Vector3.down, 3, ~0, QueryTriggerInteraction.Ignore)) if (!h.collider.attachedRigidbody && h.normal.y > .7f && h.point.y < .3f) high[i] = Mathf.Max(high[i], h.point.y);
        for (int i = 0; i < n; i++) { float s = 0; for (int k = -2; k <= 2; k++) s += high[(i + k + n) % n]; p[i] = new Vector3(p[i].x, s / 5, p[i].z); }
        Debug.Log($"TRAFFIC {name}: {n} m, moved aside {push.Count(q => q != 0)} m, still blocked {bad} m {what}"); if (bad > 0) Debug.LogWarning($"TRAFFIC {name} is blocked by {what}");
    }

    static void Make(Kind kind, Color colour, Color shirt, Traffic.Vehicle v, Transform parent)
    {
        var g = new GameObject(kind.ToString()); g.transform.SetParent(parent, false); v.t = g.transform; v.tilt = CarFactory.Child("Body", v.t, Vector3.zero); var paint = CarFactory.Paint(colour); var cloth = CarFactory.Cloth(shirt);
        var near = new List<Renderer>(); var far = new List<Renderer>(); var wheels = new List<Transform>(); var radius = new List<float>(); float h = 1.5f; var lampAt = new Vector3(0, .65f, v.front);
        MeshRenderer Part(string file, Vector3 at, bool always, Transform to = null) { var r = CarFactory.Part(file, to ? to : v.tilt, paint, cloth); r.transform.localPosition = at; near.Add(r); if (always) far.Add(r); return r; }
        void Wheel(string file, float x, float z, float r, float scale, Transform to)
        {
            var p = CarFactory.Child("Wheel", to, new Vector3(x, r, z)); var m = Part(file, Vector3.zero, true, p); m.transform.localScale = Vector3.one * scale;
            if (x != 0 && x < 0 == CarFactory.FacesRight(m)) m.transform.localRotation = Quaternion.Euler(0, 180, 0); wheels.Add(p); radius.Add(r);
        }
        switch (kind)
        {
            case Kind.Car: case Kind.Small:
                var s = kind == Kind.Car ? CarFactory.Sedan : CarFactory.Hatch; v.body = Part(s.body, Vector3.zero, true); Part("CarInterior", Vector3.zero, false).transform.localScale = s.inside; Part("CarColumn", s.hub, false); Part("CarSteer", s.hub, false).transform.localRotation = Quaternion.Euler(24, 0, 0);
                Part("TrafficDriver", new Vector3(s.hub.x, s.seat, s.hub.z - .36f), false); foreach (float z in new[] { s.front, s.rear }) foreach (int x in new[] { -1, 1 }) Wheel("CarWheel", x * s.track, z, s.radius, s.radius / .305f, v.t);
                break;
            case Kind.Bus: v.body = Part("CarBus", Vector3.zero, true); h = 3; lampAt.y = .84f; v.voice = 2; v.pitch = .68f; break;
            case Kind.Rickshaw:
                v.body = Part("TrafficRickshaw", Vector3.zero, true); Part("TrafficRickshawDriver", Vector3.zero, false); Wheel("TrafficRickshawWheel", 0, .98f, .225f, 1, v.t); foreach (int x in new[] { -1, 1 }) Wheel("TrafficRickshawWheel", x * .555f, -.82f, .225f, 1, v.t);
                v.steering = 1; v.voice = 1; v.pitch = 1.05f; h = 1.72f; break;
            case Kind.Bike:
                v.body = Part("TrafficBike", Vector3.zero, true); Part("TrafficRider", Vector3.zero, true); v.steering = 0; v.twoWheels = true; v.voice = 1; v.pitch = 1.3f; h = 1.65f; lampAt.y = .85f;
                foreach (float z in new[] { .62f, -.62f }) Wheel("TrafficBikeWheel", 0, z, .29f, 1, v.tilt); break;      // these wheels lean with the bike
        }
        v.wheels = wheels.ToArray(); v.radius = radius.ToArray(); v.headSlot = CarFactory.Slot(v.body, "CarHeadlight"); v.tailSlot = CarFactory.Slot(v.body, "CarTail");
        v.rb = g.AddComponent<Rigidbody>(); v.rb.isKinematic = true; v.rb.useGravity = false; v.rb.interpolation = RigidbodyInterpolation.Interpolate;
        var b = g.AddComponent<BoxCollider>(); b.center = new Vector3(0, .25f + (h - .25f) / 2, (v.front - v.back) / 2); b.size = new Vector3(v.half * 2, h - .25f, v.front + v.back);
        v.lamp = CarFactory.HeadLight(v.t, lampAt, 0); v.lamp.spotAngle = 88;
        var lod = g.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(.09f, near.ToArray()), new LOD(kind == Kind.Bus ? .012f : .010f, far.ToArray()) }); lod.RecalculateBounds();
    }
}
