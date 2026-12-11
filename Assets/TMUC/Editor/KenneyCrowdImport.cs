using UnityEditor;

namespace TMUC
{
    /// <summary>Kenney "Blocky Characters" (CC0, kenney.nl): import as Legacy so the recruitment-tape crowd can play clips by name.</summary>
    public class KenneyCrowdImport : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.Contains("/ThirdParty/KenneyBlocky/")) return;
            var mi = (ModelImporter)assetImporter;
            mi.animationType = ModelImporterAnimationType.Legacy;
            mi.importAnimation = true;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
        }

        void OnPreprocessAnimation()
        {
            if (!assetPath.Contains("/ThirdParty/KenneyBlocky/")) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            foreach (var c in clips) c.wrapMode = UnityEngine.WrapMode.Loop;
            mi.clipAnimations = clips;
        }
    }
}
