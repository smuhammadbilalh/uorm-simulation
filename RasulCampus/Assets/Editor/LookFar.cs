using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using static CampusBuilder;

/// Land beyond the campus wall: villages, poles along the public road, rows of trees and an outer plain that fade into the haze.
public static class LookFar
{
    static float Apart(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    public static void Build(Transform root, List<Vector3> road)
    {
        var o = new GameObject("Beyond the campus").transform; o.SetParent(root); int made = 0;
        // plain under and far past the terrain, so the land has no edge: it ends only where the haze is complete
        var plain = new MB(); plain.Poly("FarLand", Vector3.up, new(-6000, -.6f, -6000), new(6000, -.6f, -6000), new(6000, -.6f, 6000), new(-6000, -.6f, 6000)); plain.Make("Outer plain", o, false).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        for (int i = 0; i < 3; i++) { var c = road[(int)(road.Count * (.12f + i * .36f))] + Vector3.back * R(75, 100); if (Mathf.Abs(c.x) > 100) Village(o, c, made++); }     // along the public road
        for (int tries = 0; tries < 400 && made < 9; tries++) { var c = new Vector3(100, 0, 370) + Polar(R(560, 760), R(0, 360)); if (FromOutline(c) > 105) Village(o, c, made++); }
        // poles and wires on the far side of the public road
        var b = new MB(); Vector3 last = Vector3.zero; float run = 30;
        for (int i = 0; i < road.Count - 1; i++)
        {
            var d = road[i + 1] - road[i]; run += d.magnitude; if (run < 38) continue; run = 0; d.Normalize(); var s = new Vector3(d.z, 0, -d.x); if (s.z > 0) s = -s; var p = road[i] + s * 9.5f;
            b.Cyl("Concrete", p.x, p.z, 0, 8.4f, .15f, .09f, 6); b.m = Matrix4x4.TRS(p, Quaternion.Euler(0, Yaw(d), 0), Vector3.one); b.Box("Steel", -.9f, .9f, 7.7f, 7.8f, -.05f, .05f); b.m = Matrix4x4.identity;
            if (last != Vector3.zero) foreach (int k in new[] { -1, 0, 1 }) for (int j = 0; j < 6; j++)
            {
                var from = last; Vector3 Wire(float t) => Vector3.Lerp(from, p, t) + s * (.8f * k) + Vector3.up * (7.85f - 3.6f * t * (1 - t)); Vector3 q = Wire(j / 6f), e = Wire((j + 1) / 6f), up = Vector3.up * .03f;
                b.Poly("BlackMetal", s, q, e, e + up, q + up); b.Poly("BlackMetal", -s, q, e, e + up, q + up);
            }
            last = p;
        }
        b.Make("Roadside poles", o);
        // two rings of distant trees
        foreach (var (r, h) in new[] { (790f, 13f), (1130f, 19f) })
        {
            var t = new MB(); int n = Mathf.RoundToInt(Mathf.PI * 2 * r / (h * 8)); var centre = new Vector3(100, -.3f, 370);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = centre + Polar(r, i * 360f / n), q = centre + Polar(r, (i + 1) * 360f / n), y = Vector3.up * (h * R(.8f, 1.15f)), N = Vector3.up; float a = i % 2 == 0 ? .002f : .998f;
                t.Raw("TreeLine", new[] { p, q, q + y, p + y }, new[] { N, N, N, N }, new[] { new Vector2(a, .01f), new Vector2(1 - a, .01f), new Vector2(1 - a, .99f), new Vector2(a, .99f) });
            }
            t.Make($"Tree line {r}", o, false).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    static void Village(Transform o, Vector3 c, int id)
    {
        var b = new MB(); var placed = new List<Vector3>(); float turn = R(0, 90); string[] paint = { "VillageBrick", "VillageCream", "VillageBrick", "VillageWhite", "VillagePink", "VillageBrick" };
        for (int i = 0; i < 120 && placed.Count < 15; i++)
        {
            var p = c + Polar(R(0, 62), R(0, 360)); if (FromOutline(p) < 45 || NearRoad(p) < 24 || placed.Any(q => Apart(p, q) < 19)) continue; placed.Add(p);
            b.m = Matrix4x4.TRS(p, Quaternion.Euler(0, turn + 90 * (int)R(0, 4) + R(-6, 6), 0), Vector3.one); float w = R(3.4f, 5), d = R(3, 4.4f), h = R(0, 1) < .3f ? 6.4f : 3.4f; string m = paint[(int)R(0, 5.99f)];
            b.Box(m, -w, w, 0, h, -d, d); b.Box("VillageRoof", -w + .2f, w - .2f, h, h + .03f, -d + .2f, d - .2f); LookBuildings.Parapet(b, m, -w, w, -d, d, h, .7f);
            b.Box("DarkWood", -.6f, .6f, 0, 2.2f, d, d + .05f); for (float y = 1.1f; y < h; y += 3) foreach (int s in new[] { -1, 1 }) b.Box("DarkFrame", s * w * .6f - .5f, s * w * .6f + .5f, y, y + 1.1f, d, d + .04f);
            if (R(0, 1) < .5f) b.Box(m, -w + .01f, -w + 2.6f, h, h + 2.4f, -d + .01f, -d + 2.6f);              // stair room
            if (R(0, 1) < .5f) b.Cyl("TankBlue", w - 1, -d + 1, h, h + 1.3f, .5f, .5f, 8);
            if (R(0, 1) < .6f)                                                                                 // yard wall with an opening
            { float y = d + R(3, 5); foreach (int s in new[] { -1, 1 }) { b.Box("VillageBrick", s > 0 ? 1.5f : -w, s > 0 ? w : -1.5f, 0, 1.9f, y, y + .2f); b.Box("VillageBrick", s * w - .1f, s * w + .1f, 0, 1.9f, d, y); } }
        }
        b.m = Matrix4x4.identity; if (placed.Count == 0) return; b.Make("Village " + id, o);
        for (int i = 0; i < 16; i++) { var p = c + Polar(R(10, 75), R(0, 360)); if (FromOutline(p) > 25 && NearRoad(p) > 22 && placed.All(q => Apart(p, q) > 12)) Put(Plant(i % 3 == 0 ? "Tree2" : i % 3 == 1 ? "Tree1" : "Eucalyptus"), p, R(0, 360), o, R(.8f, 1.2f)); }
    }
}
