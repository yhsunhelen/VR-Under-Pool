using System.IO;
using System.Linq;
using UnityEditor;

namespace TMUC
{
    /// <summary>Packs each TMUC_Footage/&lt;slot&gt;/*.jpg sequence into one file (int32 length + bytes per frame) for transfer.</summary>
    [InitializeOnLoad]
    public static class FootagePack
    {
        static FootagePack() { EditorApplication.update += Tick; }
        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
            const string request = "TMUC_ColourChecks/pack.request";
            if (!File.Exists(request)) return;
            File.Delete(request);
            foreach (var dir in Directory.GetDirectories("TMUC_Footage").Concat(Directory.Exists("TMUC_Footage_Crowd") ? Directory.GetDirectories("TMUC_Footage_Crowd") : new string[0]))
            {
                using var w = new BinaryWriter(File.Create(dir + ".pack"));
                foreach (var f in Directory.GetFiles(dir, "*.jpg").OrderBy(x => x)) { var b = File.ReadAllBytes(f); w.Write(b.Length); w.Write(b); }
            }
            File.WriteAllText("TMUC_ColourChecks/pack.txt", "DONE");
        }
    }
}
