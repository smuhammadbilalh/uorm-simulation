using UnityEngine;

/// A car the visitor can drive. Built by CarFactory; steered through GameInput only while `driven` is true, otherwise parked and braked.
[RequireComponent(typeof(Rigidbody))]
public class CarController : MonoBehaviour
{
    public bool driven;
    public Transform exitPoint, driverEye;
    public float SpeedKmh => Mathf.Abs(speed) * 3.6f;
    /// How far the pedal is pressed, 0 to 1, and the gear for the screen: -1 reverse, 0 parked, 1 to 4 forward.
    public float Throttle;
    public int Gear;

    [Header("Parts, filled in by CarFactory. Wheel order: front left, front right, rear left, rear right")]
    public WheelCollider[] wheels;
    public Transform[] wheelModels;
    public Transform steeringWheel;
    public Light[] headLights;
    public Renderer body;
    public int headSlot = -1, tailSlot = -1, reverseSlot = -1;
    public ParticleSystem[] dust;                 // one behind each rear wheel
    public TrailRenderer[] marks;                 // tyre marks, one for each rear wheel

    [Header("Feel")]
    public float topKmh = 90, reverseKmh = 24, acceleration = 3.6f, brakeTorque = 800, maxSteer = 34;

    const float Grip = 10f, AntiRoll = 14000;       // sideways m/s2 the steering may ask for; N per metre of lean
    static readonly float[] gearTop = { 0, 22, 42, 66, 95 };
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    Rigidbody rb; DayNight day; AudioSource engine, road, horn, skid, gravel; AudioLowPassFilter soft; MaterialPropertyBlock block;
    /// Small movement of the camera in the car's own space, growing with speed, rough ground and bumps. Explorer may add it.
    public Vector3 CameraShake { get; private set; }
    float slip, loose, bump;                      // how hard the rear tyres slide, share of rear wheels on earth, last knock: all 0 to 1
    float speed, steer, wheelBase, rpm = 800, still, flipped, sinceSafe, sinceExit; int lights = -1; bool braking, handbrake, wasDriven;
    Vector3 safeAt, exitHome; Quaternion safeTurn, column;

    void Awake()
    {
        rb = GetComponent<Rigidbody>(); rb.centerOfMass = new Vector3(0, .3f, .05f); rb.maxAngularVelocity = 4;
        day = FindFirstObjectByType<DayNight>(); block = new MaterialPropertyBlock();
        safeAt = transform.position; safeTurn = transform.rotation;
        if (steeringWheel) column = steeringWheel.localRotation;
        if (exitPoint) exitHome = exitPoint.localPosition;
        wheelBase = Mathf.Abs(wheels[0].transform.localPosition.z - wheels[2].transform.localPosition.z);
        foreach (var w in wheels) { w.ConfigureVehicleSubsteps(6, 12, 15); w.brakeTorque = brakeTorque; }
        ShowLights();
    }

