using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.XR.CoreUtils;

namespace TMUC
{
    public class AdditionalLevelRuntime : MonoBehaviour
    {
        public string nextScene;
        public Bounds exitZone;
        public bool hasExit, chooseEnding;
        public ShiftTasks tasks;
        public Vector3 spawn;
        public DoorSwing corridorDoor;
        public bool memoryWater;
        public Bounds memoryBounds;
        public float memorySurface;

        // Render/collision-only geometry from the real next scene, aligned at the doorway.
        public Transform nextPreview, alternatePreview;
        public Vector3 threshold, exitForward = Vector3.back;
        public bool connectedDoorway;
        static bool pendingArrival;
        static string pendingScene;
        static Vector3 arrivalHead, arrivalForward;
        static float arrivalFeetY;
        bool loading;
        float readyAt;
        AudioLowPassFilter[] filters;
        float[] originalCutoffs;

        public static int ReturnedLostItems => GameProgress.RecoveredCount;
        public bool IsLoading => loading;
        // the ending is the player's choice at the last door: goggles off (leave the memory) or on (stay in it)
        public string Destination => chooseEnding ? (GogglesWorld.Worn ? "Ending_Bloom" : "Ending_Closed") : nextScene;
        public bool ExitUnlocked => LevelFlowSettings.Testing || !tasks || tasks.IsComplete;
        public static void ClearPendingArrival() { pendingArrival=false; pendingScene=null; }

        // The next room starts loading in the background as soon as this room's exit unlocks, so walking through the door
        // only has to switch scenes. Unity holds every later scene load behind a waiting one, so anything else that loads a
        // scene (menu, restart) must call FlushPreload first.
        static AsyncOperation preload; static string preloadScene;
        public static bool Preloading => preload != null && !preload.isDone;
        public static IEnumerator FlushPreload()
        {
            if (preload != null && !preload.isDone) { Application.backgroundLoadingPriority = ThreadPriority.High; preload.allowSceneActivation = true; yield return preload; }
            preload = null; preloadScene = null;
        }
        void StartPreload()
        {
            string destination = Destination;
            if (chooseEnding || preload != null || !Application.CanStreamedLevelBeLoaded(destination)) return;   // the ending is decided at the door
            if (!GameSession.Instance || !GameSession.Instance.InRun || GameSession.Instance.IsLoading) return;
            Application.backgroundLoadingPriority = ThreadPriority.Low;   // keep the headset smooth while it streams in
            preloadScene = destination;
            preload = SceneManager.LoadSceneAsync(destination);
            preload.allowSceneActivation = false;
            Debug.Log("[TMUC FLOW] Preloading " + destination + " while the player walks to the exit");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession() { pendingArrival = false; preload = null; preloadScene = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (preload != null && scene.name == preloadScene) { preload = null; preloadScene = null; Application.backgroundLoadingPriority = ThreadPriority.Normal; }
            if (pendingArrival && scene.name == pendingScene)
            {
                var rig = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<XROrigin>(true)).FirstOrDefault();
                if (rig && rig.Camera)
                {
                    var cc = rig.GetComponent<CharacterController>();
                    bool enabledBefore = cc && cc.enabled;
                    if (cc) cc.enabled = false;
                    rig.MatchOriginUpCameraForward(Vector3.up, arrivalForward);
                    var inputMode=rig.GetComponent<GameInputMode>();if(inputMode)inputMode.DesktopRotation=Quaternion.LookRotation(arrivalForward);
                    rig.MoveCameraToWorldLocation(new Vector3(arrivalHead.x, rig.Camera.transform.position.y, arrivalHead.z));
                    var originPosition = rig.transform.position;
                    originPosition.y = arrivalFeetY;
                    rig.transform.position = originPosition;
                    if (cc) cc.enabled = enabledBefore;
                }
                pendingArrival = false;
            }
            // Compatibility for an old L1 that has not yet received the doorway patch.
            if (scene.name != "PoolHall_L1" || FindAnyObjectByType<AdditionalLevelRuntime>()) return;
            var role = FindObjectsByType<TMUCRole>().FirstOrDefault(x => x.role == "trigger_exit");
            if (!role || !role.TryGetComponent<Collider>(out var c)) return;
            var runtime = new GameObject("Level Exit").AddComponent<AdditionalLevelRuntime>();
            runtime.tasks = FindAnyObjectByType<ShiftTasks>();
            runtime.exitZone = c.bounds;
            runtime.exitZone.Expand(new Vector3(0.2f, 3f, 0.2f));
            runtime.hasExit = true;
            runtime.nextScene = "Corridor_01_Clean";
        }

