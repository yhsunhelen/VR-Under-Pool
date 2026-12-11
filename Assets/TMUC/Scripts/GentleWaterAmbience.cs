using UnityEngine;

namespace TMUC
{
    [RequireComponent(typeof(AudioSource), typeof(AudioLowPassFilter))]
    public class GentleWaterAmbience : MonoBehaviour
    {
        [Range(0f, 1f)] public float surfaceVolume = .18f;
        AudioSource source;
        AudioLowPassFilter filter;
        WaterRipples water;
        void Awake()
        {
            source=GetComponent<AudioSource>();filter=GetComponent<AudioLowPassFilter>();
            source.volume=0f;filter.cutoffFrequency=6000f;
        }
        void Update()
        {
            if(!water)water=FindFirstObjectByType<WaterRipples>();
            var head=Camera.main;
            bool underwater=false;
            if(water && head)
            {
                var b=water.water;var p=head.transform.position;
                underwater=p.x>=b.min.x && p.x<=b.max.x && p.z>=b.min.z && p.z<=b.max.z && p.y<b.max.y;
            }
            float t=1f-Mathf.Exp(-Time.deltaTime/.55f);
            source.volume=Mathf.Lerp(source.volume,surfaceVolume*(underwater?.55f:1f),t);
            filter.cutoffFrequency=Mathf.Lerp(filter.cutoffFrequency,underwater?950f:6000f,t);
        }
    }
}