    // ---------- driving ----------
    void FixedUpdate()
    {
        if (driven != wasDriven) { wasDriven = driven; still = 0; if (driven) { rb.isKinematic = false; rb.WakeUp(); } }
        if (rb.isKinematic) return;                 // parked and settled: costs nothing
        speed = Vector3.Dot(rb.linearVelocity, transform.forward);
        var input = driven ? GameInput.Move : Vector2.zero; handbrake = driven && GameInput.Brake;
        if (input != Vector2.zero) input *= input.magnitude / Mathf.Max(Mathf.Abs(input.x), Mathf.Abs(input.y));   // full pedal and full lock together

        // forward and back: the opposite pedal brakes first, then changes direction once nearly stopped
        float drive = 0; braking = handbrake;
        if (Mathf.Abs(input.y) > .05f)
        {
            if (input.y * speed < 0 && Mathf.Abs(speed) > .7f) braking = true;
            else drive = input.y;
        }
        float top = (drive < 0 ? reverseKmh : topKmh) / 3.6f, v = Mathf.Abs(speed);
        float force = drive * rb.mass * acceleration * (1 - .45f * v / top) * Mathf.Clamp01((top + 1.2f - v) / 4);
        if (handbrake) force = 0;
        Throttle = Mathf.Abs(drive); Gear = !driven ? 0 : drive < 0 || (drive == 0 && speed < -.7f) ? -1 : Forward(v * 3.6f);

        // steering never asks for more grip than the tyres have at this speed
        float limit = Mathf.Min(maxSteer, Mathf.Atan(wheelBase * Grip / Mathf.Max(v * v, 1)) * Mathf.Rad2Deg + 1.5f);
        steer = Mathf.MoveTowards(steer, input.x * limit, (Mathf.Abs(input.x) > .05f ? 75 : 130) * Time.fixedDeltaTime);
        steer = Mathf.Clamp(steer, -maxSteer, maxSteer);

        int grounded = 0;
        for (int i = 0; i < 4; i++)
        {
            var w = wheels[i]; bool front = i < 2;
            if (front) w.steerAngle = steer;
            w.motorTorque = force * w.radius / 4;
            float b = !driven ? brakeTorque : braking && !(handbrake && Mathf.Abs(input.y) < .05f) ? brakeTorque * Mathf.Max(Mathf.Abs(input.y), .4f) : drive == 0 ? (v < .6f ? brakeTorque * .5f : 45) : 0;
            if (handbrake) b = front ? b * .25f : brakeTorque * 2.2f;
            w.brakeTorque = b;
            if (!front) { var f = w.sidewaysFriction; float want = handbrake && v > 3 ? 1.0f : 2.1f; if (f.stiffness != want) { f.stiffness = want; w.sidewaysFriction = f; } }
            if (w.isGrounded) grounded++;
        }
        Ground(v);
        for (int i = 0; i < 4; i += 2) KeepLevel(wheels[i], wheels[i + 1]);
        if (grounded >= 2)
        {
            rb.AddForce(-transform.up * (v * 28));                                                                  // presses the car onto the road as it speeds up
            float slide = Vector3.Dot(rb.linearVelocity, transform.right); rb.AddForce(-transform.right * (slide * rb.mass * (handbrake ? .3f : 1.6f)));
        }
        Recover(grounded);

        // a parked car that has settled becomes a fixed object until somebody drives it or runs into it
        still = !driven && rb.linearVelocity.sqrMagnitude < .003f && rb.angularVelocity.sqrMagnitude < .003f && transform.up.y > .9f ? still + Time.fixedDeltaTime : 0;
        if (still > 1) { rb.linearVelocity = rb.angularVelocity = Vector3.zero; rb.isKinematic = true; speed = Throttle = 0; Gear = 0; PoseWheels(); }
    }

    /// Sliding and the kind of ground, taken from the rear wheels; places the tyre marks.
    void Ground(float v)
    {
        float s = 0, l = 0;
        for (int k = 0; k < 2; k++)
        {
            bool down = wheels[k + 2].GetGroundHit(out var hit), earth = down && (hit.collider is TerrainCollider || hit.collider.name == "Grounds dirt"); if (earth) l += .5f;
            float slide = !down || v < 2 ? 0 : Mathf.Clamp01(Mathf.Max((Mathf.Abs(hit.sidewaysSlip) - .16f) * 3.2f, (Mathf.Abs(hit.forwardSlip) - .3f) * 1.8f)); s = Mathf.Max(s, slide);
            if (marks == null || k >= marks.Length || !marks[k]) continue; bool draw = slide > .12f && !earth && GameSettings.Quality > 0;
            if (draw) marks[k].transform.position = hit.point + Vector3.up * .025f; if (marks[k].emitting != draw) marks[k].emitting = draw;
        }
        slip = Mathf.Lerp(slip, s, .25f); loose = Mathf.Lerp(loose, l, .2f);
    }

    int Forward(float kmh)
    {
        int g = Mathf.Clamp(Gear, 1, 4);
        while (g < 4 && kmh > gearTop[g]) g++;
        while (g > 1 && kmh < gearTop[g - 1] - 5) g--;
        return g;
    }

