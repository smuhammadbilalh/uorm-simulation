using UnityEngine;

/// A named spot visitors can read about and jump to.
public class Place : MonoBehaviour
{
    public string title;
    [TextArea] public string info;
    public Vector3 viewPoint;      // where a visitor arrives
    public float labelHeight = 20;
    public Vector3 LabelPosition => transform.position + Vector3.up * labelHeight;
}
