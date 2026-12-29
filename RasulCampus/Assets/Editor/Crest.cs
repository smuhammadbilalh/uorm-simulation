using UnityEditor;
using UnityEngine;

/// The university's own crest, exactly as in Resources/Crest/crest.png.
public static class Crest
{
    public const string File = "Assets/Resources/Crest/crest.png";
    /// Height of the whole picture in metres at scale 1; the shield is 82% of it.
    const float Size = 2.55f;

    public static void Import()
    {
        if (AssetImporter.GetAtPath(File) is not TextureImporter t) throw new System.Exception("Missing crest picture");
        if (t.alphaIsTransparency && t.wrapMode == TextureWrapMode.Clamp && t.anisoLevel == 8) return;
        t.alphaIsTransparency = true; t.mipmapEnabled = true; t.wrapMode = TextureWrapMode.Clamp; t.anisoLevel = 8; t.maxTextureSize = 1024; t.textureCompression = TextureImporterCompression.CompressedHQ; t.SaveAndReimport();
    }

    /// Faces +Z of the parent when yaw is 0. pos is the middle of the shield.
    public static GameObject Make(Vector3 pos, float yaw, Transform parent, float scale)
    {
        Import(); const string mesh = "Assets/Generated/Meshes/University crest.asset", paint = "Assets/Generated/Materials/University crest.mat";
        var q = AssetDatabase.LoadAssetAtPath<Mesh>(mesh);
        if (!q)
        {
            float h = Size / 2, low = -.044f * Size;      // the shield's middle is a little above the picture's
            q = new Mesh { name = "University crest", vertices = new Vector3[] { new(h, low - h, 0), new(h, low + h, 0), new(-h, low + h, 0), new(-h, low - h, 0) }, uv = new Vector2[] { new(0, 0), new(0, 1), new(1, 1), new(1, 0) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            q.RecalculateNormals(); if (q.normals[0].z < 0) { q.triangles = new[] { 0, 2, 1, 0, 3, 2 }; q.RecalculateNormals(); }
            q.RecalculateTangents(); q.RecalculateBounds(); AssetDatabase.CreateAsset(q, mesh);
        }
        var m = AssetDatabase.LoadAssetAtPath<Material>(paint);
        if (!m)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "University crest", renderQueue = 3000 }; m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(File)); m.SetFloat("_Smoothness", .25f);
            m.SetFloat("_BlendModePreserveSpecular", 0); m.SetFloat("_SpecularHighlights", 0); m.SetFloat("_EnvironmentReflections", 0); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); m.SetFloat("_Surface", 1); m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10); m.SetFloat("_ZWrite", 0); m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); AssetDatabase.CreateAsset(m, paint);
        }
        var o = new GameObject("University crest"); o.transform.SetParent(parent, false); o.transform.localPosition = pos; o.transform.localRotation = Quaternion.Euler(0, yaw, 0); o.transform.localScale = Vector3.one * scale;
        o.AddComponent<MeshFilter>().sharedMesh = q; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return o;
    }
}