    /// Anti-roll bar between two wheels of one axle.
    void KeepLevel(WheelCollider l, WheelCollider r)
    {
        float a = Travel(l, out bool la), b = Travel(r, out bool ra), f = (a - b) * AntiRoll;
        if (la) rb.AddForceAtPosition(l.transform.up * -f, l.transform.position);
        if (ra) rb.AddForceAtPosition(r.transform.up * f, r.transform.position);
    }
    static float Travel(WheelCollider w, out bool down)
    {
        down = w.GetGroundHit(out var hit);
        return down ? Mathf.Clamp((-w.transform.InverseTransformPoint(hit.point).y - w.radius) / w.suspensionDistance, 0, 1) * w.suspensionDistance : w.suspensionDistance;
    }

    /// Puts the car back on its wheels after a roll, and back on the campus if it ever falls off the edge.
    void Recover(int grounded)
    {
        if (transform.position.y < -4) { PlaceAt(safeAt + Vector3.up * .5f, safeTurn); return; }
        if (grounded == 4 && transform.up.y > .95f && (sinceSafe += Time.fixedDeltaTime) > 1) { sinceSafe = 0; safeAt = transform.position; safeTurn = transform.rotation; }
        flipped = transform.up.y < .45f && rb.linearVelocity.sqrMagnitude < 4 ? flipped + Time.fixedDeltaTime : 0;
        if (flipped < 1.5f) return;
        var ahead = Vector3.ProjectOnPlane(transform.forward, Vector3.up); if (ahead.sqrMagnitude < .01f) ahead = Vector3.ProjectOnPlane(transform.up, Vector3.up);
        PlaceAt(transform.position + Vector3.up * .6f, Quaternion.LookRotation(ahead));
    }
    void PlaceAt(Vector3 p, Quaternion q) { rb.linearVelocity = rb.angularVelocity = Vector3.zero; rb.position = p; rb.rotation = q; transform.SetPositionAndRotation(p, q); flipped = 0; steer = 0; }

    void OnCollisionEnter(Collision c)
    {
        if (rb.isKinematic && c.rigidbody && !c.rigidbody.isKinematic) { rb.isKinematic = false; still = 0; }
        float hit = c.relativeVelocity.magnitude; if (driven && hit > 1.5f) { bump = Mathf.Clamp01(hit / 9); MakeSound(); horn.PlayOneShot(CarSounds.Thud, .25f + .6f * bump); }
    }

    // ---------- what the visitor sees and hears ----------
    void Update()
    {
        if (!rb.isKinematic) PoseWheels();
        if (driven && Time.timeScale > 0)
        {
            if (GameInput.TakeHorn()) { MakeSound(); horn.PlayOneShot(CarSounds.Horn, .7f); }
            if (SpeedKmh < 14 && (sinceExit += Time.deltaTime) > .25f) { sinceExit = 0; ChooseExit(); }
        }
        ShowLights(); Sound(); Dust(); Shake();
    }

    void Dust()
    {
        if (dust == null || dust.Length == 0) return;
        float v = Mathf.Abs(speed), rate = rb.isKinematic || GameSettings.Quality == 0 ? 0 : loose * Mathf.Clamp01((v - 2) / 9) * 26 + slip * (loose > .4f ? 16 : 7);      // brown behind the car on earth, a little pale smoke on asphalt
        foreach (var p in dust)
        {
            var e = p.emission; if (rate < .5f) { if (e.rateOverTimeMultiplier > 0) e.rateOverTimeMultiplier = 0; continue; }
            float sun = day && day.sun ? Mathf.Clamp(day.sun.intensity / 2.2f, .12f, 1) : 1; var c = Color.Lerp(new Color(.78f, .78f, .78f), new Color(.66f, .53f, .38f), loose * 2) * sun; c.a = loose > .4f ? .26f : .13f;
            var m = p.main; m.startColor = c; m.startSpeed = .5f + v * .06f; e.rateOverTimeMultiplier = rate; if (!p.isPlaying) p.Play();
        }
    }

