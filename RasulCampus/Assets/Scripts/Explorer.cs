using System.Collections.Generic;
using UnityEngine;

/// The visitor: walks as a person, drives a car, flies a drone, or watches the guided tour.
[RequireComponent(typeof(CharacterController))]
public class Explorer : MonoBehaviour
{
    public enum Mode { Menu, Walk, Drive, Drone, Tour }
    public Mode mode = Mode.Menu;
    public Transform cam;
    public Person person;
    public Vector3 menuCentre;                    // the home screen circles this point
    public Vector3[] tourPoints, tourTargets;
    public float walkSpeed = 1.9f, runSpeed = 5.6f, droneSpeed = 24f;
    public bool firstPerson;

    public CarController Car { get; private set; }      // the car being driven, or null
    public CarController NearCar { get; private set; }  // a car close enough to get into, or null
    public float Speed { get; private set; }            // metres per second
    /// Short hint for the screen, such as "F  Get in", or empty.
    public string Prompt => mode == Mode.Walk && NearCar ? "Get in" : mode == Mode.Drive && Car && Car.SpeedKmh < 12 ? "Get out" : "";

    CharacterController body; CarController[] cars;
    float yaw, pitch, fall, tourTime, idleLook, distance = 3.8f; Vector3 lastMove; bool facing;
    const float Feet = .98f;

    void Awake()
    {
        body = GetComponent<CharacterController>(); yaw = transform.eulerAngles.y; pitch = 8;
        cars = FindObjectsByType<CarController>(FindObjectsSortMode.None);
    }
    void Start() => ShowPerson();

    void ShowPerson() { if (person) person.Show(mode == Mode.Walk && !firstPerson); }

    public void SetMode(Mode m)
    {
        if (m == mode) return;
        if (m == Mode.Drive) { var c = Nearest(float.MaxValue); if (c) Enter(c); return; }
        if (mode == Mode.Drive) LeaveCar();
        if (m == Mode.Walk) { Teleport(Ground(transform.position)); pitch = 8; }
        else if (m == Mode.Drone) { if (transform.position.y < 12) Teleport(transform.position + Vector3.up * 25); pitch = 20; }
        else if (m == Mode.Tour) tourTime = 0;
        mode = m; ShowPerson();
    }

    /// Ground below a point; over a roof or water, the arrival point of the nearest place instead.
    static Vector3 Ground(Vector3 p)
    {
        if (Physics.Raycast(new Vector3(p.x, 200, p.z), Vector3.down, out var hit, 400) && hit.point.y < 1.2f) return hit.point + Vector3.up * 1.1f;
        float best = float.MaxValue; var at = p;
        foreach (var place in FindObjectsByType<Place>(FindObjectsSortMode.None)) { float d = (place.viewPoint - p).sqrMagnitude; if (d < best) { best = d; at = place.viewPoint + Vector3.up * 1.2f; } }
        return at;
    }

    void Teleport(Vector3 p) { body.enabled = false; transform.position = p; body.enabled = true; fall = 0; Physics.SyncTransforms(); }

    public void GoTo(Place place)
    {
        if (mode == Mode.Drive) LeaveCar();
        mode = Mode.Walk; Teleport(place.viewPoint + Vector3.up * 1.2f);
        var d = place.transform.position - place.viewPoint; yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; pitch = 4;
        if (person) person.transform.rotation = Quaternion.Euler(0, yaw, 0);
        ShowPerson(); Place3D(true);
    }

    CarController Nearest(float within)
    {
        CarController best = null; float d = within;
        foreach (var c in cars) { float e = (c.transform.position - transform.position).magnitude; if (e < d) { d = e; best = c; } }
        return best;
    }

    public void Enter(CarController c)
    {
        if (Car) LeaveCar();
        Car = c; c.driven = true; NearCar = null; mode = Mode.Drive; body.enabled = false; yaw = c.transform.eulerAngles.y; pitch = 12; idleLook = 9; ShowPerson();
    }
    void LeaveCar()
    {
        if (!Car) return;
        Car.driven = false; var at = Car.exitPoint.position; yaw = Car.transform.eulerAngles.y; Car = null; mode = Mode.Walk; pitch = 8;
        Teleport(Ground(at)); if (person) person.transform.rotation = Quaternion.Euler(0, yaw, 0); ShowPerson();
    }

