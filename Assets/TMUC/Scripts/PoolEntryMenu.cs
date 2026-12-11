using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TMUC
{
    [DefaultExecutionOrder(-500)]
    public class PoolEntryMenu : MonoBehaviour
    {
        public GameObject panel;
        public TMP_Text information;
        public EntryInteractionButton soundButton;
        public Behaviour[] gatedGameplay;
        public AudioSource[] waterAmbience;
        public bool fullGameMenu;
        public bool Started { get; private set; }
        public bool SoundEnabled { get; private set; } = true;
        public bool InstructionsVisible { get; private set; }
        readonly List<Behaviour> resume = new List<Behaviour>();
        AudioSource feedback;
        AudioClip click;
        const string Hint = "Touch a button up close, or point and select from a distance.\nTry the goggles nearby and reach for the floating ball.";
        const string Instructions = "MOVE  Left stick    TURN  Right stick\nTELEPORT  Aim with the teleport ray, then release\nGRAB  Bring your hand close and squeeze the grip\nDISTANCE GRAB  Hold grip; aim and move to steer the ball\nMENU  Touch with a fingertip, or aim and press the trigger\nDesktop preview: WASD / hold right mouse to look / left click menu";

        void Awake()
        {
            if (gatedGameplay != null)
                foreach (var component in gatedGameplay)
                    if (component && component.enabled) { resume.Add(component); component.enabled=false; }
            if (information) information.text=Hint;
            feedback=gameObject.AddComponent<AudioSource>();
            feedback.playOnAwake=false;feedback.spatialBlend=1f;feedback.minDistance=.7f;feedback.maxDistance=5f;feedback.volume=.12f;
            // A short, quiet original confirmation tone; no external audio dependency.
            var samples=new float[2400];
            for(int i=0;i<samples.Length;i++) {float t=i/48000f;samples[i]=Mathf.Sin(2f*Mathf.PI*660f*t)*Mathf.Sin(Mathf.PI*i/samples.Length)*.35f;}
            click=AudioClip.Create("Entry confirmation",samples.Length,1,48000,false);click.SetData(samples,0);
        }
        void OnDestroy() { if(click) Destroy(click); }
        public void Perform(int action)
        {
            if(feedback && click) feedback.PlayOneShot(click);
            if(fullGameMenu && GameSession.Instance) { GameSession.Instance.Perform(action); return; }
            if(action==0)
            {
                Started=true;
                foreach(var component in resume) if(component) component.enabled=true;
                resume.Clear();
                if(panel) panel.SetActive(false);
            }
            else if(action==1)
            {
                InstructionsVisible=!InstructionsVisible;
                if(information) information.text=InstructionsVisible?Instructions:Hint;
            }
            else if(action==2)
            {
                SoundEnabled=!SoundEnabled;
                if(waterAmbience!=null) foreach(var source in waterAmbience) if(source) source.mute=!SoundEnabled;
                if(soundButton && soundButton.label) soundButton.label.text=SoundEnabled?"WATER SOUND  ON":"WATER SOUND  OFF";
            }
        }
        void Update()
        {
            // Mouse is a preview aid; headset interaction always goes through Meta ISDK.
            if(DesktopFallback.HeadsetTracked() || !panel || !panel.activeInHierarchy) return;
            var mouse=Mouse.current;
            if(mouse==null || !mouse.leftButton.wasPressedThisFrame || !Camera.main) return;
            // Menus are repositioned while timeScale is zero, so no physics tick updates their colliders.
            Physics.SyncTransforms();
            var ray=Camera.main.ScreenPointToRay(mouse.position.ReadValue());
            if(Physics.Raycast(ray,out var hit,6f,~0,QueryTriggerInteraction.Collide))
            {
                var button=hit.collider.GetComponentInParent<EntryInteractionButton>();
                if(button && button.menu==this) button.Activate();
            }
        }
    }
}
