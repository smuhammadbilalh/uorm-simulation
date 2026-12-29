using System;
using System.Collections.Generic;
using UnityEngine;

/// A door between the campus and a set of rooms far below it. Walking up to one door fades the screen and moves the visitor to the other.
/// Each interior is turned the same way as its building, so the visitor's view direction stays right without being changed.
[DefaultExecutionOrder(500)]   // after Explorer and DayNight, so indoor camera and light win
public class Doorway : MonoBehaviour
{
    [Serializable] public struct Room { public string name; public Bounds area; }   // area is in the interior's own space

    public Doorway target;
    public Vector3 arrival;                // world position of the visitor's feet after coming out of this door
    public float radius = 2;
    [Header("Only on the indoor side")]
    public GameObject interior;            // switched off while the visitor is outside
    public Room[] rooms;
    public Color ambientUp = new(.655f, .635f, .60f), ambientSide = new(.605f, .58f, .54f), ambientDown = new(.575f, .54f, .485f);
    public Material[] daylight;            // window and skylight panels, dimmed at night
    public float[] daylightPower;

    /// Name of the room the visitor is in, or empty outdoors.
    public static string CurrentRoom { get; private set; } = "";
    /// True while the visitor walks inside a building.
    public static bool Inside => indoors;

    const float Depth = -100;              // anything lower is an interior
    const float FadeTime = .22f;
    static readonly List<Doorway> all = new();
    static Doorway indoors;                // indoor door of the interior the visitor is in
    static Doorway leaving, resting;       // door being used; door that must be left behind before it works again
    static Explorer visitor; static CharacterController body; static Camera view; static DayNight sky; static Fader fader;
    static readonly List<Transform> blades = new(); static Transform[] hourHands, minuteHands; static readonly Dictionary<Transform, Quaternion> rest = new(); static Transform details, people;
    static float fade, cooldown, follow = 2, oldFar, shownHour; static bool oldFog;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { all.Clear(); rest.Clear(); indoors = leaving = resting = null; visitor = null; fader = null; fade = cooldown = 0; CurrentRoom = ""; }

    void OnEnable() => all.Add(this);
    void OnDisable() { all.Remove(this); if (indoors == this) Outdoors(); }
    bool Leads => all.Count > 0 && all[0] == this;     // one door does the shared work

    void Update()
    {
        if (!Leads) return;
        if (!visitor)
        {
            visitor = FindFirstObjectByType<Explorer>(); if (!visitor) return;
            body = visitor.GetComponent<CharacterController>(); view = visitor.cam.GetComponent<Camera>(); sky = FindFirstObjectByType<DayNight>();
            fader = new GameObject("Door fade").AddComponent<Fader>();
        }
        var at = visitor.transform.position; bool below = at.y < Depth, walking = visitor.mode == Explorer.Mode.Walk;
        if (below && visitor.mode == Explorer.Mode.Drone) { var d = indoors ? indoors : Nearest(at); Move(d.target.arrival + Vector3.up * 25); below = false; }
        if (below && walking) { if (!indoors) Indoors(Nearest(at)); } else if (indoors) Outdoors();
        if (indoors && at.y < indoors.transform.position.y - 12) Move(indoors.arrival + Vector3.up * 1.05f);   // safety net
        if (indoors) Look();

        cooldown -= Time.deltaTime; if (!walking) leaving = null;
        var feet = visitor.transform.position + Vector3.down * .95f;
        if (resting && !resting.Near(feet, .4f)) resting = null;
        if (!leaving && walking && cooldown <= 0) foreach (var d in all) if (d != resting && d.target && d.Near(feet, 0)) { leaving = d; break; }
        fade = Mathf.MoveTowards(fade, leaving ? 1 : 0, Time.deltaTime / FadeTime);
        if (leaving && fade >= 1) { var to = leaving.target; leaving = null; Use(to); }
        fader.amount = fade; fader.enabled = fade > 0;
    }

    bool Near(Vector3 p, float extra) { var d = p - transform.position; return Mathf.Abs(d.y) < 2 && d.x * d.x + d.z * d.z < (radius + extra) * (radius + extra); }

    static Doorway Nearest(Vector3 p)
    {
        Doorway best = null; float far = float.MaxValue;
        foreach (var d in all) if (d.interior) { float e = (d.transform.position - p).sqrMagnitude; if (e < far) { far = e; best = d; } }
        return best;
    }

    static void Use(Doorway to)
    {
        if (to.interior) Indoors(to); else Outdoors();
        Move(to.arrival + Vector3.up * 1.05f); resting = to; cooldown = .6f; follow = 1;
    }

    static void Move(Vector3 p) { body.enabled = false; visitor.transform.position = p; body.enabled = true; Physics.SyncTransforms(); }

