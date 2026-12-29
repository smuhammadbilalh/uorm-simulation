using UnityEngine;

/// Moves the cloth of a feather flag in the wind. The pole side (x = 0) stays still. Rests when far away or out of sight.
public class DeveloperFlag : MonoBehaviour
{
    public float width = 1;
    Mesh mesh; Vector3[] rest, now, normals; Renderer cloth; Transform eye; float phase;

    void Start()
    {
        mesh = GetComponent<MeshFilter>().mesh; mesh.MarkDynamic(); rest = mesh.vertices; now = mesh.vertices; normals = mesh.normals; cloth = GetComponent<Renderer>(); phase = transform.position.x * .7f + transform.position.z * .3f;
        var b = mesh.bounds; b.Expand(new Vector3(0, 0, 1)); mesh.bounds = b;
    }
    void LateUpdate()
    {
        if (!eye) { var c = Camera.main; if (!c) return; eye = c.transform; }
        if (!cloth.isVisible || (eye.position - transform.position).sqrMagnitude > 140 * 140) return;
        float t = Time.time * 3.4f + phase, gust = .75f + .25f * Mathf.Sin(Time.time * .7f + phase);
        for (int i = 0; i < rest.Length; i++)
        {
            var p = rest[i]; float u = Mathf.Clamp01(p.x / width), a = .13f * gust * u * u, s = t - p.x * 5.2f + p.y * 1.15f, wave = Mathf.Sin(s) + .35f * Mathf.Sin(s * 1.9f + 1), slope = Mathf.Cos(s) + .665f * Mathf.Cos(s * 1.9f + 1);
            float side = Mathf.Sign(rest[i].z);                                  // front or back of the cloth
            p.z += a * wave + .05f * u * gust; now[i] = p;
            float dx = 2 * .13f * gust * u / width * wave - a * 5.2f * slope, dy = a * 1.15f * slope; normals[i] = new Vector3(-dx, -dy, 1).normalized * side;
        }
        mesh.vertices = now; mesh.normals = normals;
    }
}
