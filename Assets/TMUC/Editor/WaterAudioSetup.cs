using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    [InitializeOnLoad]
    public static class WaterAudioSetup
    {
        const string Folder="TMUC_WaterAudioChecks";
        static WaterAudioSetup(){EditorApplication.update+=Tick;}
        static void Tick()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || SceneManager.GetActiveScene().isDirty || !File.Exists(Folder+"/setup.request"))return;
            try {File.Delete(Folder+"/setup.request");Apply();}
            catch(Exception e){File.WriteAllText(Folder+"/error.txt",e.ToString());Debug.LogException(e);}
        }
        [MenuItem("TMUC/Audio/Apply Selected Gentle Water")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            Directory.CreateDirectory(Folder);
            var original=SceneManager.GetActiveScene().path;
            File.WriteAllText(Folder+"/setup.txt","Selected Pixabay water 29278 (walking) and 54836 (ambience).\n");
            foreach(var path in new[]{"Assets/TMUC/Resources/TMUCPlayerWater/Wade_Loop.wav","Assets/TMUC/Resources/TMUCPlayerWater/Walk_Shallow.wav","Assets/TMUC/Resources/TMUCPlayerWater/Walk_Deep.wav","Assets/TMUC/Resources/TMUCPlayerWater/Water_Enter_Soft.wav","Assets/TMUC/Audio/A_PoolAmbience_Loop.wav"})
            {
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
                var importer=(AudioImporter)AssetImporter.GetAtPath(path);
                importer.forceToMono=false; // File has already been mixed to mono at the intended level.
                var settings=importer.defaultSampleSettings;settings.loadType=AudioClipLoadType.DecompressOnLoad;settings.compressionFormat=AudioCompressionFormat.PCM;importer.defaultSampleSettings=settings;
                importer.SaveAndReimport();
                var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if(!clip || clip.length<=0)throw new Exception("Failed audio import: "+path);
                File.AppendAllText(Folder+"/setup.txt",Path.GetFileName(path)+": "+clip.length.ToString("F2")+" seconds, "+clip.channels+" channel(s)\n");
            }
            try
            {
                foreach(var name in new[]{"PoolHall_L1","PoolHall_Assignment3"})
                {
                    string path="Assets/TMUC/Scenes/"+name+".unity";
                    var scene=EditorSceneManager.OpenScene(path);
                    int count=0;
                    foreach(var a in UnityEngine.Object.FindObjectsByType<AudioSource>())
                    {
                        if(!a.clip || a.clip.name!="A_PoolAmbience_Loop")continue;
                        var soft=a.GetComponent<GentleWaterAmbience>();if(!soft)soft=a.gameObject.AddComponent<GentleWaterAmbience>();
                        soft.surfaceVolume=.18f;a.volume=.18f;a.loop=true;a.playOnAwake=true;a.dopplerLevel=0f;
                        a.GetComponent<AudioLowPassFilter>().cutoffFrequency=6000;
                        EditorUtility.SetDirty(a);EditorUtility.SetDirty(soft);count++;
                    }
                    if(count==0)throw new Exception("No pool ambience in "+name);
                    EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
                    File.AppendAllText(Folder+"/setup.txt",name+": "+count+" gentle spatial ambience source(s), volume 0.18, underwater filter enabled\n");
                }
                AssetDatabase.SaveAssets();
            }
            finally{if(!string.IsNullOrEmpty(original))EditorSceneManager.OpenScene(original);}
            Debug.Log("[TMUC Water Audio] Selected water audio imported and scenes saved.");
        }
    }
}
