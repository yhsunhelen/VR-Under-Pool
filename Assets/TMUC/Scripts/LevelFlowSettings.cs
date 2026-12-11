using UnityEngine;

namespace TMUC
{
    public class LevelFlowSettings : ScriptableObject
    {
        [Tooltip("Connectivity testing only. Disable to restore all puzzle requirements.")]
        public bool bypassTasks;
        static LevelFlowSettings cached;
        /// <summary>Set by TEST MODE on the title menu: this run has every door open. START NEW GAME clears it.</summary>
        public static bool RuntimeTest;
        public static bool Testing
        {
            get
            {
                if (!cached) cached = Resources.Load<LevelFlowSettings>("TMUCLevelFlow");
                return RuntimeTest || (cached && cached.bypassTasks);
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() { cached = null; RuntimeTest = false; }
    }
}
