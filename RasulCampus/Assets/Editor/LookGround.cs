using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static CampusBuilder;

/// The flat plain: paint, dust beside hard surfaces, fields beyond the campus, and grass blades near the camera.
/// Create() makes the bare terrain; Paint() runs last, because it looks down on everything the other builders made.
public static class LookGround
{
    const int A = 2048; const float Size = 3000, Cell = Size / A;
    static readonly Vector3 Origin = new(-Size / 2 + 40, 0, -Size / 2 + 180);
    static TerrainData td;
    // part of the plain that is checked for roads and buildings: x -700..620, z -230..800
    static int X0 => (int)((-700 - Origin.x) / Cell); static int Z0 => (int)((-230 - Origin.z) / Cell); const int NX = 904, NZ = 706;
    static byte[,] kind; static float[,] near;     // 0 open ground, 1 hard, 2 garden lawn; metres to the nearest hard surface

    public static void Create(Transform root)
    {
        td = new TerrainData { heightmapResolution = 129, alphamapResolution = A, baseMapResolution = 2048 }; td.size = new Vector3(Size, 20, Size); AssetDatabase.CreateAsset(td, "Assets/Generated/Terrain.asset");
        td.terrainLayers = new[] { ("grass", 3.6f), ("dry", 5f), ("dirt", 4.5f), ("crop", 7f) }.Select(x =>
        {
            var l = new TerrainLayer { diffuseTexture = Kit.Load(x.Item1), normalMapTexture = Kit.Load(x.Item1 + "_n"), tileSize = Vector2.one * x.Item2, smoothness = 0, metallic = 0 };
            AssetDatabase.CreateAsset(l, $"Assets/Generated/{x.Item1}.terrainlayer"); return l;
        }).ToArray();
        var g = Terrain.CreateTerrainGameObject(td); g.transform.SetParent(root); g.transform.position = Origin + Vector3.down * .02f; g.name = "Ground";
        var t = g.GetComponent<Terrain>(); t.materialTemplate = GraphicsSettings.defaultRenderPipeline.defaultTerrainMaterial; t.basemapDistance = 200; t.shadowCastingMode = ShadowCastingMode.Off;
        t.detailObjectDistance = Kit.GrassDistance; t.detailObjectDensity = 1;
    }

