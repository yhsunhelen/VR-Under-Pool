#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// Editor-only autopilot for the playthrough video (TMUC > Record Full Playthrough Video). It plays the whole game
    /// in desktop mode the way a player would: title, the full recruitment tape, the tutorial, three pools (walks to
    /// each item, puts the goggles on where needed, picks it up), the corridors, then both endings. Not in builds.
    /// </summary>
    public class DemoPilot : MonoBehaviour
    {
        public static bool Finished { get; private set; }
        public static string Status { get; private set; } = "";
        public static void Begin()
        {
            Finished = false;
            var go = new GameObject("Demo Pilot"); DontDestroyOnLoad(go); go.AddComponent<DemoPilot>();
        }

        CharacterController cc; DesktopRig rig; Camera cam;
        static string LogPath => Path.Combine(Application.dataPath, "../TMUC_ColourChecks/playthrough.txt");

        void Log(string s)
        {
            Status = s; Debug.Log("[TMUC DEMO] " + s);
            try { File.AppendAllText(LogPath, System.DateTime.Now.ToString("HH:mm:ss ") + Scene + "  " + s + "\n"); } catch { }
        }
        static string Scene => SceneManager.GetActiveScene().name;

        IEnumerator Wait(float s) { for (float t = 0; t < s; t += Mathf.Max(Time.unscaledDeltaTime, .001f)) yield return null; }

        IEnumerator FindPlayer()
        {
            for (float t = 0; t < 20; t += Time.unscaledDeltaTime)
            {
                rig = FindAnyObjectByType<DesktopRig>();
                if (rig && rig.isActiveAndEnabled && rig.head) { cc = rig.GetComponent<CharacterController>(); cam = rig.head.GetComponent<Camera>(); if (!cam) cam = Camera.main; yield break; }
                yield return null;
            }
            Log("no desktop player found");
        }

        IEnumerator NextScene(string from)
        {
            for (float t = 0; t < 40 && Scene == from; t += Time.unscaledDeltaTime) yield return null;
            yield return Wait(2.2f);           // the room arrives, the job board shows
            yield return FindPlayer();
        }

        // ---------------- looking and walking ----------------
        Vector3 Eye => rig.head.position;
        IEnumerator LookAt(Vector3 target, float seconds = .8f)
        {
            Vector3 from = rig.head.forward, to = (target - Eye).normalized;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / seconds);
                rig.SetLookDirection(Vector3.Slerp(from, to, k)); yield return null;
            }
            rig.SetLookDirection(to);
        }
        IEnumerator Turn(float degrees, float seconds)
        {
            Vector3 start = rig.head.forward;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / seconds);
                rig.SetLookDirection(Quaternion.AngleAxis(degrees * k, Vector3.up) * start); yield return null;
            }
        }

        static bool IsPool => Scene.StartsWith("PoolHall_");
        // the basin (same rectangle in all three halls): never walk into it
        static bool InBasin(Vector3 p, float margin = .55f) => IsPool && p.x > -4 - margin && p.x < 3 + margin && p.z > -20 - margin && p.z < -4 + margin;
        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        IEnumerator Walk(Vector3 goal, float stop = .4f, float maxSeconds = 45, bool lookAhead = true)
        {
            goal.y = rig.transform.position.y;
            Vector3 heading = Flat(rig.head.forward).normalized;
            float stuck = 0; Vector3 lastPos = rig.transform.position;
            for (float t = 0; t < maxSeconds; t += Time.unscaledDeltaTime)
            {
                Vector3 pos = rig.transform.position, to = Flat(goal - pos);
                if (to.magnitude < stop) yield break;
                Vector3 want = to.normalized, dir = Vector3.zero;
                foreach (float ang in new[] { 0f, 20f, -20f, 40f, -40f, 60f, -60f, 85f, -85f, 110f, -110f, 140f, -140f })
                {
                    var d = Quaternion.AngleAxis(ang, Vector3.up) * Vector3.Slerp(heading, want, .6f).normalized;
                    Vector3 c = pos + Vector3.up * (cc.height * .5f);
                    bool wall = Physics.SphereCast(c, cc.radius * .9f, d, out var hit, .7f, ~0, QueryTriggerInteraction.Ignore) && !hit.rigidbody;
                    if (!wall && !InBasin(pos + d * .7f)) { dir = d; break; }
                }
                if (dir == Vector3.zero) dir = want;
                heading = Vector3.Slerp(heading, dir, .25f).normalized;
                float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
                cc.Move(heading * 1.45f * dt);
                if (lookAhead) rig.SetLookDirection(Vector3.Slerp(rig.head.forward, heading + Vector3.down * .12f, 4 * dt));
                if ((rig.transform.position - lastPos).sqrMagnitude < .0001f) stuck += dt; else stuck = 0;
                lastPos = rig.transform.position;
                if (stuck > 2.5f) { Log("stuck, stepping closer"); Teleport(pos + want * .8f); stuck = 0; }
                yield return null;
            }
            Log("walk timed out, cutting to the goal");
            Teleport(goal);
        }
        void Teleport(Vector3 p) { cc.enabled = false; p.y = rig.transform.position.y; rig.transform.position = p; cc.enabled = true; }

        // ---------------- acting ----------------
        IEnumerator Press(Collider c, float look = .7f)
        {
            if (!c) yield break;
            yield return LookAt(c.bounds.center, look);
            yield return Wait(.25f);
            TMUCPointer.PilotPress = c;
            for (int i = 0; i < 10 && TMUCPointer.PilotPress == c; i++) yield return null;
            TMUCPointer.PilotPress = null;
            yield return Wait(.5f);
        }
        IEnumerator Hold(Rigidbody body, float seconds)
        {
            DesktopObjectInteraction.PilotHold(body);
            yield return Wait(seconds);
            if (DesktopObjectInteraction.HeldBody == body) DesktopObjectInteraction.ForceRelease();
        }
        IEnumerator Goggles(bool on)
        {
            if (!GogglesWorld.Owned || GogglesWorld.Worn == on) yield break;
            GogglesWorld.SetWorn(on);
            yield return Wait(1.6f);
        }
        Collider NextTile(Transform root)
        {
            if (!root) return null;
            return root.GetComponentsInChildren<BoxCollider>().FirstOrDefault(b => b.enabled && b.isTrigger && b.name.StartsWith("Memory tile"));
        }

        static Vector3 BasinEdge(Vector3 item, float y)
        {
            // nearest side of the basin, a step back onto the deck
            float x = Mathf.Clamp(item.x, -4, 3), z = Mathf.Clamp(item.z, -20, -4);
            float dl = Mathf.Abs(item.x + 4), dr = Mathf.Abs(3 - item.x), dn = Mathf.Abs(-4 - item.z), df = Mathf.Abs(item.z + 20), m = Mathf.Min(dl, dr, dn, df);
            if (m == dl) x = -4 - 1.1f; else if (m == dr) x = 3 + 1.1f; else if (m == dn) z = -4 + 1.1f; else z = -20 - 1.1f;
            return new Vector3(x, y, z);
        }
        Vector3 StandFor(Vector3 item)
        {
            Vector3 p = rig.transform.position;
            if (InBasin(item, .3f)) return BasinEdge(item, p.y);
            Vector3 away = Flat(p - item); if (away.sqrMagnitude < .01f) away = Vector3.back;
            Vector3 s = item + away.normalized * 1.4f; s.y = p.y;
            return InBasin(s) ? BasinEdge(s, p.y) : s;
        }

        IEnumerator PickUp(ShiftTasks tasks, ShiftTasks.Item it)
        {
            var body = it.body; if (!body || it.done) yield break;
            Log("going for " + body.name);
            yield return Walk(StandFor(body.worldCenterOfMass));
            yield return LookAt(body.worldCenterOfMass, .8f);
            if (!GameInteractionState.CanTake(body) && GogglesWorld.Owned && !GogglesWorld.Worn)
            {
                Log("out of reach without the goggles: putting them on");
                yield return Goggles(true);
                yield return Wait(1.5f);                         // tethered things drop, the memory water drains
                yield return LookAt(body.worldCenterOfMass, .6f);
            }
            // level 3 slippers: light the tiles first
            if (GameInteractionState.Locked.Contains(body))
            {
                var stairs = GameObject.Find("Memory Stairs");
                if (stairs)
                {
                    yield return Goggles(true);
                    yield return Wait(1f);
                    for (int n = 0; n < 12; n++)
                    {
                        var tile = NextTile(stairs.transform); if (!tile) break;
                        yield return Press(tile, .6f);
                    }
                    Log("tiles lit, the slippers come down");
                    for (float t = 0; t < 12 && GameInteractionState.Locked.Contains(body); t += Time.unscaledDeltaTime)
                    { rig.SetLookDirection(Vector3.Slerp(rig.head.forward, (body.worldCenterOfMass - Eye).normalized, .08f)); yield return null; }
                    yield return Wait(1f);
                    yield return Walk(StandFor(body.worldCenterOfMass));
                    yield return LookAt(body.worldCenterOfMass, .6f);
                }
            }
            for (float t = 0; t < 3 && !GameInteractionState.CanTake(body); t += Time.unscaledDeltaTime) yield return null;
            if (!GameInteractionState.CanTake(body)) { Log("could not take " + body.name + ", skipping"); yield break; }
            yield return Wait(.3f);
            DesktopObjectInteraction.PilotHold(body);
            for (float t = 0; t < 1.5f && !it.done; t += Time.unscaledDeltaTime) yield return null;
            if (DesktopObjectInteraction.HeldBody == body) DesktopObjectInteraction.ForceRelease();
            // watch it fly home
            for (float t = 0; t < 1.4f; t += Time.unscaledDeltaTime) { rig.SetLookDirection(Vector3.Slerp(rig.head.forward, (body.worldCenterOfMass - Eye).normalized, .06f)); yield return null; }
            yield return Wait(.4f);
        }

        IEnumerator LeaveRoom()
        {
            var flow = FindObjectsByType<AdditionalLevelRuntime>(FindObjectsSortMode.None).FirstOrDefault(f => f.gameObject.scene == SceneManager.GetActiveScene());
            string from = Scene;
            if (!flow) { Log("no exit found"); yield break; }
            Vector3 exit = flow.exitZone.size.sqrMagnitude > .01f ? flow.exitZone.center : flow.threshold;
            Log("heading for the exit at " + exit);
            yield return Walk(exit, .3f, 60);
            Vector3 fwd = flow.exitForward.sqrMagnitude > .01f ? flow.exitForward.normalized : Flat(rig.head.forward).normalized;
            for (float t = 0; t < 6 && Scene == from; t += Time.unscaledDeltaTime) { cc.Move(fwd * 1.2f * Mathf.Min(Time.unscaledDeltaTime, .05f)); yield return null; }
            if (Scene == from) { Log("doorway did not trigger, loading " + flow.Destination); GameSession.Instance.Load(flow.Destination); }
            yield return NextScene(from);
        }

        // ---------------- the rooms ----------------
        IEnumerator Start()
        {
            try { File.WriteAllText(LogPath, ""); } catch { }
            Log("demo started");
            for (float t = 0; t < 15 && !GameSession.Instance; t += Time.unscaledDeltaTime) yield return null;
            yield return Wait(5f);                                   // the title screen
            Log("START NEW GAME");
            GameSession.Instance.Perform(0);
            yield return Wait(3f); yield return FindPlayer();

            // the recruitment tape, all of it
            var tv = GameObject.Find("Intro_TrainingTV_Screen");
            if (tv) yield return LookAt(tv.GetComponentInChildren<Renderer>().bounds.center, 1.2f);
            for (float t = 0; t < 240 && !(IntroTape.Current && IntroTape.Current.Finished); t += Time.unscaledDeltaTime) yield return null;
            Log("tape over, tutorial");
            yield return Wait(2f);
            yield return Turn(-80, 2.5f); yield return Turn(80, 2.5f);     // LOOK AROUND
            yield return Wait(1f);
            Vector3 ahead = rig.transform.position + Flat(rig.head.forward).normalized * 2.2f;
            yield return Walk(ahead, .3f, 8);                                // MOVE
            yield return Wait(1f);
            var clock = GameObject.Find("Punch clock target");
            if (clock) { yield return Walk(StandFor(clock.transform.position)); yield return Press(clock.GetComponent<Collider>()); yield return Wait(2.5f); }
            var ball = GameObject.Find("Practice_Ball");
            if (ball) { var b = ball.GetComponent<Rigidbody>(); yield return Walk(StandFor(b.worldCenterOfMass)); yield return LookAt(b.worldCenterOfMass); yield return Hold(b, 2.2f); yield return Wait(1.5f); }
            var board = GameObject.Find("Practice_Board");
            if (board) { var b = board.GetComponent<Rigidbody>(); yield return LookAt(b.worldCenterOfMass, 1f); yield return Hold(b, 2.2f); yield return Wait(1.5f); }
            yield return Wait(2f);
            yield return LeaveRoom();

            foreach (var pool in new[] { "PoolHall_L1", "Corridor_01_Clean", "PoolHall_L2", "Corridor_02_Damp", "PoolHall_L3" })
            {
                if (Scene != pool) Log("expected " + pool);
                if (IsPool) yield return Pool(); else yield return Corridor();
            }

            // the last corridor: first ending, goggles off
            yield return CorridorLast(false);
            Log("ending: Closed");
            yield return Wait(26f);
            Log("second ending: back to the last corridor");
            GameSession.Instance.Load("Corridor_03_Overgrown");
            yield return NextScene(Scene);
            yield return CorridorLast(true);
            Log("ending: Bloom");
            yield return Wait(32f);
            Log("demo finished");
            Finished = true;
        }

        IEnumerator Pool()
        {
            yield return Wait(3f);                                       // read the job board
            var tasks = FindObjectsByType<ShiftTasks>(FindObjectsSortMode.None).FirstOrDefault(s => s.gameObject.scene == SceneManager.GetActiveScene());
            if (!tasks) { Log("no tasks here"); yield return LeaveRoom(); yield break; }
            if (Scene != "PoolHall_L1") { yield return Goggles(true); yield return Wait(2f); yield return Goggles(false); yield return Wait(1f); }   // show both worlds
            for (int guard = 0; guard < 8 && !tasks.IsComplete; guard++)
            {
                Vector3 me = rig.transform.position;
                // lost item last in level 3 (the tiles), otherwise nearest first
                var next = tasks.items.Where(i => i.body && !i.done && i.body.gameObject.activeInHierarchy)
                    .OrderBy(i => Scene == "PoolHall_L3" && i.role == "grab_lost_item" ? 1 : 0)
                    .ThenBy(i => Flat(i.body.worldCenterOfMass - me).magnitude).FirstOrDefault();
                if (next == null) break;
                yield return PickUp(tasks, next);
            }
            Log(tasks.IsComplete ? "pool clean" : "pool not complete (" + tasks.CompletedCount + "/" + tasks.RequiredCount + ")");
            yield return Wait(Scene == "PoolHall_L1" ? 7f : 4f);       // level 1: the goggles fly to you
            yield return Goggles(false);
            if (!tasks.IsComplete) LevelFlowSettings.RuntimeTest = true;  // never stall the recording
            yield return LeaveRoom();
            LevelFlowSettings.RuntimeTest = false;
        }

        IEnumerator Corridor()
        {
            yield return Wait(2.5f);
            yield return Goggles(true);
            yield return Wait(1.5f);
            if (Scene == "Corridor_01_Clean")
            {
                for (int n = 0; n < 8; n++)
                {
                    var tile = NextTile(CorridorSecrets.Tiles ? CorridorSecrets.Tiles.transform : null); if (!tile) break;
                    yield return Press(tile, .6f);
                }
            }
            yield return Turn(-40, 2f); yield return Turn(40, 2f);            // footprints and the wall writing
            yield return Wait(2.5f);
            yield return Goggles(false);
            yield return Wait(1.5f);
            yield return LeaveRoom();
        }

        IEnumerator CorridorLast(bool wearGoggles)
        {
            yield return Wait(2.5f);
            yield return Goggles(true);
            yield return Turn(-40, 2f); yield return Turn(40, 2f);
            yield return Wait(2f);
            if (!wearGoggles) yield return Goggles(false);
            yield return Wait(2f);
            yield return LeaveRoom();
        }
    }
}
#endif
