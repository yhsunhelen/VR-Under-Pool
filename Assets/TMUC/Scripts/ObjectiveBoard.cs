using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// A floating job board in every pool room: what to return, where it goes, live counts and the four task lamps.
    /// It pops up in front of the player on arrival and whenever a lamp lights, and is toggled with Y on the left
    /// controller (desktop: Tab); otherwise it stays out of the way. The destination markers in the room are enlarged
    /// and given a light beam so they can be found from across the hall.
    /// </summary>
    public class ObjectiveBoard : MonoBehaviour
    {
        ShiftTasks tasks; TextMeshPro header, lines, footer, toggleHint; MeshRenderer[] lamps; Material on, off;
        Transform board; string lostName;
        bool shown; float autoHideAt, scale; int lastCount = -1; bool yWas; AudioSource sfx;
        public static bool Visible { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); }
        static void Loaded(Scene s, LoadSceneMode m)
        {
            if (!s.name.StartsWith("PoolHall_")) return;
            var go = new GameObject("Objective Board"); SceneManager.MoveGameObjectToScene(go, s); go.AddComponent<ObjectiveBoard>();
        }

        System.Collections.IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(1.5f);   // let the rig settle at its arrival point
            tasks = FindAnyObjectByType<ShiftTasks>(); var cam = Camera.main;
            if (!tasks || !cam) yield break;
            string scene = gameObject.scene.name;
            lostName = scene == "PoolHall_L1" ? "GOGGLES" : scene == "PoolHall_L2" ? "SWIM PASS" : "SLIPPERS";
            Build(cam.transform);
            EnlargeMarkers();
            if (ShiftTasks.SingleTask && tasks.Key != null && !keyBeam) KeyMarker();
            if (ShiftTasks.AutoReturn) ItemBeams();
        }

        void Build(Transform cam)
        {
            board = new GameObject("Board").transform; board.SetParent(transform, false);
            board.position = Target(cam); board.rotation = Quaternion.LookRotation(TMUCUI.FlatForward(cam));
            board.localScale = Vector3.zero;
            sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 0; sfx.volume = .35f;
            Show(7f);   // on arrival

            var bg = TMUCUI.PanelMaterial(new Color(.015f, .06f, .07f, .82f), .012f, false, new Color(.45f, 1f, .9f, .9f));
            TMUCUI.Quad("Panel", board, Vector3.zero, new Vector2(2.5f, 1.45f), bg);
            header = TMUCUI.Text("Header", board, new Vector3(0, .52f, -.01f), 1.15f, new Vector2(2.3f, .3f));
            header.fontStyle = FontStyles.Bold; header.characterSpacing = 10; header.color = new Color(.75f, 1f, .95f);
            lines = TMUCUI.Text("Lines", board, new Vector3(0, .02f, -.01f), .82f, new Vector2(2.3f, .7f), TextAlignmentOptions.Left);
            lines.lineSpacing = 22;
            footer = TMUCUI.Text("Footer", board, new Vector3(0, -.6f, -.01f), .62f, new Vector2(2.3f, .2f));
            footer.color = new Color(.85f, .95f, .95f, .85f);
            toggleHint = TMUCUI.Text("Toggle hint", board, new Vector3(0, -.86f, -.01f), .5f, new Vector2(2.3f, .15f));
            toggleHint.color = new Color(.7f, .9f, .9f, .8f);

            on = TMUCUI.PanelMaterial(new Color(.35f, 1f, .55f, 1f), .05f, true, Color.white, 0, 3010);
            off = TMUCUI.PanelMaterial(new Color(.9f, .25f, .2f, .9f), .05f, true, new Color(1, .6f, .5f, 1), 0, 3010);
            lamps = new MeshRenderer[4];
            for (int i = 0; i < 4; i++)
                lamps[i] = TMUCUI.Quad("Lamp " + i, board, new Vector3(.66f + i * .16f, .52f, -.012f), new Vector2(.13f, .13f), off).GetComponent<MeshRenderer>();
            header.transform.localPosition = new Vector3(-.3f, .52f, -.01f);
            header.rectTransform.sizeDelta = new Vector2(1.8f, .3f); header.textWrappingMode = TextWrappingModes.NoWrap; header.alignment = TextAlignmentOptions.Left;
        }

        const float Dist = 1.9f;
        static Vector3 Target(Transform cam)
        {
            Vector3 f = TMUCUI.FlatForward(cam); float d = Dist;
            if (Physics.SphereCast(cam.position, .15f, f, out var h, d, ~0, QueryTriggerInteraction.Ignore)) d = Mathf.Max(.8f, h.distance - .15f);
            return cam.position + f * d + Vector3.up * .15f;   // slightly above eye level, clear of the hints below
        }
        void Show(float seconds)
        {
            if (!shown && sfx) sfx.PlayOneShot(TMUCUI.Chime(), .5f);
            shown = true; autoHideAt = seconds > 0 ? Time.time + seconds : float.MaxValue;
            var cam = Camera.main; if (cam && scale < .05f) board.position = Target(cam.transform);
        }
        bool TogglePressed()
        {
            if (TMUCUI.DesktopView) return UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.tabKey.wasPressedThisFrame;
            bool y = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.LeftHand).TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out bool v) && v;
            bool pressed = y && !yWas; yWas = y; return pressed;
        }

        Transform keyBeam;
        void KeyMarker()
        {
            var key = tasks ? tasks.Key : null; if (key == null) return;
            keyBeam = new GameObject("Key item beam").transform; keyBeam.SetParent(transform, false);
            var mat = TMUCUI.PanelMaterial(new Color(.95f, .75f, 1f, .28f), 0, false, null, 1);
            TMUCUI.Quad("Beam", keyBeam, new Vector3(0, 1.2f, 0), new Vector2(.09f, 2.4f), mat).AddComponent<TaskDestinationLabel>();
            var label = TMUCUI.Text("Label", keyBeam, new Vector3(0, 2.55f, 0), 1.3f, new Vector2(1.6f, .3f));
            label.text = lostName; label.fontStyle = FontStyles.Bold; label.color = new Color(.95f, .8f, 1f); TMUCUI.Outline(label, .2f);
            label.gameObject.AddComponent<TaskDestinationLabel>();
        }

        readonly System.Collections.Generic.List<(ShiftTasks.Item item, Transform beam)> beams = new System.Collections.Generic.List<(ShiftTasks.Item, Transform)>();
        void ItemBeams()
        {
            var mat = TMUCUI.PanelMaterial(new Color(.55f, 1f, .9f, .22f), 0, false, null, 1);
            foreach (var it in tasks.items)
            {
                if (!it.body) continue;
                var t = new GameObject("Item beam").transform; t.SetParent(transform, false);
                TMUCUI.Quad("Beam", t, new Vector3(0, 1.1f, 0), new Vector2(.06f, 2f), mat).AddComponent<TaskDestinationLabel>();
                beams.Add((it, t));
            }
        }

        void EnlargeMarkers()
        {
            var root = GameObject.Find("Task destinations"); if (!root) return;
            if (ShiftTasks.AutoReturn || (ShiftTasks.SingleTask && tasks && tasks.Key != null)) { root.SetActive(false); if (!ShiftTasks.AutoReturn) KeyMarker(); return; }   // nothing to return anywhere now
            var beam = TMUCUI.PanelMaterial(new Color(.45f, 1f, .85f, .22f), 0, false, null, 1);
            foreach (var t in root.GetComponentsInChildren<TextMeshPro>(true))
            {
                t.fontSize *= 2.1f; t.rectTransform.sizeDelta *= 2.1f; t.fontStyle = FontStyles.Bold;
                t.transform.position += Vector3.up * .35f;
                TMUCUI.Outline(t, .2f);
                var b = TMUCUI.Quad("Beam", t.transform, new Vector3(0, -1.1f, .01f), new Vector2(.08f, 1.9f), beam);
                b.AddComponent<TaskDestinationLabel>();
            }
        }

        void Update()
        {
            if (!tasks || !board) return;
            foreach (var (it, beam) in beams)
            {
                if (!beam) continue;
                bool on = it.body && !it.done && it.body.gameObject.activeInHierarchy;
                beam.gameObject.SetActive(on);
                if (on) beam.position = it.body.worldCenterOfMass;
            }
            if (keyBeam)
            {
                var key = tasks.Key;
                bool on = key != null && key.body && !key.done && key.body.gameObject.activeInHierarchy;
                keyBeam.gameObject.SetActive(on);
                if (on) keyBeam.position = key.body.worldCenterOfMass;
            }
            var cam = Camera.main;
            if (!GameSession.Paused && TogglePressed()) { if (shown) shown = false; else Show(0); }
            if (tasks.CompletedCount != lastCount) { if (lastCount >= 0) Show(3.5f); lastCount = tasks.CompletedCount; }
            if (shown && Time.time > autoHideAt) shown = false;
            bool vis = shown && !GameSession.Paused && !TitleScreen.Showing;
            scale = Mathf.MoveTowards(scale, vis ? 1 : 0, Time.unscaledDeltaTime / .18f);
            Visible = scale > .01f;
            if (cam)
            {
                // follows the player's gaze lazily while open, like a held clipboard
                float k = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 2.5f);
                board.position = Vector3.Lerp(board.position, Target(cam.transform), k);
                var look = board.position - cam.transform.position; look.y = 0;
                if (look.sqrMagnitude > .01f) board.rotation = Quaternion.Slerp(board.rotation, Quaternion.LookRotation(look), k);
                float dist = Vector3.Distance(board.position, cam.transform.position);
                board.localScale = Vector3.one * (dist / 3.4f) * (.85f + .15f * scale) * (scale > 0 ? 1 : 0);
                board.gameObject.SetActive(Visible);
            }
            int boards = tasks.items.Count(i => i.body && i.role == "grab_kickboard"), boardsDone = tasks.items.Count(i => i.body && i.role == "grab_kickboard" && i.done);
            int floats = tasks.items.Count(i => i.body && i.role == "grab_return_zone"), floatsDone = tasks.items.Count(i => i.body && i.role == "grab_return_zone" && i.done);
            header.text = tasks.IsComplete ? "POOL CLOSED" : "CLOSE THIS POOL";
            string Row(string what, string where, int done, int total) =>
                (done >= total ? "<color=#7CFFA0>" : "<color=#FFFFFF>") + what + "</color>  <color=#8FE8DC>→ " + where + "</color>   <b>" + done + " / " + total + "</b>";
            if (ShiftTasks.AutoReturn)
            {
                bool vrA = !TMUCUI.DesktopView; string ga = vrA ? "X / A" : "F", scn = gameObject.scene.name;
                int need = tasks.RequiredCount, got = tasks.CompletedCount;
                header.text = tasks.IsComplete ? "POOL CLOSED" : "CLEAN THIS POOL";
                lines.text = tasks.IsComplete ? "<color=#7CFFA0>Every piece is back in its place.</color>"
                    : "Pick up the 4 pieces of equipment and the child's " + lostName.ToLower() + ".\nEach one goes back to its place by itself.   <b>" + got + " / " + need + "</b>"
                      + (scn == "PoolHall_L2" ? "\n<color=#E9B8FF>Some are under the water: the goggles (" + ga + ") drain it.</color>"
                       : scn == "PoolHall_L3" ? "\n<color=#E9B8FF>Some hang on ropes: through the goggles (" + ga + ") they fall.</color>" : "");
                footer.text = tasks.IsComplete ? "The STAFF ONLY door is open." : (vrA ? "B" : "G") + ": show where they are";
                toggleHint.text = (vrA ? "Y (left controller)" : "TAB") + ":  show / hide this board";
                return;
            }
            if (ShiftTasks.SingleTask && tasks.Key != null)
            {
                bool vrNow = !TMUCUI.DesktopView;
                string scene = gameObject.scene.name, g = vrNow ? "X / A" : "F", press = vrNow ? "point and pull the TRIGGER" : "click";
                header.text = tasks.IsComplete ? "POOL CLOSED" : scene == "PoolHall_L2" ? "BRING UP THE SWIM PASS" : scene == "PoolHall_L3" ? "BRING DOWN THE SLIPPERS" : "FIND THE CHILD'S GOGGLES";
                lines.text = tasks.IsComplete ? "<color=#7CFFA0>You found it. The pool closed itself.</color>"
                    : scene == "PoolHall_L2" ? "It lies at the bottom, under the water. You can't reach into the water,\nbut the goggles (" + g + ") show the pool dry. Then grab it and lift it out."
                    : scene == "PoolHall_L3" ? "The slippers hang above the pool. Put on the goggles (" + g + "):\nglowing tiles appear. Press them in order (" + press + "), then catch the slippers."
                    : "A child left their goggles somewhere by the pool.\nFind them and pick them up. That closes the pool.";
                footer.text = tasks.IsComplete ? "The STAFF ONLY door is open."
                    : scene == "PoolHall_L2" ? "Keep away from the glowing stone: it snatches things." : "Follow the glowing beam.";
                toggleHint.text = (vrNow ? "Y (left controller)" : "TAB") + ":  show / hide this board";
                return;
            }
            lines.text = Row("KICKBOARDS", "CABINET SLOTS", boardsDone, boards) + "\n"
                       + Row("SWIM RING + BALL", "RETURN FLOATS", floatsDone, floats) + "\n"
                       + (tasks.gogglesFound ? "<color=#E9B8FF>CHILD'S " + lostName + "  → LOST & FOUND   RETURNED</color>"
                                             : "<color=#E9B8FF>CHILD'S " + lostName + "</color>  <color=#8FE8DC>→ LOST & FOUND</color>   <size=80%>(optional)</size>");
            bool vr = !TMUCUI.DesktopView;
            footer.text = tasks.IsComplete ? "All lights are green. The STAFF ONLY door is open."
                : gameObject.scene.name == "PoolHall_L2" ? "What is in the water can't be taken. Goggles (" + (vr ? "X / A" : "F") + ") drain it. Avoid the stone."
                : gameObject.scene.name == "PoolHall_L3" ? "Without goggles things fall UP into the water. With them (" + (vr ? "X / A" : "F") + ") they fall down."
                : "When all four lights are green, the STAFF ONLY door opens.";
            toggleHint.text = (vr ? "Y (left controller)" : "TAB") + ":  show / hide this board";
            int c = tasks.CompletedCount;
            for (int i = 0; i < lamps.Length; i++) lamps[i].sharedMaterial = i < c ? on : off;
        }
    }
}
