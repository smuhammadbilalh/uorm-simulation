using UnityEngine;

/// Lights the billboard: soft by day, bright after dark.
public class DeveloperBoard : MonoBehaviour
{
    public Renderer[] screens; public Renderer edge;
    static readonly int Night = Shader.PropertyToID("_RasulNight"), Glow = Shader.PropertyToID("_EmissionColor"); float shown = -1;

    void Update()
    {
        float n = Mathf.Clamp01(Shader.GetGlobalFloat(Night)); if (Mathf.Abs(n - shown) < .01f) return; shown = n;
        foreach (var r in screens) if (r) r.material.SetColor(Glow, Color.white * Mathf.Lerp(.35f, .8f, n));
        if (edge) edge.material.SetColor(Glow, new Color(1, .74f, .30f) * Mathf.Lerp(.5f, 2.6f, n));
    }
}