    void Shake()
    {
        float dt = Time.deltaTime; if (!driven || dt <= 0) { if (!driven) CameraShake = Vector3.zero; return; }
        float v = Mathf.Clamp01(Mathf.Abs(speed) / 25), t = Time.time; bump = Mathf.MoveTowards(bump, 0, dt * 2.2f);
        float size = v * v * .016f + loose * Mathf.Clamp01(Mathf.Abs(speed) / 9) * .022f + bump * bump * .10f;
        CameraShake = new Vector3((Mathf.PerlinNoise(t * 7.3f, 1) - .5f) * .7f, Mathf.PerlinNoise(4, t * 9.1f) - .5f, 0) * (2 * size);
    }

    void PoseWheels()
    {
        for (int i = 0; i < 4; i++) { wheels[i].GetWorldPose(out var p, out var q); wheelModels[i].SetPositionAndRotation(p, q); }
        if (steeringWheel) steeringWheel.localRotation = column * Quaternion.Euler(0, 0, -steer * 4.5f);
    }

    /// The driver's door is on the right; use the left or the back when something is in the way.
    void ChooseExit()
    {
        if (!exitPoint) return;
        foreach (var p in new[] { exitHome, new Vector3(-exitHome.x, exitHome.y, exitHome.z), new Vector3(0, exitHome.y, -2.7f) })
        {
            var at = transform.TransformPoint(p);
            if (Physics.CheckCapsule(at + Vector3.up * .65f, at + Vector3.up * 1.45f, .33f, ~0, QueryTriggerInteraction.Ignore)) continue;
            exitPoint.localPosition = p; return;
        }
        exitPoint.localPosition = exitHome;
    }

    void ShowLights()
    {
        bool dark = day && (day.hour < 6.4f || day.hour > 17.6f), head = driven && dark, brake = driven && braking, back = driven && Gear < 0;
        int now = (head ? 1 : 0) | (brake ? 2 : 0) | (back ? 4 : 0); if (now == lights) return; lights = now;
        foreach (var l in headLights) if (l) l.enabled = head;
        Glow(headSlot, head ? new Color(1, .96f, .86f) * 5 : Color.black);
        Glow(tailSlot, brake ? new Color(1, .03f, .02f) * 4 : head ? new Color(.45f, .012f, .01f) : Color.black);
        Glow(reverseSlot, back ? Color.white * 2 : Color.black);
    }
    void Glow(int slot, Color c) { if (!body || slot < 0) return; block.SetColor(EmissionId, c); body.SetPropertyBlock(block, slot); }

    /// GameSettings applies MasterVolume to the whole AudioListener, so volumes here are relative to it.
    void Sound()
    {
        if (!driven && !engine) return;
        MakeSound(); float dt = Time.unscaledDeltaTime, kmh = SpeedKmh; int g = Mathf.Max(1, Mathf.Abs(Gear)); bool paused = Time.timeScale == 0;
        float want = paused || !driven ? 780 : Mathf.Max(780 + Throttle * 700, Mathf.Lerp(900, 3100, kmh / (Gear < 0 ? 30 : gearTop[g])));
        rpm = Mathf.Lerp(rpm, want, 1 - Mathf.Exp(-5 * dt)); engine.pitch = rpm / 1200 * (1 + .012f * Mathf.Sin(Time.unscaledTime * 5.1f)); soft.cutoffFrequency = Mathf.Lerp(soft.cutoffFrequency, 420 + rpm * .22f + Throttle * 700, 1 - Mathf.Exp(-6 * dt));
        engine.volume = Mathf.MoveTowards(engine.volume, driven ? paused ? .16f : .24f + .22f * Throttle : 0, dt * 1.5f);
        void To(AudioSource s, float v) => s.volume = Mathf.MoveTowards(s.volume, driven && !paused ? v : 0, dt * 2.5f);
        float roll = Mathf.Clamp01(kmh / 90); To(road, roll * .38f * (1 - loose * .5f)); road.pitch = .75f + kmh / 160; To(gravel, loose * Mathf.Clamp01(kmh / 35) * .42f); gravel.pitch = .8f + kmh / 140;
        To(skid, slip * (1 - loose) * .30f + (braking && kmh > 8 ? .035f : 0)); skid.pitch = .88f + slip * .16f;
        if (driven) { if (!engine.isPlaying && !AudioListener.pause) foreach (var s in new[] { engine, road, skid, gravel }) s.Play(); }
        else if (engine.isPlaying && engine.volume <= 0) Silence();
    }
    void Silence() { foreach (var s in new[] { engine, road, skid, gravel }) if (s) s.Stop(); }

