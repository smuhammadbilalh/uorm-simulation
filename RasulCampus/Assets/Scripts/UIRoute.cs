using System.Collections.Generic;
using UnityEngine;

/// Finds the way along the campus roads to a chosen point.
/// The road lines repeat the ones in CampusBuilder, GroundsBuilder and OldCampusBuilder: change them together.
public class UIRoute
{
    const float OffRoad = 3.5f;
    static List<Vector3> nodes; static List<List<(int to, float far)>> links;

    public bool Active { get; private set; }
    public Vector3 Goal { get; private set; }
    public string Title { get; private set; } = "";
    /// From the visitor to the goal. Changes with every Update.
    public readonly List<Vector3> path = new();
    public float Metres { get; private set; }

    float[] left; int[] next;

    static Vector3 W(float x, float y) => new((x - 625) * .7f, 0, (1165 - y) * .7f);

    static void MakeRoads()
    {
        nodes = new(); links = new(); var line = new List<int>(); var ends = new List<int>();
        Vector3 garden = W(475, 885), cross = W(685, 922), admin = W(935, 966), front = (garden - admin).normalized, side = new(front.z, 0, -front.x), toGarden = (garden - cross).normalized;
        Vector3 At(float x, float z) => admin + side * x + front * z;
        int lines = 0;
        void Link(int a, int b) { float d = (nodes[a] - nodes[b]).magnitude; links[a].Add((b, d)); links[b].Add((a, d)); }
        void Road(params Vector3[] k)
        {
            int before = nodes.Count;
            for (int i = 0; i < k.Length - 1; i++)
            {
                Vector3 a = k[Mathf.Max(i - 1, 0)], b = k[i], c = k[i + 1], d = k[Mathf.Min(i + 2, k.Length - 1)]; int n = Mathf.Max(1, Mathf.RoundToInt((c - b).magnitude / 7));
                for (int j = 0; j < n + (i == k.Length - 2 ? 1 : 0); j++) { float t = (float)j / n; nodes.Add(.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t)); links.Add(new()); line.Add(lines); }
            }
            for (int i = before + 1; i < nodes.Count; i++) Link(i - 1, i);
            ends.Add(before); ends.Add(nodes.Count - 1); lines++;
        }
        Road(W(-300, 960), W(60, 1080), W(330, 1165), W(625, 1235), W(960, 1330), W(1400, 1440));
        Road(new Vector3(0, 0, -49), new Vector3(4.6f, 0, -20), new Vector3(4.6f, 0, 6), W(637, 1090), W(655, 1030), cross);
        Road(cross, W(712, 760), W(730, 700), W(770, 655), W(790, 628), W(799, 598), W(815, 515), W(832, 432), W(841, 370), W(851, 290), W(765, 268), W(677, 250));
        Road(cross, garden - toGarden * 60); Road(cross, admin + front * 34, At(0, 28));
        var ring = new Vector3[25]; float first = Mathf.Atan2(cross.z - garden.z, cross.x - garden.x); for (int i = 0; i < 25; i++) { float a = first + i * Mathf.PI / 12; ring[i] = garden + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 60; }
        Road(ring);
        Road(W(770, 655), W(748, 641), W(673, 625), W(607, 608), W(540, 606), W(405, 600), W(300, 600));
        Road(W(770, 655), W(800, 648), W(873, 663), W(911, 668), W(957, 677), W(998, 687), W(1040, 688), W(1062, 675), W(1073, 648), W(1094, 557), W(1115, 465), W(1136, 348));
        Road(W(1136, 348), W(1141, 292), W(1119, 261), W(1060, 219), W(1019, 213), W(915, 190), W(832, 173), W(740, 152), W(702, 150), W(686, 166), W(677, 248), W(648, 357), W(638, 432), W(623, 515), W(608, 605));
        Road(W(912, 668), W(928, 590), W(944, 494));
        Road(At(37, 28), At(50, 28), W(909, 790), W(921, 671)); Road(At(-43, 28), At(-37, 28), At(0, 28), At(37, 28)); Road(At(-43, 28), W(873, 1020), W(856, 1034));
        Road(W(906, 885), W(1010, 903), W(1128, 925), W(1158, 908), W(1166, 880), W(1183, 780), W(1200, 690), W(1240, 540), W(1290, 320), W(1328, 140));
        Road(W(217, 1050), W(252, 860), W(300, 600), W(352, 370), W(395, 172)); Road(W(305, 155), W(395, 172), W(560, 200), W(640, 221), W(679, 228)); Road(W(1070, 655), W(1130, 671), W(1199, 692));
        // join roads where they meet
        for (int i = 0; i < nodes.Count; i++) for (int j = i + 1; j < nodes.Count; j++) if (line[i] != line[j] && (nodes[i] - nodes[j]).sqrMagnitude < 81) Link(i, j);
        foreach (int e in ends)
        {
            int best = -1; float d = 26 * 26; for (int j = 0; j < nodes.Count; j++) if (line[j] != line[e]) { float q = (nodes[j] - nodes[e]).sqrMagnitude; if (q < d) { d = q; best = j; } }
            if (best >= 0 && d >= 81) Link(e, best);
        }
    }

    public void Set(Vector3 goal, string title)
    {
        if (nodes == null) MakeRoads();
        goal.y = 0; Goal = goal; Title = title; Active = true; int n = nodes.Count; left = new float[n]; next = new int[n]; var done = new bool[n];
        for (int i = 0; i < n; i++) { left[i] = float.MaxValue; next[i] = -1; }
        // roads near the goal are all possible ends; the walk from road to goal counts more, so the way stays on roads
        int near = 0; for (int i = 1; i < n; i++) if ((nodes[i] - goal).sqrMagnitude < (nodes[near] - goal).sqrMagnitude) near = i;
        float reach = (nodes[near] - goal).magnitude + 15; for (int i = 0; i < n; i++) { float d = (nodes[i] - goal).magnitude; if (d <= reach) left[i] = d * OffRoad; }
        for (int k = 0; k < n; k++)
        {
            int a = -1; for (int i = 0; i < n; i++) if (!done[i] && left[i] < float.MaxValue && (a < 0 || left[i] < left[a])) a = i;
            if (a < 0) break;
            done[a] = true; foreach (var (b, far) in links[a]) if (left[a] + far < left[b]) { left[b] = left[a] + far; next[b] = a; }
        }
    }
    public void Clear() { Active = false; path.Clear(); Title = ""; }

    public void Update(Vector3 me)
    {
        if (!Active) return;
        me.y = 0; path.Clear(); path.Add(me); float direct = (Goal - me).magnitude; int at = -1; float best = direct * OffRoad;
        if (direct > 35) for (int i = 0; i < nodes.Count; i++) { if (left[i] == float.MaxValue) continue; float d = (nodes[i] - me).magnitude * OffRoad + left[i]; if (d < best) { best = d; at = i; } }
        for (int guard = 0; at >= 0 && guard < 5000; guard++) { path.Add(nodes[at]); at = next[at]; }
        path.Add(Goal); Metres = 0; for (int i = 1; i < path.Count; i++) Metres += (path[i] - path[i - 1]).magnitude;
    }
}
