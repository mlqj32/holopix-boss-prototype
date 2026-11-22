using UnityEngine;

namespace FrostForge
{
    public class BackgroundMusic : MonoBehaviour
    {
        public AudioSource Source {get;private set;}
        public int Recoveries {get;private set;}
        GameFlow owner;
        float nextRecovery;
        void Awake()
        {
            // Keep music separate from the combat one-shot source and cinematic voice.
            owner=GetComponent<GameFlow>();
            var host=new GameObject("BGM • looping music");host.transform.SetParent(transform,false);
            Source=host.AddComponent<AudioSource>();Source.playOnAwake=false;Source.loop=true;Source.spatialBlend=0;Source.ignoreListenerPause=true;
            // Music must retain a real voice when many impact one-shots overlap.
            Source.priority=16;
            if(owner && owner.assets && owner.assets.backgroundMusic)
            {Source.clip=owner.assets.backgroundMusic;Source.volume=owner.assets.musicVolume;Source.Play();}
        }
        void Update()
        {
            if(!owner || !owner.assets || !Source)return;
            var clip=owner.assets.backgroundMusic;
            if(Source.clip!=clip){Source.Stop();Source.clip=clip;nextRecovery=0;}
            Source.loop=true;
            // Streaming/device interruptions must not leave a whole playthrough
            // silent. Normal loop wraps keep their playhead and are never restarted.
            if(clip && !Source.isPlaying && Time.unscaledTime>=nextRecovery)
            {
                nextRecovery=Time.unscaledTime+1;
                if(clip.loadState!=AudioDataLoadState.Failed){Source.Play();Recoveries++;}
            }
            float duck=owner.Cinematic?.22f:owner.Paused?.5f:1;
            Source.volume=Mathf.MoveTowards(Source.volume,owner.assets.musicVolume*duck,Time.unscaledDeltaTime*1.6f);
        }
    }
}
