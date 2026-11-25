using UnityEngine;

// Arcade view and a closer, controllable camera behind the boxer.
[DefaultExecutionOrder(20)]
public class CameraFollow : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(0f, 9.5f, -13f);
    public float pitch = 33f;
    public float smooth = 0.18f;
    public bool menuMode;

    Vector3 velocity, basePos;
    float shake, menuTime, shoulderPitch, shoulderDistance;
    float wantedYaw, wantedPitch, yawVelocity, pitchVelocity;
    Vector3 shoulderPivot, pivotVelocity;
    bool wasShoulder;
    Camera view;
    readonly RaycastHit[] obstructions = new RaycastHit[32];

    public float ShoulderYaw { get; private set; }
    public Vector3 ShoulderForward => Quaternion.Euler(0f, ShoulderYaw, 0f) * Vector3.forward;
    public bool InShoulderView => Controls.ShoulderView && !menuMode && target != null;

    public void Snap()
    {
        if (target == null) return;
        ResetOrbit();
        basePos = ArcadePosition();
        velocity = Vector3.zero;
        transform.SetPositionAndRotation(basePos, Quaternion.Euler(pitch, 0f, 0f));
    }

    Vector3 ArcadePosition()
    {
        Vector3 point = target.position;
        return new Vector3(point.x + 0.6f, 0f, point.z) + offset;
    }

    public void Shake(float amount) { shake = Mathf.Max(shake, amount); }

    void LateUpdate()
    {
        if (view == null) view = GetComponent<Camera>();
        if (menuMode)
        {
            ExitShoulderView();
            menuTime += Time.unscaledDeltaTime;
            float x = 44f + Mathf.Sin(menuTime * 0.12f) * 9f;
            transform.SetPositionAndRotation(new Vector3(x, 5.2f, -19f),
                Quaternion.Euler(4f, Mathf.Sin(menuTime * 0.12f) * -6f, 0f));
            return;
        }
        if (target == null) return;

        float dt = Time.unscaledDeltaTime;
        Vector3 jitter = Vector3.zero;
        if (shake > 0.001f)
        {
            jitter = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f) * shake;
            shake = Mathf.MoveTowards(shake, 0f, dt * 1.6f);
        }

        if (InShoulderView)
        {
            UpdateShoulderView(dt, jitter);
            return;
        }
        ExitShoulderView();
        basePos = Vector3.SmoothDamp(basePos, ArcadePosition(), ref velocity, smooth, Mathf.Infinity, dt);
        transform.SetPositionAndRotation(basePos + jitter * 0.35f, Quaternion.Euler(pitch, 0f, 0f));
    }

    void UpdateShoulderView(float dt, Vector3 jitter)
    {
        if (!wasShoulder)
        {
            wasShoulder = true;
            ResetOrbit();
            if (view != null) { view.fieldOfView = 58f; view.nearClipPlane = 0.12f; }
        }

        bool locked = GameManager.I != null && GameManager.I.InputLocked;
        Cursor.lockState = locked ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = locked;
        if (!locked)
        {
            float sensitivity = 2.2f * Mathf.Max(0.2f, Controls.LookSensitivity);
            bool xbox = Pad.Current == Pad.Layouts[2];
            Vector2 stick = new Vector2(Pad.Axis(xbox ? 4 : 3), Pad.Axis(xbox ? 5 : 6));
            float tilt = Mathf.InverseLerp(0.18f, 1f, stick.magnitude);
            stick = stick.normalized * tilt * tilt;
            wantedYaw += (Input.GetAxisRaw("Mouse X") + stick.x * 100f * dt) * sensitivity;
            float vertical = -Input.GetAxisRaw("Mouse Y") + stick.y * 85f * dt;
            wantedPitch = Mathf.Clamp(wantedPitch + (Controls.InvertY ? -vertical : vertical) * sensitivity, -70f, 78f);
        }

        ShoulderYaw = Mathf.SmoothDampAngle(ShoulderYaw, wantedYaw, ref yawVelocity, 0.07f, Mathf.Infinity, dt);
        shoulderPitch = Mathf.SmoothDamp(shoulderPitch, wantedPitch, ref pitchVelocity, 0.07f, Mathf.Infinity, dt);
        Vector3 pivot = target.position + Vector3.up * 1.62f;
        shoulderPivot = Vector3.SmoothDamp(shoulderPivot, pivot, ref pivotVelocity, 0.07f, Mathf.Infinity, dt);
        Quaternion orbit = Quaternion.Euler(shoulderPitch, ShoulderYaw, 0f);
        Vector3 arm = shoulderPivot - pivot + orbit * new Vector3(0.70f, 0.20f, -4.6f);
        Vector3 direction = arm.normalized;
        float clearDistance = arm.magnitude;
        int hits = Physics.SphereCastNonAlloc(pivot, 0.19f, direction, obstructions, clearDistance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits; i++)
        {
            RaycastHit hit = obstructions[i];
            if (hit.collider.GetComponentInParent<Fighter>() != null) continue;
            clearDistance = Mathf.Min(clearDistance, Mathf.Max(0.25f, hit.distance - 0.13f));
        }
        shoulderDistance = Mathf.Min(clearDistance, Mathf.Lerp(shoulderDistance, clearDistance, 1f - Mathf.Exp(-9f * dt)));
        Vector3 point = pivot + direction * shoulderDistance;
        transform.SetPositionAndRotation(point + jitter * 0.14f, orbit);
        basePos = ArcadePosition();
        velocity = Vector3.zero;
    }

    void ResetOrbit()
    {
        ShoulderYaw = wantedYaw = target.eulerAngles.y;
        shoulderPitch = wantedPitch = 12f;
        yawVelocity = pitchVelocity = 0f;
        shoulderPivot = target.position + Vector3.up * 1.62f;
        pivotVelocity = Vector3.zero;
        shoulderDistance = 4.65f;
    }

    void ExitShoulderView()
    {
        if (!wasShoulder) return;
        wasShoulder = false;
        if (view != null) { view.fieldOfView = 40f; view.nearClipPlane = 0.3f; }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void OnDestroy() { ExitShoulderView(); }
}