        IEnumerator Start()
        {
            readyAt = Time.time + 0.5f;
            SelectPreview();
            yield return null;
            if (corridorDoor) corridorDoor.Open();
            if (LevelFlowSettings.Testing && tasks && tasks.door) tasks.door.Open();
            if (memoryWater)
            {
                filters = FindObjectsByType<AudioSource>().Select(a =>
                {
                    var filter = a.GetComponent<AudioLowPassFilter>();
                    return filter ? filter : a.gameObject.AddComponent<AudioLowPassFilter>();
                }).Where(f => f).ToArray();
                originalCutoffs = filters.Select(f => f.cutoffFrequency).ToArray();
            }
        }

        Transform SelectPreview()
        {
            bool alternate = chooseEnding && Destination == "Ending_Bloom";
            if (nextPreview) nextPreview.gameObject.SetActive(!alternate);
            if (alternatePreview) alternatePreview.gameObject.SetActive(alternate);
            return alternate ? alternatePreview : nextPreview;
        }

        void Update()
        {
            if(GameSession.Paused) return;
            var camera = Camera.main;
            if (!camera) return;
            if (memoryWater && filters != null)
            {
                var p = camera.transform.position;
                bool submerged = p.y < memorySurface && p.x >= memoryBounds.min.x && p.x <= memoryBounds.max.x && p.z >= memoryBounds.min.z && p.z <= memoryBounds.max.z;
                for (int i=0; i<filters.Length; i++) if(filters[i]) filters[i].cutoffFrequency = Mathf.Lerp(filters[i].cutoffFrequency, submerged ? 850f : originalCutoffs[i], Time.deltaTime * 5f);
            }
            if (chooseEnding && !loading) SelectPreview();   // the doorway shows the ending the goggles choose
            if (!hasExit || loading || Time.time < readyAt || !ExitUnlocked) return;
            if (preload == null && Time.time > readyAt + 1.5f) StartPreload();
            bool inside = exitZone.Contains(camera.transform.position);
            if (connectedDoorway)
            {
                Vector3 delta = camera.transform.position - threshold;
                float beyond = Vector3.Dot(delta, exitForward);
                float lateral = Mathf.Abs(Vector3.Dot(delta, Vector3.Cross(Vector3.up, exitForward)));
                inside = beyond >= 0.32f && beyond < 2f && lateral < 0.65f && delta.y > -0.2f && delta.y < 3f;
            }
            if (inside) StartCoroutine(Advance());
        }

        IEnumerator Advance()
        {
            loading = true;
            string destination = Destination;
            if (!Application.CanStreamedLevelBeLoaded(destination))
            {
                Debug.LogError("[TMUC] Scene missing from build settings: " + destination);
                loading = false;
                yield break;
            }
            Transform preview = SelectPreview();
            if (connectedDoorway && preview && Camera.main)
            {
                pendingScene = destination;
                arrivalHead = preview.InverseTransformPoint(Camera.main.transform.position);
                var desktop = Camera.main.GetComponentInParent<DesktopRig>();
                var xr = Camera.main.GetComponentInParent<XROrigin>();
                arrivalFeetY = desktop ? desktop.transform.position.y : xr ? xr.transform.position.y : 0f;
                arrivalForward = preview.InverseTransformDirection(Camera.main.transform.forward);
                arrivalForward.y = 0;
                arrivalForward.Normalize();
                pendingArrival = true;
            }
            if (tasks) GameProgress.RecordRoom(gameObject.scene.name,tasks.gogglesFound);
            Debug.Log("[TMUC FLOW] " + gameObject.scene.name + " -> " + destination + (LevelFlowSettings.Testing ? " (connectivity test)" : " (puzzle)"));
            if (preload != null && preloadScene == destination)
            {
                Application.backgroundLoadingPriority = ThreadPriority.High;
                var op = preload; op.allowSceneActivation = true; yield return op;
            }
            else
            {
                yield return FlushPreload();
                yield return SceneManager.LoadSceneAsync(destination);
            }
        }
    }
}
