using System.Collections.Generic;
using UnityEngine;

namespace PressurePump.Player
{
    internal static class PlayerFoley
    {
        private const int SampleRate=22050;
        private static readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>();

        internal static AudioClip Get(string action)
        {
            if(clips.TryGetValue(action,out var clip) && clip!=null) return clip;
            bool water=action.StartsWith("water_",System.StringComparison.Ordinal);
            bool hard=action is "strike" or "throw";
            var (duration, frequency, decay)=action switch
            {
                "water_land" => (.34f,62f,14f),
                "water_run" or "water_jump" => (.25f,95f,19f),
                "water_walk" or "water_crawl" => (.22f,82f,23f),
                "strike" => (.24f,224f,24f),
                "throw" => (.27f,144f,20f),
                "drop" or "jump_land" or "down" => (.18f,72f,28f),
                "flashlight" or "phone" => (.07f,740f,60f),
                "run" => (.15f,105f,32f),
                _ => (.13f,85f,36f)
            };
            var samples=new float[Mathf.RoundToInt(SampleRate*duration)];
            var random=new System.Random(441);
            float smooth=0f;
            for(int i=0;i<samples.Length;i++)
            {
                float time=i/(float)SampleRate;
                float noise=(float)random.NextDouble()*2f-1f;
                smooth=Mathf.Lerp(smooth,noise,water?.22f:.09f);
                float envelope=Mathf.Min(1f,time/.004f)*Mathf.Exp(-time*decay)*(1f-time/duration);
                float tone=Mathf.Sin(time*frequency*2f*Mathf.PI)*Mathf.Exp(-time*21f);
                float texture=water?smooth+.32f*noise:.52f*smooth+(hard?.36f:.10f)*noise;
                samples[i]=(texture+.30f*tone)*envelope;
            }
            clip=AudioClip.Create("Player · "+action,samples.Length,1,SampleRate,false);
            clip.hideFlags=HideFlags.HideAndDontSave;
            clip.SetData(samples,0);
            clips[action]=clip;
            return clip;
        }
    }
}
