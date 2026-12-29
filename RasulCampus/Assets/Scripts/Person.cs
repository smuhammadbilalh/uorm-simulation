using UnityEngine;

/// A walking person. The bones are posed by code: feet are planted on the ground and the legs are solved to reach them,
/// so the feet do not slide at any speed. All angles are in "person space": x right, y up, z forward.
public class Person : MonoBehaviour
{
    enum B { Hips, Spine, Chest, Neck, Head, Shoulder, UpperArm, Forearm, Hand, Thigh, Shin, Foot, Toe }
    static readonly string[] Names = { "Hips", "Spine", "Chest", "Neck", "Head",
        "LeftShoulder", "LeftUpperArm", "LeftForearm", "LeftHand", "LeftThigh", "LeftShin", "LeftFoot", "LeftToe",
        "RightShoulder", "RightUpperArm", "RightForearm", "RightHand", "RightThigh", "RightShin", "RightFoot", "RightToe" };
    static int I(B b, int side) => (int)b + (b >= B.Shoulder ? side * 8 : 0);

    [SerializeField] Transform[] bones; [SerializeField] Vector3[] restPos; [SerializeField] Quaternion[] restRot; [SerializeField] Renderer[] skins;
    public enum Act { Walk, Talk, Sit }
    [Tooltip("What the person does when not walking")] public Act act;
    public float seat = .45f;                          // height of the seat
    public bool phone; public GameObject phoneProp;   // looking at a phone, also while walking or sitting
    [HideInInspector] public float phase, clock;      // a different start for everyone
    float air, landing, stepping, facing, spin, lastSpeed, push, roll, holding; bool wasGrounded = true, ready; Vector3 lastAt;
    Vector3 hip; Quaternion hipTurn, all;

    public void Show(bool on) { if (skins != null) foreach (var s in skins) if (s) s.enabled = on; if (phoneProp) phoneProp.SetActive(on && phone); if (!on) ready = false; }
    public bool Visible => skins != null && skins.Length > 0 && skins[0] && skins[0].enabled;
    public void Animate(float metresPerSecond, bool grounded) => Animate(metresPerSecond, grounded, Time.deltaTime);

    public void Animate(float metresPerSecond, bool grounded, float dt)
    {
        if (bones == null || bones.Length == 0 || !Visible || dt <= 0) return;
        float v = metresPerSecond / Mathf.Max(.01f, transform.lossyScale.y), yaw = transform.eulerAngles.y; clock += dt;
        if (!ready || (transform.position - lastAt).sqrMagnitude > 4) { facing = yaw; spin = push = roll = 0; stepping = Step(0, .45f, v); lastSpeed = v; holding = phone ? 1 : 0; ready = true; }
        lastAt = transform.position;

        // the body follows a turn a moment late, leans into it, and leans with speeding up and slowing down
        facing = Mathf.SmoothDampAngle(facing, yaw, ref spin, .075f, 2000, dt); float ease = 1 - Mathf.Exp(-7 * dt);
        push = Mathf.Lerp(push, Mathf.Clamp((v - lastSpeed) / dt * 1.1f, -7, 9), ease); roll = Mathf.Lerp(roll, Mathf.Clamp(-spin * v * .010f, -9, 9), ease);
        float pace = Mathf.Abs(spin) > 40 && act != Act.Sit ? Mathf.Max(v, .5f) : v;      // small steps when turning on the spot
        if (pace > .05f && stepping < .03f) phase = .56f;                                  // start by lifting a foot
        lastSpeed = v; stepping = Mathf.MoveTowards(stepping, Step(0, .45f, pace), dt * (pace > .05f ? 6 : 3.5f)); if (pace < .05f && stepping > 0) pace = .5f;
        phase = Mathf.Repeat(phase + pace * dt / Stride(pace), 1); holding = Mathf.MoveTowards(holding, phone ? 1 : 0, dt * 2);
        air = Mathf.MoveTowards(air, grounded ? 0 : 1, dt * (grounded ? 8 : 5));
        if (grounded && !wasGrounded) landing = 1; wasGrounded = grounded; landing = Mathf.MoveTowards(landing, 0, dt * 3.5f);
        Solve(pace, Mathf.Clamp01(v / Mathf.Max(pace, .01f)));
    }

    /// One pose at once, without easing: used by the editor.
    public void Pose(float v) { facing = transform.eulerAngles.y; stepping = Step(0, .45f, v); holding = phone ? 1 : 0; push = roll = 0; Solve(v, 1); }

    /// Remembers the modelled pose. Called once by the editor factory, before the first Pose.
    public void Bind(Renderer[] renderers)
    {
        skins = renderers; int n = Names.Length; bones = new Transform[n]; restPos = new Vector3[n]; restRot = new Quaternion[n]; var inv = Quaternion.Inverse(transform.rotation);
        foreach (var t in GetComponentsInChildren<Transform>()) { int i = System.Array.IndexOf(Names, t.name); if (i >= 0) bones[i] = t; }
        for (int i = 0; i < n; i++)
        {
            if (!bones[i]) throw new System.Exception("Person model has no bone " + Names[i]);
            restPos[i] = transform.InverseTransformPoint(bones[i].position); restRot[i] = inv * bones[i].rotation;
        }
    }

