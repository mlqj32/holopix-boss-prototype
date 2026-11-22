using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FrostForge
{
    public class MusicVerification : MonoBehaviour
    {
        [Serializable] class Report
        {
            public bool passed;public List<string> checks=new();public List<string> failures=new();
            public float clipSeconds,sourceOutputPeak;public List<float> loopPlayheads=new();
        }
        readonly Report report=new();string folder;float deadline;bool done;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-musicTest")<0)return;
            var go=new GameObject("Opt-in music lifecycle verification",typeof(MusicVerification));DontDestroyOnLoad(go);
        }
        void Check(bool ok,string label){(ok?report.checks:report.failures).Add(label);Debug.Log((ok?"PASS: ":"FAIL: ")+label);}
        void Update(){if(!done && deadline>0 && Time.realtimeSinceStartup>deadline){Check(false,"Music verification watchdog");Finish();}}
        void Finish()
        {
            done=true;report.passed=report.failures.Count==0;
            File.WriteAllText(Path.Combine(folder,"music-playtest.json"),JsonUtility.ToJson(report,true));
            Debug.Log(report.passed?"FROSTFORGE_MUSIC_PASS":"FROSTFORGE_MUSIC_FAILED");Application.Quit(report.passed?0:1);
        }
        void QuietArena(GameFlow flow)
        {
            flow.enabled=false;flow.boss.enabled=false;
            foreach(var enemy in FindObjectsByType<SentryEnemy>(FindObjectsSortMode.None))Destroy(enemy.gameObject);
        }
        IEnumerator VerifyDecodedOutput(AudioSource source)
        {
            // The global silent-test switch zeroes downstream output queries.
            // Measure the real source DSP before a test-only filter zeros its
            // samples. This permits actual decoding without audible hardware output.
            foreach(var other in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))if(other!=source)other.mute=true;
            var tap=source.gameObject.AddComponent<MusicOutputProbe>();
            float volume=AudioListener.volume;
            try
            {
                source.time=20;AudioListener.volume=1;
                yield return new WaitForSecondsRealtime(1.2f);
                report.sourceOutputPeak=tap.Peak;
                Check(tap.Blocks>0,"Native music DSP processes sample blocks through the silent output probe");
            }
            finally{AudioListener.volume=volume;Destroy(tap);}
        }
        IEnumerator TestWrap(BackgroundMusic music,string stage)
        {
            var source=music.Source;int recoveries=music.Recoveries;
            source.time=Mathf.Max(0,source.clip.length-.65f);yield return null;
            float previous=source.time;bool wrapped=false,stopped=false;
            float until=Time.realtimeSinceStartup+1.5f;
            while(Time.realtimeSinceStartup<until)
            {
                yield return null;float now=source.time;
                if(previous>source.clip.length-1 && now<1)wrapped=true;
                stopped|=!source.isPlaying;previous=now;
            }
            report.loopPlayheads.Add(source.time);
            Check(wrapped && !stopped && source.time>.1f && music.Recoveries==recoveries,stage+": actual streaming clip crosses its end and keeps playing from the beginning without a watchdog restart");
        }
        IEnumerator Start()
        {
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,Application.isEditor?"../Captures/MusicReview":"../../../Captures/MusicReview"));Directory.CreateDirectory(folder);
            deadline=Time.realtimeSinceStartup+50;CombatInput.simulated=true;yield return new WaitForSecondsRealtime(.6f);
            var flow=GameFlow.I;QuietArena(flow);var music=flow.GetComponent<BackgroundMusic>();
            Check(music && music.Source && music.Source.isPlaying && music.Source.loop && music.Source.clip==flow.assets.backgroundMusic,"Opening has one live looping source for the configured BGM");
            if(!music || !music.Source || !music.Source.clip){Finish();yield break;}
            var source=music.Source;report.clipSeconds=source.clip.length;
            Check(source.clip.loadType==AudioClipLoadType.Streaming && source.priority<=16 && source.ignoreListenerPause,"Streaming music has protected voice priority and is independent of world-audio pause");
            Check(FindObjectsByType<BackgroundMusic>(FindObjectsSortMode.None).Length==1,"Only one BGM owner exists");
            source.time=20;yield return new WaitForSecondsRealtime(.3f);float position=source.time;
            yield return new WaitForSecondsRealtime(.3f);
            Check(source.isPlaying && source.time>position+.15f,"Playback advances normally without restarting every update");
            yield return TestWrap(music,"Before death");
            flow.AdvanceDialogue();flow.AdvanceDialogue();
            flow.SetPause(true);position=source.time;yield return new WaitForSecondsRealtime(.35f);
            Check(source.isPlaying && source.time>position+.15f && source.volume>0,"Menu pause leaves music playing at reduced nonzero volume");flow.SetPause(false);
            yield return new WaitForSecondsRealtime(.3f);
            var ultimate=flow.player.GetComponent<PlayerUltimate>();
            Check(ultimate.TryActivate(),"Actual ultimate starts for audio-duck regression");
            yield return new WaitForSecondsRealtime(.45f);position=source.time;
            Check(flow.Cinematic && AudioListener.pause && source.isPlaying && source.volume>0 && source.volume<flow.assets.musicVolume*.4f,"Ultimate pauses world sound while BGM keeps playing quietly");
            yield return new WaitForSecondsRealtime(.3f);Check(source.time>position+.15f,"Music playhead advances during the protected cinematic");
            while(ultimate.Active)yield return null;
            yield return new WaitForSecondsRealtime(.4f);
            Check(!AudioListener.pause && source.isPlaying && Mathf.Abs(source.volume-flow.assets.musicVolume)<.01f,"Ultimate completion restores full music volume and world audio");
            source.Stop();yield return new WaitForSecondsRealtime(1.1f);
            Check(source.isPlaying && music.Recoveries>0,"Unexpected stopped playback automatically recovers");
            for(int attempt=0;attempt<2;attempt++)
            {
                if(flow.Dialogue){flow.AdvanceDialogue();flow.AdvanceDialogue();}
                flow.player.Receive(new Hit(9999,flow.player.Center));yield return new WaitForSecondsRealtime(.3f);
                Check(flow.Lost && flow.player.Dead && source.isPlaying && source.volume>0,"Death "+(attempt+1)+": music remains live on the defeat screen");
                position=source.time;yield return new WaitForSecondsRealtime(.3f);
                Check(source.time>position+.15f,"Death "+(attempt+1)+": music playhead continues advancing");
                var previousFlow=flow;flow.Retry();
                while(!GameFlow.I || GameFlow.I==previousFlow)yield return null;
                flow=GameFlow.I;QuietArena(flow);yield return new WaitForSecondsRealtime(.6f);CombatInput.simulated=true;
                music=flow.GetComponent<BackgroundMusic>();
                Check(music && music.Source && music.Source.isPlaying && music.Source.loop,"Retry "+(attempt+1)+": new scene automatically creates and starts its own looping BGM");
                if(!music || !music.Source){Finish();yield break;}
                source=music.Source;
                Check(FindObjectsByType<BackgroundMusic>(FindObjectsSortMode.None).Length==1 && !AudioListener.pause && source.volume>0,"Retry "+(attempt+1)+": no duplicate music or stale mute/pause");
                yield return TestWrap(music,"After retry "+(attempt+1));
            }
            yield return VerifyDecodedOutput(source);
            Check(report.sourceOutputPeak>.0001f,"Isolated BGM produces nonzero decoded samples before the test probe silences hardware output");
            Finish();
        }
    }
}
