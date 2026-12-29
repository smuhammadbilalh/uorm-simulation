using System.IO;
using UnityEditor;
using UnityEngine;

/// Materials used only by the outer grounds.
public static class GroundsTextures
{
    static Color C(float r, float g, float b) => new(r, g, b);

    public static void Build()
    {
        // wire netting (see-through) and rounded pebbles for the stone sign bed
        Picture("groundsNet", 64, (x, y) => { int a = (x + y) % 16, b = (x - y + 64) % 16; return new Color(.62f, .64f, .66f, a < 2 || b < 2 ? 1 : 0); }, true);
        var r = new System.Random(7); var c = new Vector3[90]; for (int i = 0; i < c.Length; i++) c[i] = new Vector3((float)r.NextDouble() * 256, (float)r.NextDouble() * 256, (float)r.NextDouble());
        Picture("groundsPebble", 256, (x, y) =>
        {
            float d1 = 1e9f, d2 = 1e9f, tone = 0;
            foreach (var p in c)
            {
                float dx = Mathf.Abs(x - p.x), dy = Mathf.Abs(y - p.y); dx = Mathf.Min(dx, 256 - dx); dy = Mathf.Min(dy, 256 - dy); float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < d1) { d2 = d1; d1 = d; tone = p.z; } else if (d < d2) d2 = d;
            }
            float edge = Mathf.Clamp01((d2 - d1) / 7f); return Color.Lerp(C(.10f, .10f, .09f), Color.Lerp(C(.55f, .52f, .45f), C(.95f, .93f, .86f), tone), edge * (1.1f - d1 / 60f));
        }, false);

        Kit.Add("GroundsDirt", "dirt", 6, 6, .03f, C(1.0f, .84f, .68f)); Kit.Add("GroundsTrack", "dirt", 1.1f, 16, .03f, C(.66f, .50f, .40f));
        Kit.Add("GroundsTurf", "grass", 3, 3, .05f, C(1.05f, 1.08f, .85f)); Kit.Add("GroundsClay", "dirt", 3, 3, .05f, C(1.15f, 1.05f, .86f));
        Kit.Add("GroundsConcrete", "plaster", 3, 3, .12f, C(.66f, .65f, .62f)); Kit.Add("GroundsPlaster", "plaster", 3, 3, .12f, C(.86f, .82f, .70f));
        Kit.Add("GroundsCourtGreen", "asphalt", 3, 3, .15f, C(.55f, 1.15f, .75f)); Kit.Add("GroundsCourtRed", "asphalt", 3, 3, .15f, C(1.9f, .75f, .60f));
        Kit.Add("GroundsRoofSheet", "plaster", 4, .6f, .35f, C(.72f, .70f, .66f)); Kit.Add("GroundsRedRoof", "plaster", 2, 2, .15f, C(.62f, .20f, .15f));
        Kit.Add("GroundsFlagGreen", null, 1, 1, .15f, C(0, .22f, .09f)); Kit.Add("GroundsFlagWhite", null, 1, 1, .15f, C(.93f, .93f, .92f));
        Kit.Add("GroundsRed", null, 1, 1, .4f, C(.72f, .04f, .05f)); Kit.Add("GroundsBooth", null, 1, 1, .45f, C(.04f, .45f, .70f)); Kit.Add("GroundsDoor", null, 1, 1, .4f, C(.22f, .30f, .27f));
        Kit.Add("GroundsPlank", "dirt", .5f, 2, .15f, C(1.15f, .95f, .72f)); Kit.Add("GroundsPebble", "groundsPebble", 1.2f, 1.2f, .3f);
        var net = Kit.Add("GroundsNet", "groundsNet", .8f, .8f, .2f); net.SetFloat("_AlphaClip", 1); net.SetFloat("_Cutoff", .4f); net.EnableKeyword("_ALPHATEST_ON"); net.SetFloat("_Cull", 0); net.doubleSidedGI = true;
        net.renderQueue = 2450; net.SetOverrideTag("RenderType", "TransparentCutout");
    }

    static void Picture(string name, int size, System.Func<int, int, Color> f, bool alpha)
    {
        string path = "Assets/Generated/Textures/" + name + ".png"; var t = new Texture2D(size, size, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) t.SetPixel(x, y, f(x, y));
        File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(path);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path); ti.wrapMode = TextureWrapMode.Repeat; ti.anisoLevel = 6;
        if (alpha) { ti.alphaIsTransparency = true; ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = .4f; }
        ti.SaveAndReimport();
    }
}
