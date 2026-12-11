using UnityEditor;
using UnityEngine;

namespace TMUC
{
    /// <summary>
    /// FBX import for the Blender rooms in Assets/TMUC/Models: fixed import settings, and every object's
    /// tmuc_role custom property is stored on a TMUCRole component for the scene builder.
    /// </summary>
    public class RolePostprocessor : AssetPostprocessor
    {
        static bool Ours(string path) => path.Replace('\\', '/').StartsWith("Assets/TMUC/Models/");

        void OnPreprocessModel()
        {
            if (!Ours(assetPath)) return;
            var m = (ModelImporter)assetImporter;
            m.globalScale = 1f;
            m.useFileScale = true;
            m.importCameras = false;
            m.importLights = false;
            m.importAnimation = false;
            m.importBlendShapes = false;
            m.generateSecondaryUV = true;          // lightmap UVs for baking on Quest
            m.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            m.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        void OnPostprocessGameObjectWithUserProperties(GameObject go, string[] names, object[] values)
        {
            if (!Ours(assetPath)) return;
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i] != "tmuc_role") continue;
                var r = go.GetComponent<TMUCRole>() ?? go.AddComponent<TMUCRole>();
                r.role = values[i] as string;
            }
        }
    }
}
