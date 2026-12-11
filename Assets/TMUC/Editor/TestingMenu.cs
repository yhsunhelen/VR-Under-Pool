using UnityEditor;
using UnityEngine;

namespace TMUC
{
    /// <summary>
    /// Walkthrough mode: every exit door starts open so each room can be visited, while returning equipment
    /// still lights the task lamps and plays the PA chime. Turn it off before builds and the complete-game check.
    /// </summary>
    public static class TestingMenu
    {
        const string Item = "TMUC/Testing/Open all doors (walkthrough)";
        const string AssetPath = "Assets/TMUC/Resources/TMUCLevelFlow.asset";

        [MenuItem(Item)]
        static void Toggle()
        {
            var s = AssetDatabase.LoadAssetAtPath<LevelFlowSettings>(AssetPath);
            if (!s) { Debug.LogError("[TMUC] " + AssetPath + " missing"); return; }
            s.bypassTasks = !s.bypassTasks;
            EditorUtility.SetDirty(s);
            AssetDatabase.SaveAssets();
            Debug.Log("[TMUC] Walkthrough mode " + (s.bypassTasks ? "ON: all doors open, task lamps still work. Turn OFF before building." : "OFF: puzzle locks restored."));
        }

        [MenuItem(Item, true)]
        static bool ToggleValidate()
        {
            var s = AssetDatabase.LoadAssetAtPath<LevelFlowSettings>(AssetPath);
            Menu.SetChecked(Item, s && s.bypassTasks);
            return s;
        }
    }
}