    /// Directions of the right hand in the world: along the fingers, and out of the palm.
    public Vector3 HandAlong => HandTurn * (restPos[16] - restPos[15]).normalized;
    public Vector3 HandPalm { get { var d = restPos[16] - restPos[15]; return HandTurn * Vector3.ProjectOnPlane(Vector3.right * -Mathf.Sign(restPos[16].x), d).normalized; } }
    Quaternion HandTurn => bones[16].rotation * Quaternion.Inverse(restRot[16]);

    static float Step(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
    static float Running(float v) => Step(2.3f, 4.2f, v);
    /// Ground covered by one full cycle (two steps).
    static float Stride(float v) => .55f + .42f * v + .5f * Running(v);
    static Quaternion X(float d) => Quaternion.AngleAxis(d, Vector3.right);
    static Quaternion Y(float d) => Quaternion.AngleAxis(d, Vector3.up);
    static Quaternion Z(float d) => Quaternion.AngleAxis(d, Vector3.forward);
    static float Cos(float cycles) => Mathf.Cos(cycles * 2 * Mathf.PI);

    void Turn(B b, int side, Quaternion q) { int i = I(b, side); bones[i].rotation = all * q * restRot[i]; }

    void Solve(float v, float reach)
    {
        all = Quaternion.AngleAxis(facing, Vector3.up); bool sits = act == Act.Sit;
        float w = sits ? 0 : stepping * (1 - air), still = 1 - w, r = Running(v), length = Stride(v), travel = Mathf.Min(.56f * length, .72f), duty = Mathf.Clamp(travel / length, .2f, .62f); travel = duty * length;
        float mid = Cos(2 * (phase - duty / 2)), sway = Cos(phase - duty / 2), lead = Cos(phase), breath = Mathf.Sin(clock * 1.7f);
        float M(float walk, float run) => Mathf.Lerp(walk, run, r);
        // standing: weight moves slowly from leg to leg, and the head turns to look at something now and then
        float shift = Mathf.Clamp(1.6f * Mathf.Sin(clock * .27f + 1.5f * Mathf.Sin(clock * .11f)), -1, 1) * (sits ? .3f : 1), glance = Mathf.Sin(clock * .24f + 1.3f * Mathf.Sin(clock * .13f)); glance = Mathf.Sign(glance) * Step(.35f, .8f, Mathf.Abs(glance));
        float talk = act == Act.Talk ? Step(-.1f, .45f, Mathf.Sin(clock * .42f)) * still : 0, look = still * (act == Act.Talk ? 16 * Mathf.Sin(clock * .33f) : 30 * glance) * (1 - .85f * holding), nod = act == Act.Talk ? 3 * Mathf.Sin(clock * 2.3f) * Step(0, .6f, Mathf.Sin(clock * .5f + 1)) : 0;

        // body
        float dip = Mathf.Sin(landing * Mathf.PI) * .07f * (1 - air);
        hip = restPos[0] + new Vector3(-w * (1 - r) * .018f * sway + still * .028f * shift, w * M(-.034f + .010f * mid, -.070f - .026f * mid) - still * (.005f + .006f * Mathf.Abs(shift)) - .05f * air - dip, 0);
        if (sits) hip = new Vector3(restPos[0].x + .006f * shift, .15f + seat, -.05f);
        hipTurn = Y(w * M(6, 9) * lead + still * 3 * shift) * X(w * M(2, 8) + 6 * air + push * .4f - (sits ? 12 : 0)) * Z(-w * 3 * sway + still * 2.6f * shift + roll * .6f);
        float lean = w * M(2.5f, 12) + 8 * air + dip * 90 + push + (sits ? 4 + 5 * holding : 2.5f * holding * still), twist = -w * M(5, 11) * lead + look * .18f;
        var chest = Y(twist) * X(lean - still * .9f * breath) * Z(w * 1.5f * sway - still * 1.6f * shift + roll);
        bones[0].SetPositionAndRotation(transform.position + all * (hip * transform.lossyScale.y), all * hipTurn * restRot[0]);
        Turn(B.Spine, 0, Y(twist * .3f) * X(lean * .6f - (sits ? 4 : 0)) * Z(w * sway + still * .4f * shift + roll * .8f)); Turn(B.Chest, 0, chest);
        Turn(B.Neck, 0, Y(twist * .4f + look * .5f) * X(lean * .6f + 11 * holding) * Z(roll * .5f)); Turn(B.Head, 0, Y(look) * X(lean * .25f + nod + 25 * holding + still * 1.5f * Mathf.Sin(clock * .43f)) * Z(-still * 1.2f * shift));

        for (int side = 0; side < 2; side++)
        {
            float g = Mathf.Sign(restPos[I(B.UpperArm, side)].x), at = Mathf.Repeat(phase + .5f * side, 1), swing = -Cos(at + .02f);   // arms swing against the legs
            float a = w * (swing * M(21, 40) + M(2, -8)) + air * 18 * g + still * (2 + .6f * breath - 2 * g * shift), hang = 6 - w * r * 4 - air * 24, elbow = still * (15 + 4 * g) + w * M(13 + 9 * swing, 78 + 16 * swing) + air * 30, inward = 8 + w * r * 22, wrist = -20 * g * (1 - .6f * w * r);      // at rest the palms turn a little back
            if (sits) { a = 25 + 3 * g; elbow = 47; inward = 24; hang = 2; }
            float say = talk * (side == 1 ? .55f + .45f * Mathf.Sin(clock * 1.9f) : .35f + .35f * Mathf.Sin(clock * 1.3f + 2)); a += 13 * say; elbow += 62 * say; inward += 16 * say; wrist += 60 * say * g;
            if (side == 1) { a = Mathf.Lerp(a, 24 + w * 3 * swing, holding); elbow = Mathf.Lerp(elbow, 98, holding); inward = Mathf.Lerp(inward, 30, holding); hang = Mathf.Lerp(hang, 6, holding); wrist = Mathf.Lerp(wrist, 62 * g, holding); }
            Turn(B.Shoulder, side, chest * X(-a * .12f)); var upper = chest * X(-a) * Z(-g * hang); Turn(B.UpperArm, side, upper);
            var fore = upper * Y(-g * inward) * X(-elbow); Turn(B.Forearm, side, fore * Y(wrist * .4f)); Turn(B.Hand, side, fore * Y(wrist) * X(w * r * 8 + 7 * still + (sits ? 12 * (side == 1 ? 1 - holding : 1) : 0)));
            Leg(side, g, at, w, r, travel, duty, reach, sits);
        }
    }

    void Leg(int side, float g, float at, float w, float r, float travel, float duty, float reach, bool sits)
    {
        // where the foot is, from the step cycle: on the ground it moves back exactly as fast as the person moves forward
        float lift = Mathf.Lerp(46, 54, r), heel = Mathf.Lerp(17, 5, r), z, y = 0, p;
        if (at < duty) { float s = at / duty; z = travel / 2 - travel * s; p = lift * Step(.45f, 1, s) - heel * (1 - Step(0, .22f, s)); }
        else
        {
            float s = (at - duty) / (1 - duty), m = -Mathf.Min(travel * (1 - duty) / duty, .55f), s2 = s * s, s3 = s2 * s;
            z = travel / 2 * (4 * s3 * -1 + 6 * s2 - 1) + m * (2 * s3 - 3 * s2 + s);
            y = Mathf.Lerp(.035f, .24f, r) * Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.PI * Mathf.Pow(s, .8f))), 1 + r);
            p = lift * (1 - Step(0, .7f, s)) - heel * Step(.6f, 1, s) + r * 32 * Mathf.Sin(Mathf.PI * Mathf.Min(s / .65f, 1));
        }
        z = (z + Mathf.Lerp(-.10f, -.09f, r)) * w * reach + (1 - w) * (sits ? .43f + .03f * g : .022f * g); y *= w; p *= w * Mathf.Lerp(.35f, 1, reach);
        bool front = side == 0; z += air * (front ? .16f : -.12f); y += air * (front ? .20f : .10f); p += air * (front ? 12 : 38);

        // the foot rolls over the ball when the heel lifts and over the heel when the toes lift
        Vector3 ankle = restPos[I(B.Foot, side)], ball = restPos[I(B.Toe, side)], knee = restPos[I(B.Shin, side)], top = restPos[I(B.Thigh, side)]; ball.y = .012f;
        var pivot = p > 0 ? ball : new Vector3(ankle.x, 0, ankle.z - .055f); var tilt = X(p);
        var target = pivot + tilt * (ankle - pivot) + new Vector3(g * -.022f * w * (1 + r * .6f), y, z);

        // two-bone leg, knee forwards
        var joint = hip + hipTurn * (top - restPos[0]); float l1 = (knee - top).magnitude, l2 = (ankle - knee).magnitude; var d = target - joint; float n = Mathf.Min(d.magnitude, (l1 + l2) * .998f); var u = d.normalized;
        var ahead = Y(g * 5) * Vector3.forward; var bend = Vector3.ProjectOnPlane(ahead, u).normalized; float ca = Mathf.Clamp((l1 * l1 + n * n - l2 * l2) / (2 * l1 * n), -1, 1);
        var k = u * (l1 * ca) + bend * (l1 * Mathf.Sqrt(1 - ca * ca));
        Turn(B.Thigh, side, Along(k, ahead) * Quaternion.Inverse(Along(knee - top, Vector3.forward))); Turn(B.Shin, side, Along(u * n - k, ahead) * Quaternion.Inverse(Along(ankle - knee, Vector3.forward)));
        float outward = g * (4 + 5 * (1 - w)); Turn(B.Foot, side, Y(outward) * tilt); Turn(B.Toe, side, Y(outward) * X(p > 0 ? p * .15f : p));
    }
    static Quaternion Along(Vector3 bone, Vector3 ahead) => Quaternion.LookRotation(Vector3.ProjectOnPlane(ahead, bone), -bone);
}
