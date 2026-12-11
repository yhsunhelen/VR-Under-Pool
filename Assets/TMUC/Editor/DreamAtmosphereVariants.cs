using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace TMUC
{
    /// <summary>
    /// DreamAtmosphere turns on emission for moss and lichen materials at runtime. Builds only contain the shader
    /// variants that some included material uses, so this keeps one small "variant holder" material per keyword
    /// combination (+ _EMISSION) in Resources. Without it the glow works in the Editor but may vanish in a build.
    /// Runs automatically after scripts compile when the holders are missing; also in the TMUC menu.
    /// </summary>
    [InitializeOnLoad]
    public static class DreamAtmosphereVariants
    {
        const string Folder = "Assets/TMUC/Resources/DreamGlowVariants";
        static readonly string[] Tokens = { "Moss", "Lichen", "GrowthCrust" };

        static DreamAtmosphereVariants()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || AssetDatabase.IsValidFolder(Folder)) return;
                Refresh();
            };
        }

        [MenuItem("TMUC/Dream Atmosphere/Refresh glow variants for builds")]
        public static void Refresh()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                Directory.CreateDirectory(Folder);
                AssetDatabase.Refresh();
            }
            foreach (var old in AssetDatabase.FindAssets("t:Material", new[] { Folder }))
                AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(old));

            var seen = new HashSet<string>();
            int made = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/TMUC" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.StartsWith(Folder)) continue;
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m || !m.shader || !Tokens.Any(t => m.name.Contains(t))) continue;
                if (m.shader.name != "Universal Render Pipeline/Lit" && m.shader.name != "Universal Render Pipeline/Simple Lit") continue;
                var keywords = m.shaderKeywords.Where(k => k != "_EMISSION").OrderBy(k => k).ToList();
                string key = m.shader.name + "|" + string.Join(",", keywords) + "|" + m.renderQueue;
                if (!seen.Add(key)) continue;
                var holder = new Material(m) { name = "DreamGlow_" + made };
                holder.EnableKeyword("_EMISSION");
                holder.SetColor("_EmissionColor", new Color(0.3f, 0.25f, 0.4f));
                AssetDatabase.CreateAsset(holder, Folder + "/DreamGlow_" + made + ".mat");
                made++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[TMUC] Dream glow variant holders: " + made);
        }
    }
}