    void MakeSound()
    {
        if (engine) return;
        AudioSource Source(string n, AudioClip c, bool loop)
        { var o = new GameObject(n); o.transform.SetParent(transform, false); var s = o.AddComponent<AudioSource>(); s.clip = c; s.loop = loop; s.playOnAwake = false; s.volume = loop ? 0 : 1; s.spatialBlend = .7f; s.minDistance = 7; s.maxDistance = 120; s.dopplerLevel = 0; return s; }
        engine = Source("Engine sound", CarSounds.Engine, true); soft = engine.gameObject.AddComponent<AudioLowPassFilter>(); soft.cutoffFrequency = 600;
        road = Source("Road sound", CarSounds.Road, true); skid = Source("Tyre sound", CarSounds.Skid, true); gravel = Source("Gravel sound", CarSounds.Gravel, true); horn = Source("Horn", null, false);
    }

    void OnDisable() { if (engine) Silence(); Throttle = 0; }
}

/// Every vehicle sound, worked out once when first needed and shared. Loops are built in a circle, so they have no click.
public static class CarSounds
{
    const int Rate = 44100; static AudioClip engine, single, road, gravel, skid, horn, thud;
    public static AudioClip Engine => engine ? engine : engine = Clip("Engine", Fire(40, 4, new[] { (62f, 1f, 26f), (124f, .75f, 34f), (205f, .34f, 48f), (330f, .14f, 70f) }, .05f));       // 1200 rpm, four cylinders
    public static AudioClip Single => single ? single : single = Clip("Small engine", Fire(22, 2, new[] { (88f, 1f, 34f), (176f, .7f, 42f), (300f, .36f, 60f), (520f, .15f, 95f) }, .07f));
    public static AudioClip Road => road ? road : road = Clip("Road", Level(Pass(Noise(11), .045f, 3), .22f));
    public static AudioClip Gravel => gravel ? gravel : gravel = Clip("Gravel", Stones());
    public static AudioClip Skid => skid ? skid : skid = Clip("Tyres", Squeal());
    public static AudioClip Horn => horn ? horn : horn = Clip("Horn", Toot());
    public static AudioClip Thud => thud ? thud : thud = Clip("Knock", Knock());