    static float Rnd(float a, float b) => Mathf.Repeat(Mathf.Sin(a * 127.1f + b * 311.7f) * 4375.85f, 1);
    static float Soft(float a, float b, float v) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, v));
    static Vector3 At(int x, int z) => Origin + new Vector3((x + .5f) * Cell, 0, (z + .5f) * Cell);

    /// Looks straight down on every cell and notes what is there.
    static void Survey()
    {
        Physics.SyncTransforms(); kind = new byte[NZ, NX]; near = new float[NZ, NX]; var known = new Dictionary<Collider, (string[] mat, int[] end)>(); int x0 = X0, z0 = Z0;
        for (int z = 0; z < NZ; z++) for (int x = 0; x < NX; x++)
        {
            var p = At(x + x0, z + z0); near[z, x] = 1e3f; string on; float top = 150; RaycastHit h; bool hard;
            do
            {
                on = ""; hard = Physics.Raycast(new Vector3(p.x, top, p.z), Vector3.down, out h, top + 10, ~0, QueryTriggerInteraction.Ignore) && h.collider is not TerrainCollider; if (!hard) break;
                if (!known.TryGetValue(h.collider, out var k))
                {
                    k = (new string[0], new int[0]); var r = h.collider.GetComponent<MeshRenderer>();
                    if (h.collider is MeshCollider mc && mc.sharedMesh && r) k = (r.sharedMaterials.Select(m => m ? m.name : "").ToArray(), Enumerable.Range(0, mc.sharedMesh.subMeshCount).Select(i => mc.sharedMesh.GetSubMesh(i)).Select(s => s.indexStart + s.indexCount).ToArray());
                    known[h.collider] = k;
                }
                for (int i = 0; i < k.end.Length && i < k.mat.Length; i++) if (h.triangleIndex * 3 < k.end[i]) { on = k.mat[i]; break; }
                top = h.point.y - .05f;
            } while (top > 3 && (on == "BlackMetal" || on == "Steel"));      // look through wires and masts
            if (!hard) continue;
            if (on == "Lawn" && Mathf.Abs(h.point.y - .1f) < .04f) kind[z, x] = 2; else { kind[z, x] = 1; near[z, x] = 0; }
        }
        // distance to the nearest hard cell, two sweeps
        void Step(int z, int x, int dz, int dx, float d) { int a = z + dz, b = x + dx; if (a >= 0 && a < NZ && b >= 0 && b < NX) near[z, x] = Mathf.Min(near[z, x], near[a, b] + d * Cell); }
        for (int z = 0; z < NZ; z++) for (int x = 0; x < NX; x++) { Step(z, x, 0, -1, 1); Step(z, x, -1, 0, 1); Step(z, x, -1, -1, 1.414f); Step(z, x, -1, 1, 1.414f); }
        for (int z = NZ - 1; z >= 0; z--) for (int x = NX - 1; x >= 0; x--) { Step(z, x, 0, 1, 1); Step(z, x, 1, 0, 1); Step(z, x, 1, 1, 1.414f); Step(z, x, 1, -1, 1.414f); }
    }

    /// Patchwork of small fields: young wheat, ploughed earth, stubble, rough grass, with earth banks and tracks between.
    static Vector4 Field(Vector3 p, float n)
    {
        float u = p.x * .966f + p.z * .259f + Mathf.PerlinNoise(p.x * .006f + 70, p.z * .006f + 70) * 14, v = -p.x * .259f + p.z * .966f + Mathf.PerlinNoise(p.x * .006f + 90, p.z * .006f + 20) * 14;
        float row = Mathf.Floor(v / 68), fv = Mathf.Repeat(v, 68), wide = 85 + 70 * Rnd(row, 1), shift = u + 60 * Rnd(row, 2), col = Mathf.Floor(shift / wide), fu = Mathf.Repeat(shift, wide);
        if (Mathf.Repeat(row, 4) == 0 && fv < 3.6f) return new(.05f, .15f, .8f, 0);                               // dirt track
        if (Mathf.Min(Mathf.Min(fu, wide - fu), Mathf.Min(fv, 68 - fv)) < 1.3f) return new(.35f, .35f, .3f, 0);   // bank
        float k = Rnd(row + 11, col + 5);
        if (k < .44f) return new(.05f, 0, .18f * n, 1);
        if (k < .62f) return new(0, .22f, .78f, 0);
        if (k < .80f) return new(.05f, .75f, .20f, 0);
        return new(.65f, .3f * n, .15f, 0);
    }

    /// Gives the blades a small map of the ground colour, so their roots match whatever they stand on.
    static void Tint(Color[] px)
    {
        const string file = "Assets/Generated/Textures/groundmap.png"; var t = new Texture2D(NX, NZ, TextureFormat.RGBA32, false); t.SetPixels(px); System.IO.File.WriteAllBytes(file, t.EncodeToPNG()); Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(file); var ti = (TextureImporter)AssetImporter.GetAtPath(file); ti.npotScale = TextureImporterNPOTScale.None; ti.mipmapEnabled = false; ti.wrapMode = TextureWrapMode.Clamp; ti.alphaIsTransparency = false; ti.SaveAndReimport();
        var map = AssetDatabase.LoadAssetAtPath<Texture2D>(file); float wide = NX * Cell, deep = NZ * Cell, x = Origin.x + X0 * Cell, z = Origin.z + Z0 * Cell;
        foreach (var name in new[] { "Tuft", "Straw" }) { var m = Kit.M(name); if (!m.HasProperty("_Ground")) continue; m.SetTexture("_Ground", map); m.SetTextureScale("_DetailAlbedoMap", new Vector2(1 / wide, 1 / deep)); m.SetTextureOffset("_DetailAlbedoMap", new Vector2(-x / wide, -z / deep)); EditorUtility.SetDirty(m); }
    }

    public static void Paint()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew(); Survey(); const int Rows = 128; var map = new float[Rows, A, 4]; int x0 = X0, z0 = Z0;
        var ground = new Color[NZ * NX]; var layer = new[] { "grass", "dry", "dirt", "crop" }.Select(Kit.MeanOf).ToArray(); var lawn = layer[0] * Kit.LawnTint.linear;
        var grass = Enumerable.Range(0, 4).Select(_ => new int[NZ, NX]).ToArray();     // mown lawn, garden lawn, rough grass, straw
        for (int from = 0; from < A; from += Rows)
        {
            for (int j = 0; j < Rows; j++) for (int x = 0; x < A; x++)
            {
                int z = from + j, cx = x - x0, cz = z - z0; var p = At(x, z); bool close = cx >= 0 && cz >= 0 && cx < NX && cz < NZ;
                float n = Mathf.PerlinNoise(p.x * .02f + 50, p.z * .02f + 50) * .6f + Mathf.PerlinNoise(p.x * .09f + 9, p.z * .09f + 9) * .4f, edge = FromOutline(p), tall = .45f; Vector4 w = Field(p, n); float care = 0;
                if (edge < 14)
                {
                    care = close ? Mathf.Max(Mathf.InverseLerp(60, 14, NearRoad(p)), Mathf.InverseLerp(125, 85, (p - Garden).magnitude)) : 0;
                    // smaller patches break up the broad ones; narrow trodden paths wander across the open land
                    float m = n + (Mathf.PerlinNoise(p.x * .27f + 3, p.z * .27f + 8) - .5f) * .26f + (Mathf.PerlinNoise(p.x * .58f + 13, p.z * .58f + 2) - .5f) * .14f, path = 1 - Soft(.004f, .015f, Mathf.Abs(Mathf.PerlinNoise(p.x * .011f + 7, p.z * .011f + 27) - .5f));
                    float dirt = Mathf.Max(Soft(.52f, .72f, m), path * .8f) * (1 - care * .8f), green = Mathf.Clamp01(care * .85f + (.5f - m) * 1.3f) * (1 - dirt);
                    w = Vector4.Lerp(new(green, 1 - dirt - green, dirt, 0), w, Mathf.InverseLerp(2, 14, edge));
                }
                if (close)
                {   // trodden, dusty strip beside kerbs and walls
                    float rough = .6f + .8f * Mathf.PerlinNoise(p.x * .35f + 5, p.z * .35f + 5), dust = Soft(3.2f * rough, .8f, near[cz, cx]) * .72f; w = Vector4.Lerp(w, new(0, .12f, .88f, 0), dust);
                    if (edge < 45 && kind[cz, cx] == 0 && near[cz, cx] > 1.2f)
                    {   // lawn tufts only on real lawn; elsewhere clumps that thin out and get shorter towards bare earth
                        float r = Rnd(x, z), patch = Mathf.PerlinNoise(p.x * .13f + 40, p.z * .13f + 3);
                        if (w.x > .62f && care > .45f) { grass[0][cz, cx] = 11 + (int)(r * 3); tall = 1; }
                        else
                        {
                            float a = Soft(.18f, .62f, w.x) * Soft(.22f, .60f, patch), b = Soft(.18f, .60f, w.y) * Soft(.62f, .30f, patch); grass[2][cz, cx] = (int)(a * 7 + r); grass[3][cz, cx] = (int)(b * 4.5f + Rnd(z, x) * .9f); tall = Mathf.Lerp(.45f, 1, Mathf.Max(a, b));
                        }
                    }
                    if (kind[cz, cx] == 2 && near[cz, cx] > 1.6f) grass[1][cz, cx] = 11 + (int)(Rnd(x, z) * 3);
                }
                float sum = w.x + w.y + w.z + w.w; if (close) { bool on = kind[cz, cx] == 2; var c = on ? lawn : (layer[0] * w.x + layer[1] * w.y + layer[2] * w.z + layer[3] * w.w) / sum; c = c.gamma; c.a = on ? 1 : tall; ground[cz * NX + cx] = c; } for (int i = 0; i < 4; i++) map[j, x, i] = w[i] / sum;
            }
            td.SetAlphamaps(0, from, map);
        }
        GameObject Clump(string name, string mat, int cards, float w, float h, float lift, int seed, float spread = 0)
        {
            var b = new MB(); LookPlants.Tuft(b, mat, cards, w, h, lift, seed, spread); var g = b.Make("Grass " + name, null, false, false); g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var pf = PrefabUtility.SaveAsPrefabAsset(g, $"Assets/Generated/Prefabs/Grass {name}.prefab"); Object.DestroyImmediate(g); return pf;
        }
        td.SetDetailScatterMode(DetailScatterMode.InstanceCountMode); td.SetDetailResolution(A, 16);
        td.detailPrototypes = new[] { Clump("mown", "Tuft", 16, .19f, .10f, .02f, 1, .60f), Clump("garden", "Tuft", 16, .19f, .10f, .12f, 2, .60f), Clump("rough", "Tuft", 7, .27f, .25f, .02f, 3, .6f), Clump("straw", "Straw", 6, .30f, .30f, .02f, 4, .6f) }.Select(g => new DetailPrototype
        { prototype = g, usePrototypeMesh = true, useInstancing = true, renderMode = DetailRenderMode.VertexLit, minWidth = .85f, maxWidth = 1.2f, minHeight = g.name.Contains("garden") ? 1 : .75f, maxHeight = g.name.Contains("garden") ? 1 : 1.25f, noiseSpread = .2f, healthyColor = Color.white, dryColor = Color.white, density = 1, positionJitter = 1 }).ToArray();
        Tint(ground);
        for (int i = 0; i < 4; i++) td.SetDetailLayer(x0, z0, i, grass[i]);
        EditorUtility.SetDirty(td); kind = null; near = null; Debug.Log($"LOOK ground: {clock.Elapsed.TotalSeconds:0} s");
    }
}
