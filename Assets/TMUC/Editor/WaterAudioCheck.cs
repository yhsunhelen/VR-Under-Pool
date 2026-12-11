using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TMUC
{
    [InitializeOnLoad]
    public static class WaterAudioCheck
    {
        const string Folder="TMUC_WaterAudioChecks",Flag="TMUC.WaterAudioCheck";
        static int phase;
        static double ready,previous,deadline;
        static Camera camera;
        static WaterRipples water;
        static AudioSource movement;
        static AudioLowPassFilter filter;
        static GentleWaterAmbience ambience;
        static float depth,shallowVolume,shallowCutoff,deepVolume;
        static bool moving;
        static WaterAudioCheck(){EditorApplication.update+=Tick;}
        static void Tick()
        {
            if(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && File.Exists(Folder+"/test.request"))
            {
                File.Delete(Folder+"/test.request");
                if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
                EditorSceneManager.OpenScene("Assets/TMUC/Scenes/PoolHall_Assignment3.unity");
                File.WriteAllText(Folder+"/playcheck.txt","Play-mode audio mix test. Simulated camera depth/movement, not a headphone listening test.\n");
                SessionState.SetBool(Flag,true);phase=0;EditorApplication.isPlaying=true;return;
            }
            if(!SessionState.GetBool(Flag,false) || !EditorApplication.isPlaying || EditorApplication.isCompiling)return;
            try
            {
                double now=EditorApplication.timeSinceStartup;
                if(phase==0){ready=now+3;deadline=now+50;phase=1;return;}
                if(now>deadline)throw new Exception("Audio test timeout");
                if(camera)
                {
                    float dt=Mathf.Clamp((float)(now-previous),0,.1f);var p=camera.transform.position;
                    p.y=water.water.max.y-depth+1.6f;if(moving)p.z-=dt;
                    camera.transform.position=p;previous=now;
                }
                if(now<ready)return;
                switch(phase)
                {
                    case 1:
                        if(DesktopFallback.HeadsetTracked())throw new Exception("Quest is tracked; manual listening test required.");
                        camera=Camera.main;water=UnityEngine.Object.FindAnyObjectByType<WaterRipples>();
                        var desktop=camera.GetComponentInParent<DesktopRig>();if(!desktop)throw new Exception("Desktop test camera not available");desktop.enabled=false;
                        desktop.GetComponent<CharacterController>().enabled=false;
                        movement=UnityEngine.Object.FindObjectsByType<AudioSource>().First(a=>a.name=="Player Water Movement");
                        filter=movement.GetComponent<AudioLowPassFilter>();ambience=UnityEngine.Object.FindAnyObjectByType<GentleWaterAmbience>();
                        if(!ambience || !movement.clip || movement.clip.length<20)throw new Exception("New water clips/configuration are missing");
                        camera.transform.position=new Vector3(water.water.center.x,water.water.max.y+1.4f,water.water.max.z-2);
                        depth=.2f;moving=true;previous=now;Next(2,2.5);break;
                    case 2:
                        shallowVolume=movement.volume;shallowCutoff=filter.cutoffFrequency;
                        if(shallowVolume<=.01f || !movement.isPlaying)throw new Exception("Shallow movement audio silent");
                        Log("Shallow walking",movement,filter);depth=1f;Next(3,2.5);break;
                    case 3:
                        deepVolume=movement.volume;
                        if(deepVolume<=shallowVolume || filter.cutoffFrequency>=shallowCutoff || movement.pitch>=.98f)throw new Exception("Depth mix did not become fuller/lower");
                        Log("Deep walking",movement,filter);moving=false;Next(4,3);break;
                    case 4:
                        Log("Standing still",movement,filter);
                        if(movement.volume>.003f)throw new Exception("Wading sound did not fade out when stopped");
                        depth=2f;Next(5,2.5);break;
                    case 5:
                        Log("Head underwater",movement,filter);
                        if(filter.cutoffFrequency>1100 || ambience.GetComponent<AudioLowPassFilter>().cutoffFrequency>1250)throw new Exception("Underwater muffling failed");
                        depth=0;camera.transform.position=new Vector3(water.water.max.x+2,1.6f,water.water.center.z);Next(6,2.5);break;
                    case 6:
                        if(movement.volume>.003f || ambience.GetComponent<AudioLowPassFilter>().cutoffFrequency<5500)throw new Exception("Dry transition failed");
                        Finish("PASS: shallow/deep movement levels, pitch/filter depth response, stop fade, underwater ambience, dry recovery.");break;
                }
            }
            catch(Exception e){Finish("FAIL: "+e);}
        }
        static void Next(int next,double seconds){phase=next;ready=EditorApplication.timeSinceStartup+seconds;}
        static void Log(string state,AudioSource source,AudioLowPassFilter lowpass){File.AppendAllText(Folder+"/playcheck.txt",state+": volume="+source.volume.ToString("F4")+", pitch="+source.pitch.ToString("F3")+", lowpass="+lowpass.cutoffFrequency.ToString("F0")+" Hz\n");}
        static void Finish(string s){File.AppendAllText(Folder+"/playcheck.txt",s+"\n");SessionState.SetBool(Flag,false);EditorApplication.isPlaying=false;camera=null;Debug.Log("[TMUC Water Audio] "+s);}
    }
}
