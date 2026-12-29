using UnityEngine;

/// Turns dragging on the view into camera movement. Runs before Explorer so a drag is used in the same frame.
[DefaultExecutionOrder(-60)]
public class UILook : MonoBehaviour
{
    const float DegreesPerPixel = .17f;
    Vector2 waiting;
    public void Add(Vector2 pixels) => waiting += new Vector2(pixels.x, -pixels.y);
    public void Clear() { waiting = Vector2.zero; GameInput.padLook = Vector2.zero; }
    // GameInput turns padLook at 110 degrees a second, so divide that out
    void Update() { if (GameInput.Captured) waiting = Vector2.zero; GameInput.padLook = Time.deltaTime > 0 ? waiting * (DegreesPerPixel / (110f * Time.deltaTime)) : Vector2.zero; waiting = Vector2.zero; }
    void OnDisable() => Clear();
}
