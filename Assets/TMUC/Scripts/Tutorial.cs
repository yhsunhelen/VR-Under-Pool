using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// First-shift tutorial: floating white instructions in front of the player. Each step disappears once the
    /// player has done what it asks. Corridor_00_Intro teaches looking, moving, teleporting (VR), replaying the
    /// tape, the pause menu and both ways of grabbing (practice ball and board); Corridor_01 teaches the goggles.
    /// Pool interaction steps advance silently so holding equipment never brings tutorial text into the player's
    /// view. Progress survives the scene change and resets on every new shift.
    /// </summary>
    public class Tutorial : MonoBehaviour
    {
        enum Step { Wait, Turn, Move, Teleport, Replay, ClockIn, Menu, GrabNear, GrabFar, Walk, Grab, Return, Done, GogglesOn, GogglesLook, GogglesOff, GogglesDone, Off }
        static Step step = Step.Wait;
        static bool active;
        Transform holder, card; TextMeshPro head, body; AudioSource sfx;
        Vector3 lastPos; float yawAcc, travel, lastYaw, shown, doneFlash, waitTime; bool sawPause; Vector3 tvPos;
        Step displayed = (Step)(-1);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { step = Step.Wait; active = false; }
        static void Loaded(Scene s, LoadSceneMode m)
        {
            if (GameSession.SuppressMenusForChecks) return;
            if (s.name == "Corridor_00_Intro") { step = Step.Wait; active = true; }
            else if (s.name == "PoolHall_L1") { if (!active) return; if (step < Step.Return) step = Step.Return; }
            else if (s.name == "Corridor_01_Clean") { step = Step.GogglesOn; active = true; }   // the goggles lesson
            else { active = false; return; }
            if (!active) return;
            var go = new GameObject("Tutorial"); SceneManager.MoveGameObjectToScene(go, s); go.AddComponent<Tutorial>();
        }

        void Start()
        {
            holder = new GameObject("Tutorial text").transform; holder.SetParent(transform, false);
            head = TMUCUI.Text("Step", holder, new Vector3(0, .15f, 0), .42f, new Vector2(2.2f, .18f));
            head.characterSpacing = 8; head.color = new Color(1, 1, 1, .7f);
            body = TMUCUI.Text("Instruction", holder, new Vector3(0, -.1f, 0), .86f, new Vector2(2.1f, .55f));
            body.fontStyle = FontStyles.Bold;
            TMUCUI.Outline(head, .2f); TMUCUI.Outline(body, .22f);
            TMUCUI.AlwaysOnTop(head); TMUCUI.AlwaysOnTop(body);
            head.alpha = body.alpha = 0;
            card = TMUCUI.Card(holder, true);
            sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 0; sfx.volume = .5f;
            var cam = Camera.main; if (cam) { lastPos = cam.transform.position; lastYaw = cam.transform.eulerAngles.y; }
            var tape = IntroTape.Current; if (tape) tvPos = tape.transform.position;
        }

        void Update()
        {
            var cam = Camera.main; if (!cam || !GameSession.Instance || !GameSession.Instance.InRun) { Hide(); return; }
            bool vr = !TMUCUI.DesktopView;
            Vector3 p = cam.transform.position; Vector3 flat = new Vector3(p.x - lastPos.x, 0, p.z - lastPos.z);
            float jump = flat.magnitude; float yaw = cam.transform.eulerAngles.y;
            float dyaw = Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw)); lastYaw = yaw; lastPos = p;
            if (GameSession.Paused) sawPause = true;

            switch (step)
            {
                case Step.Wait:   // the training tape plays first; nothing is shown over it
                    waitTime += Time.deltaTime;
                    var tape = IntroTape.Current;
                    if ((tape && tape.Finished) || (!tape && waitTime > 5) || waitTime > 75) Next(Step.Turn);
                    break;
                case Step.Turn: if (!GameSession.Paused) yawAcc += dyaw; if (yawAcc > 70) Next(Step.Move); break;
                case Step.Move: if (jump < .6f) travel += jump; if (travel > 1.6f) Next(Practice("Practice_Ball") ? Step.GrabNear : Step.Walk); break;   // only moving and grabbing are taught here   // no teleport lesson: walking is enough
                case Step.Teleport: if (jump > .7f) Next(Step.Replay); break;
                case Step.Replay:
                    if (IntroTape.Replays > replaysAtStart || (tvPos != Vector3.zero && Vector3.Distance(p, tvPos) > 9)) Next(FindAnyObjectByType<PunchClock>() ? Step.ClockIn : Step.Menu);
                    break;
                case Step.ClockIn: if (PunchClock.ClockedIn) Next(Step.Menu); break;
                case Step.Menu: if (sawPause && !GameSession.Paused) Next(Practice("Practice_Ball") ? Step.GrabNear : Step.Walk); break;
                case Step.GrabNear: if (Held("Practice_Ball")) Next(Practice("Practice_Board") ? Step.GrabFar : Step.Walk); break;
                case Step.GrabFar: if (Held("Practice_Board")) Next(Step.Walk); break;
                case Step.Walk: if (Time.time - dirAt > .4f) { dirAt = Time.time; body.text = WalkText(cam.transform); } break;   // completed by entering PoolHall_L1
                case Step.Grab:
                    var tasks = FindAnyObjectByType<ShiftTasks>();
                    if (tasks) foreach (var it in tasks.items) if (it.body && GameInteractionState.IsHeld(it.body)) { Next(Step.Return); break; }
                    break;
                case Step.Return:
                    var t2 = FindAnyObjectByType<ShiftTasks>();
                    if (t2 && t2.CompletedCount > 0) Next(Step.Done);
                    break;
                case Step.Done: if (Time.time - shown > 9) { active = false; Hide(); enabled = false; } break;
                case Step.GogglesOn: if (!GogglesWorld.Owned) GogglesWorld.Owned = true; if (GogglesWorld.Worn) { wornFor = 0; Next(Step.GogglesLook); } break;
                case Step.GogglesLook:
                    if (GogglesWorld.Worn && (wornFor += Time.deltaTime) > 4) Next(Step.GogglesOff);   // just look; the tiles are taught in pool 3
                    break;
                case Step.GogglesOff: if (!GogglesWorld.Worn) Next(Step.GogglesDone); break;
                case Step.GogglesDone: if (Time.time - shown > 8) { step = Step.Off; active = false; Hide(); enabled = false; } break;
            }

            // The room's destination markers and pause controls already explain returning equipment.
            // Do not bring white grab/return/completion instructions in front of a held object.
            if (step >= Step.Grab && step <= Step.Done)
            {
                if (step != displayed) { displayed = step; shown = Time.time; }
                Hide();
                return;
            }

            if (step != displayed) { displayed = step; shown = Time.time; Show(vr); }
            Place(cam.transform);
            float fade = Mathf.Clamp01((Time.time - shown) / .6f);
            if (step == Step.Done) fade *= Mathf.Clamp01((9 - (Time.time - shown)) / 1.5f);
            if (step == Step.GogglesDone) fade *= Mathf.Clamp01((8 - (Time.time - shown)) / 1.5f);
            if (step == Step.Wait || step == Step.Off) fade = 0;   // nothing over the tape
            if (GameSession.Paused || TitleScreen.Showing) fade = 0;
            if (hiddenStep == step) fade = 0;   // the player hid this step; the next one shows again
            if (doneFlash > 0) { doneFlash -= Time.deltaTime; }
            head.alpha = fade * .75f; body.alpha = fade;
            body.color = new Color(1, 1, 1, body.alpha);
            if (doneFlash > 0) body.color = new Color(.6f, 1f, .75f, body.alpha);
            TMUCUI.FitCard(card, fade, head, body);
        }

        int replaysAtStart; float dirAt, wornFor;
        static Rigidbody Find(string name) { var go = GameObject.Find(name); return go ? go.GetComponent<Rigidbody>() : null; }
        static bool Practice(string name) => Find(name);
        static bool Held(string name) { var b = Find(name); return b && GameInteractionState.IsHeld(b); }

        /// <summary>Points the way to the corridor exit relative to where the player is facing.</summary>
        static string WalkText(Transform cam)
        {
            string where = "Go through the door at the end to reach the pool";
            var flow = FindAnyObjectByType<AdditionalLevelRuntime>();
            if (flow && flow.hasExit)
            {
                Vector3 to = flow.exitZone.center - cam.position; to.y = 0;
                if (to.sqrMagnitude > .25f)
                {
                    float a = Vector3.SignedAngle(TMUCUI.FlatForward(cam), to.normalized, Vector3.up);
                    where = Mathf.Abs(a) < 35 ? "The exit door is straight ahead (" + Mathf.RoundToInt(to.magnitude) + " m)"
                          : Mathf.Abs(a) > 135 ? "The exit door is BEHIND you - turn around"
                          : a > 0 ? "The exit door is to your RIGHT - turn right" : "The exit door is to your LEFT - turn left";
                }
            }
            return "FOLLOW THE CORRIDOR\n<size=70%>" + where + "</size>";
        }
        void Next(Step s)
        {
            if (step != Step.Wait && sfx) sfx.PlayOneShot(TMUCUI.Chime(), .6f);
            if (s == Step.Replay) replaysAtStart = IntroTape.Replays;
            if (s == Step.Menu) sawPause = false;
            if (s == Step.Move) travel = 0;
            step = s; doneFlash = .5f;
        }

        void Show(bool vr)
        {
            int total = vr ? 8 : 7;
            int n = step switch { Step.Turn => 1, Step.Move => 2, Step.Teleport => 3, Step.Replay => vr ? 4 : 3, Step.Menu => vr ? 5 : 4, Step.Walk => vr ? 6 : 5, Step.Grab => vr ? 7 : 6, Step.Return => vr ? 8 : 7, _ => 0 };
            head.text = (step == Step.Done ? "TUTORIAL COMPLETE" : step >= Step.GogglesOn ? "THE CHILD'S GOGGLES" : "TRAINING")
                      + "    <color=#9FD8D0>" + Hints.SkipKey + ": hide</color>";
            body.text = step switch
            {
                Step.Turn => vr ? "LOOK AROUND\n<size=70%>Turn your head, or push the RIGHT stick left / right</size>"
                                : "LOOK AROUND\n<size=70%>Hold the RIGHT mouse button and move the mouse</size>",
                Step.Move => vr ? "MOVE\n<size=70%>Push the LEFT stick to walk</size>"
                                : "MOVE\n<size=70%>Walk with W  A  S  D</size>",
                Step.Teleport => "TELEPORT\n<size=70%>Push the RIGHT stick forward, aim the arc at the floor, then let go</size>",
                Step.ClockIn => vr ? "CLOCK IN\n<size=70%>Point at the punch clock on the wall and pull the TRIGGER</size>"
                                   : "CLOCK IN\n<size=70%>Click the punch clock on the wall</size>",
                Step.Replay => vr ? "REPLAY THE TAPE\n<size=70%>Point a controller at the TV and pull the TRIGGER</size>"
                                  : "REPLAY THE TAPE\n<size=70%>Click the TV with the LEFT mouse button</size>",
                Step.Menu => vr ? "PAUSE MENU\n<size=70%>Press MENU on the LEFT controller, then choose RESUME</size>"
                                : "PAUSE MENU\n<size=70%>Press ESC, then click RESUME</size>",
                Step.Walk => "FOLLOW THE CORRIDOR\n<size=70%>Go through the door at the end to reach the pool</size>",
                Step.Grab => vr ? "GRAB EQUIPMENT\n<size=70%>Aim at a kickboard and HOLD GRIP. Move your hand to steer it</size>"
                                : "GRAB EQUIPMENT\n<size=70%>Aim at a kickboard and HOLD the LEFT mouse button. Scroll to pull it closer</size>",
                Step.Return => vr ? "PUT IT BACK\n<size=70%>Steer it to its glowing sign and RELEASE GRIP. Each return lights a lamp</size>"
                                  : "PUT IT BACK\n<size=70%>Move it over its glowing sign and RELEASE the mouse. Each return lights a lamp</size>",
                Step.GrabNear => vr ? "GRAB UP CLOSE\n<size=70%>Reach the ball on the bench with your hand and SQUEEZE GRIP</size>"
                                    : "GRAB\n<size=70%>Aim at the ball and HOLD the LEFT mouse button</size>",
                Step.GrabFar => vr ? "GRAB FROM AFAR\n<size=70%>Point at the far kickboard, HOLD GRIP, then pull your hand back to bring it in</size>"
                                   : "GRAB FROM AFAR\n<size=70%>Aim at the far kickboard, HOLD the LEFT mouse button, scroll to pull it closer</size>",
                Step.GogglesOn => "PUT ON THE GOGGLES\n<size=70%>" + (vr ? "Press X or A" : "Press F") + "</size>",
                Step.GogglesLook => vr ? "LOOK AROUND\n<size=70%>The goggles show what the pool remembers</size>"
                                       : "LOOK AROUND\n<size=70%>The goggles show what the pool remembers</size>",
                Step.GogglesOff => "TAKE THEM OFF\n<size=70%>" + (vr ? "Press X or A again" : "Press F again") + "</size>",
                Step.GogglesDone => "TWO WORLDS\n<size=70%>When something is under water or out of reach,\nlook again through the goggles</size>",
                Step.Done => "YOU KNOW THE JOB\n<size=70%>In each pool, pick up the equipment and the child's lost item.</size>",
                _ => ""
            };
        }

        void Place(Transform cam)
        {
            Vector3 f = TMUCUI.FlatForward(cam);
            float d = 1.45f;
            if (Physics.SphereCast(cam.position, .1f, f, out var h, d, ~0, QueryTriggerInteraction.Ignore)) d = Mathf.Max(.6f, h.distance - .1f);
            Vector3 target = cam.position + f * d + Vector3.down * (step == Step.Wait ? .42f : .12f);   // low while the tape plays, so the TV stays clear
            float k = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 3f);
            holder.position = Vector3.Lerp(holder.position == Vector3.zero ? target : holder.position, target, k);
            var look = holder.position - cam.position; look.y = 0;
            if (look.sqrMagnitude > .01f) holder.rotation = Quaternion.Slerp(holder.rotation, Quaternion.LookRotation(look), k);
            holder.localScale = Vector3.one * (d / 1.45f);
        }

        Step hiddenStep = Step.Off;
        void OnEnable() { HintSkip.Skipped += HideStep; }
        void OnDisable() { HintSkip.Skipped -= HideStep; }
        void HideStep() { hiddenStep = step; }
        void Hide() { if (head) head.alpha = 0; if (body) body.alpha = 0; if (card) card.gameObject.SetActive(false); }
    }
}