    static void Indoors(Doorway d)
    {
        if (indoors == d) return; if (indoors) Outdoors();
        indoors = d; d.interior.SetActive(true); shownHour = -1; Moving(d.interior.transform);
        oldFog = RenderSettings.fog; oldFar = view.farClipPlane; view.farClipPlane = 130;   // the campus overhead is not drawn
        if (sky && sky.sun) sky.sun.enabled = false;
    }

    /// Finds the things that move or can be left out: fan blades, clock hands, small details, people.
    static void Moving(Transform inside)
    {
        blades.Clear(); var hours = new List<Transform>(); var minutes = new List<Transform>(); details = inside.Find("Details"); people = inside.Find("People");
        foreach (var t in inside.GetComponentsInChildren<Transform>(true)) { if (t.name.Contains("fan blades")) blades.Add(t); else if (t.name.Contains("clock hour")) hours.Add(t); else if (t.name.Contains("clock minute")) minutes.Add(t); }
        hourHands = hours.ToArray(); minuteHands = minutes.ToArray(); foreach (var list in new[] { hourHands, minuteHands }) foreach (var t in list) if (!rest.ContainsKey(t)) rest[t] = t.localRotation;
    }

    static void Outdoors()
    {
        if (!indoors) return; var d = indoors; indoors = null; CurrentRoom = "";
        if (d.interior) d.interior.SetActive(false);
        RenderSettings.fog = oldFog; if (view) view.farClipPlane = oldFar;
        if (sky) { if (sky.sun) sky.sun.enabled = true; sky.Apply(); }
    }

    /// Indoor light and room name. Runs every frame because DayNight writes the same settings when the hour changes.
    static void Look()
    {
        var d = indoors; RenderSettings.fog = false;
        RenderSettings.ambientSkyColor = d.ambientUp; RenderSettings.ambientEquatorColor = d.ambientSide; RenderSettings.ambientGroundColor = d.ambientDown;
        if (sky && !Mathf.Approximately(shownHour, sky.hour))
        {
            shownHour = sky.hour; float day = Mathf.Lerp(.03f, 1, Mathf.Clamp01(Mathf.Sin((shownHour - 6) / 12 * Mathf.PI) * 3 + .15f));
            for (int i = 0; i < d.daylight.Length; i++) if (d.daylight[i]) d.daylight[i].SetColor(d.daylight[i].HasProperty("_EmissionColor") ? "_EmissionColor" : "_BaseColor", Color.white * (d.daylightPower[i] * day));
            Hands(hourHands, shownHour * 30); Hands(minuteHands, Mathf.Repeat(shownHour, 1) * 360);
        }
        int q = GameSettings.Quality; if (details && details.gameObject.activeSelf != q > 0) details.gameObject.SetActive(q > 0); if (people && people.gameObject.activeSelf != q > 1) people.gameObject.SetActive(q > 1);
        foreach (var t in blades) if (t) t.Rotate(0, 300 * Time.deltaTime, 0, Space.Self);
        var p = d.interior.transform.InverseTransformPoint(visitor.transform.position);
        foreach (var r in d.rooms) if (r.area.Contains(p)) { CurrentRoom = r.name; return; }
    }

    static void Hands(Transform[] hands, float turn) { for (int i = 0; i < hands.Length; i++) if (hands[i]) hands[i].localRotation = rest[hands[i]] * Quaternion.Euler(0, 0, turn); }

    /// Third-person camera for rooms: closer than outdoors, and free of the outdoor rule that keeps it above the ground.
    void LateUpdate()
    {
        if (!Leads || !indoors || !visitor || visitor.firstPerson || visitor.mode != Explorer.Mode.Walk) return;
        var cam = visitor.cam; var q = cam.rotation; var head = visitor.transform.position + Vector3.up * .62f;
        var eye = head + q * Vector3.right * Clear(head, q * Vector3.right, .35f); float d = Clear(eye, q * Vector3.back, 2.6f);
        follow = d < follow ? d : Mathf.Lerp(follow, d, 1 - Mathf.Exp(-5 * Time.deltaTime));
        cam.position = eye + q * Vector3.back * follow;
    }

    static float Clear(Vector3 from, Vector3 dir, float want)
    {
        float d = want;
        foreach (var hit in Physics.SphereCastAll(from, .2f, dir, want, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance <= 0 || hit.distance >= d || hit.collider.transform.IsChildOf(visitor.transform)) continue;
            if (visitor.person && hit.collider.transform.IsChildOf(visitor.person.transform)) continue;
            d = hit.distance;
        }
        return d;
    }

    /// Black screen, only drawn while a door is being used.
    class Fader : MonoBehaviour
    {
        public float amount;
        void OnGUI() { GUI.depth = -1000; GUI.color = new Color(0, 0, 0, amount); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); }
    }
}