    void Update()
    {
        GameInput.Capture(mode is Mode.Walk or Mode.Drive or Mode.Drone);
        cam.GetComponent<Camera>().fieldOfView = GameSettings.FieldOfView;
        if (mode == Mode.Menu) { GameInput.TakeUse(); GameInput.TakeView(); return; }
        if (mode == Mode.Tour) { Tour(); return; }
        var look = GameInput.Look * GameSettings.LookSensitivity;
        yaw += look.x; pitch = Mathf.Clamp(pitch - (GameSettings.InvertY ? -look.y : look.y), -60, 80);
        idleLook = look.sqrMagnitude > .0001f ? 0 : idleLook + Time.deltaTime;
        if (GameInput.TakeView()) { firstPerson = !firstPerson; ShowPerson(); }
        bool use = GameInput.TakeUse();
        if (mode == Mode.Drive)
        {
            Speed = Car.SpeedKmh / 3.6f; transform.position = Car.transform.position + Vector3.up;
            if (use && Car.SpeedKmh < 12) LeaveCar();
            return;
        }
        var stick = GameInput.Move;
        if (mode == Mode.Walk)
        {
            NearCar = Nearest(4.5f);
            if (use && NearCar) { Enter(NearCar); return; }
            var turn = Quaternion.Euler(0, yaw, 0); var want = turn * new Vector3(stick.x, 0, stick.y) * (GameInput.Run ? runSpeed : walkSpeed);
            lastMove = Vector3.MoveTowards(lastMove, want, 14 * Time.deltaTime);
            if (body.isGrounded) fall = GameInput.Brake ? 4.6f : -2f; else fall -= 13f * Time.deltaTime;
            body.Move((lastMove + Vector3.up * fall) * Time.deltaTime); Speed = lastMove.magnitude;
            if (person)
            {
                if (lastMove.sqrMagnitude > .05f) person.transform.rotation = Quaternion.RotateTowards(person.transform.rotation, Quaternion.LookRotation(lastMove), 540 * Time.deltaTime);
                else
                {
                    // standing: look round freely a little, then the body turns to face the same way
                    float off = Mathf.Abs(Mathf.DeltaAngle(person.transform.eulerAngles.y, yaw));
                    if (off > 40) facing = true; else if (off < 2) facing = false;
                    if (facing) person.transform.rotation = Quaternion.RotateTowards(person.transform.rotation, turn, Mathf.Clamp(off * 5, 60, 420) * Time.deltaTime);
                }
                person.Animate(Speed, body.isGrounded || fall > -3);
            }
        }
        else
        {
            var q = Quaternion.Euler(pitch, yaw, 0); var v = (q * new Vector3(stick.x, 0, stick.y) + Vector3.up * GameInput.UpDown) * (droneSpeed * (GameInput.Run ? 2.5f : 1));
            lastMove = Vector3.Lerp(lastMove, v, 1 - Mathf.Exp(-5 * Time.deltaTime)); body.Move(lastMove * Time.deltaTime); Speed = lastMove.magnitude;
        }
    }

    void LateUpdate() => Place3D(false);

    /// Puts the camera where the current mode wants it.
    void Place3D(bool snap)
    {
        if (mode == Mode.Tour) return;
        if (mode == Mode.Menu)
        {
            float a = Time.unscaledTime * 3.2f + 200; var p = menuCentre + Quaternion.Euler(0, a, 0) * new Vector3(0, 15 + 3 * Mathf.Sin(Time.unscaledTime * .1f), -58);
            cam.position = p; cam.rotation = Quaternion.LookRotation(menuCentre + Vector3.up * 7 - p); return;
        }
        if (mode == Mode.Drone) { cam.SetPositionAndRotation(transform.position, Quaternion.Euler(pitch, yaw, 0)); return; }
        if (mode == Mode.Drive)
        {
            if (!Car) return;
            if (idleLook > 1.6f) { yaw = Mathf.LerpAngle(yaw, Car.transform.eulerAngles.y, 1 - Mathf.Exp(-3.5f * Time.deltaTime)); pitch = Mathf.Lerp(pitch, 11, 1 - Mathf.Exp(-2 * Time.deltaTime)); }
            if (firstPerson) { cam.SetPositionAndRotation(Car.driverEye.position, Quaternion.Euler(pitch - 8, yaw, 0)); cam.position += cam.rotation * Car.CameraShake; return; }
            Follow(Car.transform.position + Vector3.up * 1.35f, 6.2f + Mathf.Min(Car.SpeedKmh * .018f, 1.6f), 0, snap); cam.position += cam.rotation * Car.CameraShake; return;
        }
        var head = transform.position + Vector3.up * .62f;
        if (firstPerson) cam.SetPositionAndRotation(head + Vector3.up * .08f, Quaternion.Euler(pitch, yaw, 0)); else Follow(head, 3.6f, .45f, snap);
    }

    void Follow(Vector3 target, float want, float shoulder, bool snap)
    {
        var q = Quaternion.Euler(pitch, yaw, 0); target += q * Vector3.right * shoulder; float d = want;
        foreach (var hit in Physics.SphereCastAll(target, .25f, q * Vector3.back, want, ~0, QueryTriggerInteraction.Ignore))
            if (hit.distance > 0 && hit.distance < d && hit.collider != body && !hit.collider.GetComponentInParent<CarController>()) d = hit.distance;
        distance = snap || d < distance ? d : Mathf.Lerp(distance, d, 1 - Mathf.Exp(-5 * Time.deltaTime));
        var p = target + q * Vector3.back * distance; p.y = Mathf.Max(p.y, .35f); cam.SetPositionAndRotation(p, q);
    }

    void Tour()
    {
        tourTime += Time.deltaTime / 9f;
        float t = tourTime % (tourPoints.Length - 1);
        var p = Curve(tourPoints, t);
        body.enabled = false; transform.position = p; body.enabled = true;
        cam.SetPositionAndRotation(p, Quaternion.LookRotation(Curve(tourTargets, t) - p)); yaw = cam.eulerAngles.y;
    }

    static Vector3 Curve(IReadOnlyList<Vector3> a, float t)
    {
        int i = Mathf.FloorToInt(t); t -= i; int n = a.Count - 1;
        Vector3 p0 = a[Mathf.Max(i - 1, 0)], p1 = a[i], p2 = a[Mathf.Min(i + 1, n)], p3 = a[Mathf.Min(i + 2, n)];
        return .5f * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t * t * t);
    }
}
