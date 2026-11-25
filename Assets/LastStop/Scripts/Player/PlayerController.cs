using System.Collections.Generic;
using UnityEngine;

// Keyboard, mouse and controller input for the boxer. Bindings come from Controls (editable in Settings).
//
// Movement-cancel policy:
//  - a NEW direction key press cancels the current attack at any moment;
//  - a direction that was already held cancels only after the last contact of the attack;
//  - a buffered attack press always wins over a held direction, so punches are not eaten.
public class PlayerController : MonoBehaviour
{
    enum Req { None, Light, Heavy, Combo }

    Fighter f;
    Req buffered = Req.None; float bufferedAt;
    int chain; float lastAttackTime = -10f;
    readonly Queue<AttackDef> sequence = new Queue<AttackDef>();
    bool stickWasActive;
    const float BufferWindow = 0.35f;
    const float ChainReset = 0.9f;
    const float ChainGap = 0f;

    Inventory inv;
    public InputSource input = InputSource.Single;   // which keyboard / controller drives this boxer
    public void Init(Fighter fighter) { f = fighter; inv = GetComponent<Inventory>(); }
    public void Init(Fighter fighter, InputSource src) { Init(fighter); input = src ?? InputSource.Single; }

    void Update()
    {
        if (f == null || !f.Alive) return;
        input.TrackDevice();
        if (GameManager.I != null && GameManager.I.InputLocked) { f.SetBlock(false); return; }

        float h = 0f, v = 0f;
        if (input.Held(Act.Left) || (input.keys && Input.GetKey(KeyCode.LeftArrow))) h -= 1f;
        if (input.Held(Act.Right) || (input.keys && Input.GetKey(KeyCode.RightArrow))) h += 1f;
        if (input.Held(Act.Down) || (input.keys && Input.GetKey(KeyCode.DownArrow))) v -= 1f;
        if (input.Held(Act.Up) || (input.keys && Input.GetKey(KeyCode.UpArrow))) v += 1f;
        // Left stick (axes can be changed in Settings). A light tilt walks, a full tilt runs.
        bool keyMove = h != 0f || v != 0f;
        Vector2 stick = keyMove ? Vector2.zero : input.Stick();
        if (stick.magnitude < 0.25f) stick = Vector2.zero;
        bool stickNew = stick != Vector2.zero && !stickWasActive;
        stickWasActive = stick != Vector2.zero;
        bool stickRun = stick.magnitude > 0.85f;
        if (!keyMove && stick != Vector2.zero) { h = stick.x; v = stick.y; }

        // camera view toggle (arcade / shoulder)
        if (input.Down(Act.Camera) && Tuning.Players < 2)
        {
            Controls.ShoulderView = !Controls.ShoulderView; Controls.Save();
            if (GameManager.I != null) GameManager.I.Notify(Controls.ShoulderView ? "SHOULDER VIEW" : "ARCADE VIEW", 1.5f);
        }
        var camF = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        bool shoulder = camF != null && camF.InShoulderView;

        Vector3 dir = new Vector3(h, 0f, v);
        // in shoulder view, forward follows the camera and left/right strafe
        if (shoulder) dir = Quaternion.Euler(0f, camF.ShoulderYaw, 0f) * dir;
        if (dir.sqrMagnitude > 1f) dir.Normalize();
        else if (!keyMove && dir.sqrMagnitude > 0.01f) dir.Normalize(); // speed comes from walk/run, not tilt
        bool newDir = input.Down(Act.Left) || input.Down(Act.Right) || input.Down(Act.Up) || input.Down(Act.Down)
                   || (input.keys && Input.GetKeyDown(KeyCode.LeftArrow)) || (input.keys && Input.GetKeyDown(KeyCode.RightArrow)) || (input.keys && Input.GetKeyDown(KeyCode.DownArrow)) || (input.keys && Input.GetKeyDown(KeyCode.UpArrow));
        newDir = newDir || stickNew;
        bool run = input.Held(Act.Run) || stickRun;

        if (input.Down(Act.Punch)) Buffer(Req.Light);
        if (input.Down(Act.Heavy)) Buffer(Req.Heavy);
        if (input.Down(Act.Combo)) Buffer(Req.Combo);

        // Items and special (work in most states, even mid-combo).
        if (inv != null)
        {
            if (input.Down(Act.Medkit)) inv.UseMedkit();
            if (input.Down(Act.Power)) inv.UsePower();
            if (input.Down(Act.Special))
            {
                if (!inv.SpecialReady) { if (GameManager.I != null) GameManager.I.Notify("SPECIAL NOT READY - fill the blue bar by landing hits"); }
                else if (f.state == FState.Free || f.state == FState.Block)
                {
                    if (f.Crouching) f.SetCrouch(false);
                    if (f.StartAttack(Tuning.P_Special))
                    {
                        inv.SpendSpecial();
                        f.ReleaseSpecialHit();
                        buffered = Req.None; sequence.Clear(); chain = 0;
                        return;
                    }
                }
            }
        }

        // Interrupted by a hit: drop the queued combo string, but keep a punch pressed during the stagger
        // so it comes out the moment the boxer recovers. Dodge can still break out of it (burst).
        if (f.state == FState.Hit)
        {
            sequence.Clear(); chain = 0;
            if (input.Down(Act.Dodge)) f.Dodge(dir.sqrMagnitude > 0.01f ? dir : -transform.forward);
            return;
        }

        if (input.Down(Act.Dodge))
        {
            if (f.Dodge(dir.sqrMagnitude > 0.01f ? dir : -transform.forward))
            {
                buffered = Req.None; sequence.Clear(); chain = 0;
                return;
            }
        }

        if (buffered != Req.None && Time.time - bufferedAt > BufferWindow) buffered = Req.None;

        // Movement cancel.
        if (f.state == FState.Attack && dir.sqrMagnitude > 0.01f && buffered == Req.None)
        {
            if (newDir || (f.PastLastContact && sequence.Count == 0))
            {
                f.CancelAttack();
                sequence.Clear();
            }
        }

        bool canStart = f.state == FState.Free || f.state == FState.Block ||
                        (f.state == FState.Attack && f.PastLastContact && f.SinceLastContact >= ChainGap);

        if (canStart && buffered != Req.None)
        {
            Req r = buffered; buffered = Req.None;
            sequence.Clear();
            if (Time.time - lastAttackTime > ChainReset) chain = 0;
            if (r == Req.Light)
            {
                Begin(Tuning.LightChain[chain % Tuning.LightChain.Length], dir);
                chain++;
            }
            else if (r == Req.Heavy)
            {
                Begin(Tuning.P_Hook, dir);
                chain = 0;
            }
            else
            {
                foreach (var a in Tuning.ComboString) sequence.Enqueue(a);
                Begin(sequence.Dequeue(), dir);
                chain = 0;
            }
        }
        else if (canStart && sequence.Count > 0 && f.state == FState.Attack)
        {
            Begin(sequence.Dequeue(), dir);
        }
        else if (sequence.Count > 0 && f.state != FState.Attack)
        {
            sequence.Clear(); // combo string was interrupted
        }

        // Jump and crouch.
        if (input.Down(Act.Jump) && f.state == FState.Free)
        {
            if (f.Jump()) { buffered = Req.None; sequence.Clear(); }
        }
        bool wantCrouch = input.Held(Act.Crouch);
        if (wantCrouch && f.state == FState.Free && !f.Crouching && !f.Airborne) f.SetCrouch(true);
        else if (!wantCrouch && f.Crouching) f.SetCrouch(false); // stays down while something is overhead

        bool wantBlock = input.Held(Act.Block);
        if ((f.state == FState.Free || f.state == FState.Block) && !f.Crouching && !f.Airborne) f.SetBlock(wantBlock);

        if (shoulder)
        {
            f.turnSpeed = 1440f;
            f.Face(camF.ShoulderForward);   // the body always faces the view; movement keys strafe
        }
        else f.turnSpeed = 900f;
        if (f.state == FState.Free) f.Move(dir, run && !f.Crouching);
    }