    static AudioClip Clip(string n, float[] d) { var c = AudioClip.Create(n, d.Length, 1, Rate, false); c.SetData(d, 0); return c; }
    /// Brings the average loudness to a set level and keeps the peaks below full scale.
    public static float[] Level(float[] d, float rms)
    {
        double sum = 0, mean = 0; foreach (var x in d) mean += x; mean /= d.Length; foreach (var x in d) sum += (x - mean) * (x - mean); float k = rms / Mathf.Max(1e-6f, Mathf.Sqrt((float)(sum / d.Length)));
        for (int i = 0; i < d.Length; i++) { float x = (d[i] - (float)mean) * k; d[i] = x / Mathf.Sqrt(1 + x * x * .9f); } return d;
    }
    static float[] Noise(int seed) { var r = new System.Random(seed); var d = new float[Rate]; for (int i = 0; i < Rate; i++) d[i] = (float)r.NextDouble() * 2 - 1; return d; }
    /// Soft low-pass, run twice round the loop so that end and start agree.
    static float[] Pass(float[] d, float a, int times) { for (int k = 0; k < times; k++) { float y = 0; for (int i = 0; i < 2 * Rate; i++) { y += (d[i % Rate] - y) * a; if (i >= Rate) d[i - Rate] = y; } } return d; }
    /// One second of an engine: each firing is a short thump of decaying tones, and the cylinders differ a little.
    public static float[] Fire(int count, int cylinders, (float hz, float amount, float fade)[] tones, float uneven)
    {
        var d = new float[Rate]; var r = new System.Random(count);
        for (int k = 0; k < count; k++)
        {
            int at = (int)((k + (k % cylinders == 1 ? uneven * .5f : 0)) * Rate / count); float size = 1 + uneven * (k % cylinders - (cylinders - 1) / 2f) + ((float)r.NextDouble() - .5f) * uneven;
            for (int i = 0; i < Rate / 5; i++) { float t = i / (float)Rate, s = 0; foreach (var q in tones) s += q.amount * Mathf.Exp(-t * q.fade) * Mathf.Sin(6.28318f * q.hz * t); d[(at + i) % Rate] += s * size * Mathf.Min(1, t * 700); }
        }
        var n = Pass(Noise(count + 5), .06f, 2); for (int i = 0; i < Rate; i++) d[i] += n[i] * .8f; return Level(d, .24f);
    }
    public static float[] Stones()
    {
        var d = Pass(Noise(21), .10f, 2); var r = new System.Random(4); for (int i = 0; i < Rate; i++) d[i] *= 1.4f;
        for (int k = 0; k < 260; k++) { int at = r.Next(Rate); float size = .05f + .25f * (float)(r.NextDouble() * r.NextDouble()), hz = 380 + 900 * (float)r.NextDouble(); for (int i = 0; i < 900; i++) { float t = i / (float)Rate; d[(at + i) % Rate] += size * Mathf.Exp(-t * 330) * Mathf.Sin(6.28318f * hz * t); } }
        return Level(d, .18f);
    }
    /// Tyres sliding: noise ringing softly around two notes, blended with plain rubbing.
    public static float[] Squeal()
    {
        var n = Noise(31); var d = new float[Rate]; var rub = Pass(Noise(32), .12f, 2);
        foreach (var (hz, amount) in new[] { (640f, 1f), (905f, .45f) }) { float a = 2 * .9975f * Mathf.Cos(6.28318f * hz / Rate), b = -.9975f * .9975f, y1 = 0, y2 = 0; for (int i = 0; i < 3 * Rate; i++) { float y = n[i % Rate] * .02f + a * y1 + b * y2; y2 = y1; y1 = y; if (i >= 2 * Rate) d[i - 2 * Rate] += y * amount; } }
        Level(d, .16f); for (int i = 0; i < Rate; i++) d[i] += rub[i] * .9f; return Level(d, .18f);
    }
    public static float[] Toot()
    {
        var d = new float[(int)(Rate * .55f)]; for (int i = 0; i < d.Length; i++) { float t = i / (float)Rate, s = 0; for (int k = 1; k < 7; k++) s += (Mathf.Sin(6.28318f * 392 * k * t) + .9f * Mathf.Sin(6.28318f * 494 * k * t + k)) / (k * (1 + .25f * k)); d[i] = s; }
        Level(d, .26f); for (int i = 0; i < d.Length; i++) { float t = i / (float)Rate; d[i] *= Mathf.SmoothStep(0, 1, t / .025f) * Mathf.SmoothStep(0, 1, (.55f - t) / .09f); } return d;
    }
    public static float[] Knock()
    {
        var n = Pass(Noise(41), .10f, 2); var d = new float[Rate / 2]; for (int i = 0; i < d.Length; i++) { float t = i / (float)Rate; d[i] = (Mathf.Sin(6.28318f * (70 - 40 * t) * t) * .7f * Mathf.Exp(-t * 13) + n[i] * 3.2f * Mathf.Exp(-t * 24)) * Mathf.Min(1, t * 500); } return d;
    }
}
