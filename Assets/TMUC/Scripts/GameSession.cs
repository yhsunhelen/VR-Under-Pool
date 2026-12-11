using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

namespace TMUC
{
    public class GameSession : MonoBehaviour
    {
        public static GameSession Instance { get; private set; }
        public static bool Paused { get; private set; }
        public static bool SuppressMenusForChecks;
        public bool WaterSound { get; private set; } = true;
        public bool IsLoading { get; private set; }
        public bool InRun => inRun;
        PoolEntryMenu menu;
        TMP_Text hud;
        ShiftTasks tasks;
        readonly List<Behaviour> stopped = new List<Behaviour>();
        bool menuWasDown, inRun, help;
        string currentScene;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Instance = null; Paused = false; SuppressMenusForChecks = false; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            if (!Instance) new GameObject("TMUC Game Session").AddComponent<GameSession>();
        }
        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this; DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += SceneReady;
        }
        void OnDestroy() { SceneManager.sceneLoaded -= SceneReady; if (Instance == this) { Time.timeScale = 1; Instance = null; Paused = false; } }
        void SceneReady(Scene scene, LoadSceneMode mode)
        {
            if (!GameProgress.IsGameScene(scene.name)) return;
            currentScene = scene.name; menu = null; hud = null; stopped.Clear(); Paused = false; Time.timeScale = 1;
            tasks = FindAnyObjectByType<ShiftTasks>();
            if (inRun) GameProgress.Checkpoint(scene.name);
            StartCoroutine(PrepareRoom(scene));
        }
        IEnumerator PrepareRoom(Scene scene)
        {
            yield return new WaitForSecondsRealtime(1.4f);
            if (SceneManager.GetActiveScene() != scene) yield break;
            ApplySound();
            var desktop = FindAnyObjectByType<DesktopRig>();
            if (desktop && !desktop.GetComponent<DesktopObjectInteraction>()) desktop.gameObject.AddComponent<DesktopObjectInteraction>();
            if (SuppressMenusForChecks) yield break;
            if (currentScene == "Corridor_00_Intro" && !inRun || currentScene.StartsWith("Ending_")) OpenMenu();
            else BuildHud();
        }
        void Update()
        {
            if (!GameProgress.IsGameScene(SceneManager.GetActiveScene().name)) return;
            bool down = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.LeftHand).TryGetFeatureValue(UnityEngine.XR.CommonUsages.menuButton, out bool value) && value;
            bool escape = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            if (!SuppressMenusForChecks && !IsLoading && (escape || down && !menuWasDown))
            {
                if (Paused && inRun && !currentScene.StartsWith("Ending_")) CloseMenu(); else OpenMenu();
            }
            menuWasDown = down;
            if (hud) { hud.gameObject.SetActive(!Paused); string t = ObjectiveText(false); if (t != hud.text) { hud.text = t; FitHud(); } }
        }
        public string ObjectiveText(bool detailed)
        {
            // Reminder while every exit is forced open for walkthroughs (TMUC > Testing > Open all doors).
            string text = ObjectiveTextCore(detailed);
            return LevelFlowSettings.Testing ? "[TEST MODE: ALL DOORS OPEN]\n" + text : text;
        }

        // Story beats (see the story document): the player is Xiaoman Chen, opening-day swimmer No. 0001,
        // back for one last closing shift the night before the Dawn Aquatic Center is demolished.
        static readonly Dictionary<string, (string title, string lost, string memory)> Rooms = new Dictionary<string, (string, string, string)>
        {
            { "PoolHall_L1", ("THE FAMILIAR POOL  -  OCT 29 1999", "goggles", "Opening day. Mom bought me these goggles.\nThrough them, the light under the water had colours.") },
            { "PoolHall_L2", ("THE EMPTY POOL  -  NOV 7 1999", "swim pass", "Pass No. 0001. At closing something fell through the roof.\nThe water turned every colour. I swam towards it.") },
            { "PoolHall_L3", ("THE INVERTED POOL", "slippers", "I left my slippers at the edge and went under.\nMom carried me out barefoot. She never stopped looking.") },
        };
        static readonly Dictionary<string, string> Corridors = new Dictionary<string, string>
        {
            { "Corridor_01_Clean", "STAFF CORRIDOR\nThe roster says: 10/29, closing clean, X. Chen. Mom's shift." },
            { "Corridor_02_Damp", "STAFF CORRIDOR\nThe walls are sweating. Only one name is left on the staff board." },
            { "Corridor_03_Overgrown", "THE LAST CORRIDOR\nDaylight is close. Walk out with the goggles OFF and the shift is over.\nWalk out with them ON, and the pool keeps you." },
        };

        string ObjectiveTextCore(bool detailed)
        {
            if (currentScene != null && currentScene.StartsWith("Ending_"))
                return (currentScene == "Ending_Closed"
                    ? "THE SHIFT IS CLOSED\nEvery light is green. The pass and the slippers are back\nin Lost & Found, where Mom kept them. The goggles stay with you.\nThe building comes down today. You can let it go."
                    : "THE POOL REMEMBERS\nYou walked out with the goggles still on.\nThe colour came with you, and now it is spreading.\nSomewhere, Mom is still looking.")
                    + "\n\nRecovered belongings: " + GameProgress.RecoveredCount + " / 3\nPut on the goggles (X / A, desktop F) and look again.\nThank you for playing.";
            if (tasks)
            {
                var room = Rooms.TryGetValue(currentScene, out var r) ? r : ("THE POOL", "lost item", "");
                string g = TMUCUI.DesktopView ? "F" : "X / A";
                string goal = currentScene == "PoolHall_L2" ? "Goggles on (" + g + "), then lift the swim pass off the bottom"
                            : currentScene == "PoolHall_L3" ? "Goggles on (" + g + "), press the tiles in order, catch the slippers"
                            : "Find the child's goggles and pick them up";
                string status = tasks.IsComplete ? "Pool closed - EXIT UNLOCKED, follow STAFF ONLY"
                              : ShiftTasks.SingleTask && tasks.Key != null ? goal : "Return equipment: " + tasks.CompletedCount + " / " + tasks.RequiredCount;
                string memory = tasks.gogglesFound && room.Item3.Length > 0 ? "\n<color=#F2C7FF><i>" + room.Item3 + "</i></color>" : "";
                if (ShiftTasks.AutoReturn)
                {
                    string count = tasks.IsComplete ? "Pool clean - the STAFF ONLY door is open" : "Pick up the equipment and the child's " + room.Item2 + "   " + tasks.CompletedCount + " / " + tasks.RequiredCount;
                    if (detailed) return room.Item1 + "\n" + count + "\nEach one goes back to its place by itself." + memory;
                    if (tasks.IsComplete) return count + memory;
                    return count + "\n" + (TMUCUI.DesktopView ? "G" : "B") + ": show where they are";
                }
                if (ShiftTasks.SingleTask && tasks.Key != null)
                {
                    // only what the player needs: the goal, and the key that shows where the item is
                    if (detailed) return room.Item1 + "\n" + status + memory;
                    if (tasks.IsComplete) return status + memory;
                    return status + "\n" + (TMUCUI.DesktopView ? "G" : "B") + ": show where it is";
                }
                return room.Item1 + "\n" + status + (detailed
                    ? "\nBoards: separate cabinet slots. Ring + ball: RETURN FLOATS.\nRelease each item to confirm its return.\nIf it belongs to a child, keep it safe: take the " + room.Item2 + " to LOST & FOUND.\n" + (tasks.gogglesFound ? "Lost item returned." : "Lost item still missing.") + memory
                    : memory.Length > 0 ? memory : "\nMenu / Esc: pause     Y / Tab: job board" + (GogglesWorld.Owned ? "     X / A / F: goggles" : ""));
            }
            if (currentScene == "Corridor_00_Intro" && !detailed) return "Follow the corridor to the first pool";
            if (currentScene == "Corridor_00_Intro")
                return "NIGHT SHIFT  -  THE LAST NIGHT BEFORE DEMOLITION\nWatch the training tape. Then close three pools:\npick up the equipment and the child's lost item\nin each; they go back to their places by themselves.";
            string beat = currentScene != null && Corridors.TryGetValue(currentScene, out var c) ? c : "FOLLOW THE CORRIDOR";
            if (detailed) return beat + "\nThe next pool is through the open doorway.";
            return currentScene == "Corridor_03_Overgrown" ? beat.Substring(beat.IndexOf('\n') + 1) : "Follow the corridor to the next pool";
        }
        const string Controls = "MOVE  Left stick     TURN  Right stick\nTELEPORT  Aim and release the teleport ray\nREMOTE GRAB  Aim, hold grip, move and steer\nRELEASE  Let go of grip above a return area\nMENU  Left controller Menu button\nDesktop: WASD, right mouse to look; hold left mouse\nto move an object, wheel changes distance; Esc pauses.";
        public void OpenMenu()
        {
            if (IsLoading || !Camera.main) return;
            if (!menu)
            {
                var prefab = Resources.Load<GameObject>("TMUCCompleteGameMenu");
                if (!prefab) { Debug.LogError("[TMUC] Complete game menu prefab missing"); return; }
                menu = Instantiate(prefab).GetComponent<PoolEntryMenu>();
                menu.fullGameMenu = true;
            }
            menu.gameObject.SetActive(true); menu.panel.SetActive(true);
            var camera = Camera.main.transform;
            bool desktopView=camera.GetComponentInParent<DesktopRig>();
            Vector3 forward = desktopView ? camera.forward : Vector3.ProjectOnPlane(camera.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .1f) forward = Vector3.forward;
            float distance=desktopView ? .9f : 1.9f;
            if(Physics.SphereCast(camera.position,.12f,forward,out var obstruction,distance,~0,QueryTriggerInteraction.Ignore))distance=Mathf.Clamp(obstruction.distance-.10f,.35f,distance);
            var position = camera.position + forward * distance;
            menu.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward,desktopView?camera.up:Vector3.up));
            menu.transform.localScale=Vector3.one*(distance/1.9f);
            menu.panel.transform.Find("Panel back").localScale=new Vector3(1.3f,1.65f,.045f);
            menu.panel.transform.Find("Title").localPosition=new Vector3(0,.68f,-.005f);
            menu.panel.transform.Find("Header line").localPosition=new Vector3(0,.60f,.007f);
            menu.panel.transform.Find("Subtitle").localPosition=new Vector3(0,.54f,-.005f);
            help = false; SetPaused(true); RefreshMenu();
        }
        void RefreshMenu()
        {
            if (!menu) return;
            bool ending = currentScene.StartsWith("Ending_");
            // TEST MODE: a copy of the start button that starts a run with every door open
            var buttons = menu.GetComponentsInChildren<EntryInteractionButton>(true);
            if (!buttons.Any(x => x.action == 6))
            {
                var src = buttons.FirstOrDefault(x => x.action == 0);
                if (src) { var copy = Instantiate(src.gameObject, src.transform.parent); copy.name = "Button Test Mode"; copy.GetComponent<EntryInteractionButton>().action = 6; }
            }
            if (!buttons.Any(x => x.action == 7))
            {
                var src = buttons.FirstOrDefault(x => x.action == 0);
                if (src) { var copy = Instantiate(src.gameObject, src.transform.parent); copy.name = "Button Main Menu"; copy.GetComponent<EntryInteractionButton>().action = 7; }
            }
            foreach (var b in menu.GetComponentsInChildren<EntryInteractionButton>(true))
            {
                if (b.action == 7) { b.gameObject.SetActive(inRun || ending); b.label.text = "MAIN MENU"; }
                if (b.action == 6) { b.gameObject.SetActive(!inRun && !ending); b.label.text = "TEST MODE  (ALL DOORS OPEN)"; }
                if (b.action == 0) b.label.text = ending ? "NEW SHIFT" : inRun ? "RESUME" : "START NEW GAME";
                if (b.action == 2) b.label.text = WaterSound ? "WATER SOUND  ON" : "WATER SOUND  OFF";
                if (b.action == 3) b.gameObject.SetActive(!inRun && !ending && GameProgress.HasCheckpoint);
                if (b.action == 4) { b.gameObject.SetActive(inRun && !ending); b.label.text = "RESTART THIS ROOM"; }
                if (b.action == 1) b.label.text = help ? "SHOW OBJECTIVE" : "HOW TO PLAY";
            }
            int row=0;
            var shown = menu.GetComponentsInChildren<EntryInteractionButton>(true).Where(b => b.gameObject.activeSelf).OrderBy(b => b.action == 6 ? .5f : b.action == 7 ? 4.5f : b.action).ToList();
            float step = shown.Count > 5 ? .115f : .13f;
            foreach(var b in shown) b.transform.localPosition=new Vector3(0,.39f-row++*step,-.008f);
            menu.information.transform.localPosition=new Vector3(0,shown.Count > 5 ? -.52f : -.47f,-.008f);
            menu.information.rectTransform.sizeDelta=new Vector2(1.18f,.48f);
            menu.information.fontSize=.29f;
            if (menu.information) menu.information.text = help ? Controls : ObjectiveText(true);
            Physics.SyncTransforms();
        }
        public void Perform(int action)
        {
            if (IsLoading) return;
            switch (action)
            {
                case 0:
                    if (inRun && !currentScene.StartsWith("Ending_")) CloseMenu();
                    else { LevelFlowSettings.RuntimeTest = false; GameProgress.NewGame(); inRun = true; Load("Corridor_00_Intro"); }
                    break;
                case 7: inRun = false; LevelFlowSettings.RuntimeTest = false; Load("Corridor_00_Intro"); break;   // progress stays saved: CONTINUE SAVED GAME
                case 6: LevelFlowSettings.RuntimeTest = true; GameProgress.NewGame(); inRun = true; Load("Corridor_00_Intro"); break;
                case 1: help = !help; RefreshMenu(); break;
                case 2: WaterSound = !WaterSound; ApplySound(); RefreshMenu(); break;
                case 3: LevelFlowSettings.RuntimeTest = false; if (GameProgress.Continue()) { inRun = true; Load(GameProgress.Current.checkpoint); } break;
                case 4: Load(currentScene); break;
                case 5: Time.timeScale = 1; Application.Quit();
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#endif
                    break;
            }
        }
        void ApplySound()
        {
            foreach (var ambience in FindObjectsByType<GentleWaterAmbience>(FindObjectsSortMode.None))
                if (ambience.TryGetComponent<AudioSource>(out var source)) source.mute = !WaterSound;
        }
        void CloseMenu() { if (menu) menu.gameObject.SetActive(false); SetPaused(false); if (!hud) BuildHud(); }
        void SetPaused(bool pause)
        {
            if (Paused == pause) return;
            Paused = pause; Time.timeScale = pause ? 0 : 1;
            if (pause)
            {
                stopped.Clear();
                foreach (var b in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                    if (b.enabled && b.GetType().Name.EndsWith("Provider") && b.GetType().Namespace?.Contains("XR.Interaction.Toolkit.Locomotion") == true)
                    { stopped.Add(b); b.enabled = false; }
            }
            else { foreach (var b in stopped) if (b) b.enabled = true; stopped.Clear(); }
        }
        public void Load(string scene)
        {
            if (!GameProgress.IsGameScene(scene) || !Application.CanStreamedLevelBeLoaded(scene)) { Debug.LogError("[TMUC] Scene not available: " + scene); return; }
            if (!IsLoading) StartCoroutine(LoadScene(scene));
        }
        IEnumerator LoadScene(string scene)
        {
            IsLoading = true; SetPaused(false); AdditionalLevelRuntime.ClearPendingArrival();
            if (menu) menu.gameObject.SetActive(false);
            yield return AdditionalLevelRuntime.FlushPreload();   // a background-loading next room would block this load
            yield return SceneManager.LoadSceneAsync(scene); IsLoading = false;
        }
        void BuildHud()
        {
            if (!Camera.main || hud || currentScene.StartsWith("Ending_")) return;
            var go = new GameObject("Shift objective"); go.transform.SetParent(Camera.main.transform, false);
            go.transform.localPosition = new Vector3(0,-.5f,1.6f);
            hud = go.AddComponent<TextMeshPro>(); hud.font = TMP_Settings.defaultFontAsset;
            hud.fontSize = .27f; hud.alignment = TextAlignmentOptions.Center;
            hud.rectTransform.sizeDelta = new Vector2(1.9f,.42f); hud.richText = true; hud.color = new Color(.86f,1,.96f);
            hud.text = ObjectiveText(false);
            hudBg = TMUCUI.Card(go.transform, false);   // a soft translucent card behind the line
            FitHud();
        }
        Transform hudBg;
        void FitHud() { if (hud && hudBg) TMUCUI.FitCard(hudBg, 1, hud); }
    }
}