    void Buffer(Req r) { buffered = r; bufferedAt = Time.time; }

    void Begin(AttackDef def, Vector3 inputDir)
    {
        if (f.Crouching && !f.SetCrouch(false)) return;
        if (f.Airborne) return;
        Vector3 lunge = Vector3.zero; float lungeTime = 0f;
        var camF = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        if (camF != null && camF.InShoulderView) inputDir = camF.ShoulderForward;   // punch where you look
        Fighter target = PickTarget(inputDir, def.reach + 1.7f);
        if (target != null)
        {
            Vector3 to = target.transform.position - transform.position; to.y = 0f;
            float gap = to.magnitude - target.Radius - def.reach * 0.72f; // step in until the fist can really reach
            if (to.sqrMagnitude > 0.0001f) f.SnapFace(to);
            if (gap > 0f)
            {
                lungeTime = 0.14f;
                lunge = to.normalized * Mathf.Min(gap / lungeTime, 9f);
            }
        }
        else if (inputDir.sqrMagnitude > 0.01f)
        {
            f.SnapFace(inputDir);
        }
        if (f.StartAttack(def, lunge, lungeTime)) lastAttackTime = Time.time;
    }

    // Soft targeting: nearest enemy in front, biased toward the direction the player is pressing.
    Fighter PickTarget(Vector3 inputDir, float maxDist)
    {
        Vector3 refDir = inputDir.sqrMagnitude > 0.01f ? inputDir.normalized : transform.forward;
        float maxAngle = inputDir.sqrMagnitude > 0.01f ? 75f : 120f;
        Fighter best = null; float bestScore = float.MaxValue;
        foreach (var o in Fighter.All)
        {
            if (o == null || o == f || o.team == f.team || !o.Alive) continue;
            Vector3 to = o.transform.position - transform.position; to.y = 0f;
            float d = to.magnitude;
            if (d > maxDist) continue;
            float ang = d > 0.05f ? Vector3.Angle(refDir, to) : 0f;
            if (ang > maxAngle && d > 1.0f) continue;
            float score = d + ang / 40f;
            if (score < bestScore) { bestScore = score; best = o; }
        }
        return best;
    }
}
