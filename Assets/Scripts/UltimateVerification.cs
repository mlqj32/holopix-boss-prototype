using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FrostForge
{
    public class UltimateVerification : MonoBehaviour
    {
        [Serializable] class Report {public bool passed;public List<string> checks=new List<string>();public List<string> failures=new List<string>();}
        static bool started;
        readonly Report report=new Report();string output;bool running;float deadline;
        void Start()
        {
            if(started || Array.IndexOf(Environment.GetCommandLineArgs(),"-ultimateTest")<0)return;
            started=true;running=true;deadline=Time.realtimeSinceStartup+120;
            output=Path.GetFullPath(Path.Combine(Application.dataPath,Application.isEditor?"../Captures":"../../../Captures"));Directory.CreateDirectory(output);
            DontDestroyOnLoad(gameObject);StartCoroutine(Run());
        }
        void Check(bool ok,string name){(ok?report.checks:report.failures).Add(name);Debug.Log((ok?"PASS: ":"FAIL: ")+name);}
        void Update(){if(running && Time.realtimeSinceStartup>deadline){Check(false,"Ultimate regression watchdog");Finish();}}
        void Finish(){running=false;report.passed=report.failures.Count==0;File.WriteAllText(Path.Combine(output,"ultimate-playtest.json"),JsonUtility.ToJson(report,true));Debug.Log(report.passed?"FROSTFORGE_ULTIMATE_PASS":"FROSTFORGE_ULTIMATE_FAILED");Application.Quit(report.passed?0:1);}
        IEnumerator Reload()
        {var op=SceneManager.LoadSceneAsync(SceneManager.GetActiveScene().buildIndex);while(!op.isDone)yield return null;yield return null;}
        void AdvanceIntro(){GameFlow.I.AdvanceDialogue();GameFlow.I.AdvanceDialogue();}
        IEnumerator Run()
        {
            CombatInput.simulated=true;UnityEngine.Random.InitState(207);yield return null;AdvanceIntro();
            var f=GameFlow.I;var p=f.player;var b=f.boss;var ultimate=p.GetComponent<PlayerUltimate>();
            p.transform.position=new Vector2(5,-.99f);p.GetComponent<Rigidbody2D>().linearVelocity=Vector2.zero;f.StartBattle();
            yield return new WaitForSeconds(.2f);
            float warmDeadline=Time.realtimeSinceStartup+5;
            while(!ultimate.Prewarmed && Time.realtimeSinceStartup<warmDeadline)yield return null;
            Check(ultimate.Prewarmed && ultimate.settings.openingFrame,"Full cinematic frames and opening pose are ready before Q is pressed");
            Check(ultimate && ultimate.Ready,"First ultimate is ready for demonstration");
            var bolt=Projectile.Spawn(p.Center,Vector2.right*5,Faction.Hostile,30,10,Color.cyan);
            var hazard=ArenaHazard.Spawn(p.Center.x,.4f,25);
            float playerHealth=p.Health,bossHealth=b.Health,clock=Time.time;Vector3 bossPos=b.transform.position,playerPos=p.transform.position,boltPos=bolt.transform.position,cameraPos=Camera.main.transform.position;
            int skills=b.SkillsUsed;
            CombatFeedback.I.HitStop(.15f);
            Check(ultimate.TryActivate(),"Q-path starts the cut-in and consumes the ready charge");
            Check(f.Cinematic && Time.timeScale==0 && AudioListener.pause,"Cut-in freezes combat and pauses world audio immediately");
            Check(!p.Receive(new Hit(50,p.Center)) && !b.Receive(new Hit(50,p.Center)),"Both factions reject damage during the cut-in");
            Check(!ultimate.TryActivate() && ultimate.Charge==0,"Repeated input cannot start overlapping cut-ins");
            float until=Time.realtimeSinceStartup+12;
            while(ultimate.FramesPresented<3 && f.Cinematic && Time.realtimeSinceStartup<until)yield return null;
            int frames=ultimate.FramesPresented;double videoTime=ultimate.VideoTime;
            Debug.Log($"ULTIMATE_TIMING first sample: frames={frames}, video={videoTime:F3}, real={Time.realtimeSinceStartup:F3}, cinematic={f.Cinematic}");
            Check(frames>=3 && ultimate.VideoTexture,"Cinematic presents changing frames while world time is zero");
            Check(ultimate.LastFirstFrameLatency>=0 && ultimate.LastFirstFrameLatency<.3f,"Prepared video responds within 300ms and has an immediate cached opening pose");
            Check(Mathf.Abs((float)ultimate.settings.video.length-3.3f)<.1f && ultimate.AppliedPlaybackSpeed==1 && ultimate.VoicePlays==1 && ultimate.VoicePlaying,"Full video has baked approximately 2x playback and supplied natural-speed voice");
            if(ultimate.VideoTexture is RenderTexture rt)
            {
                var old=RenderTexture.active;RenderTexture.active=rt;var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(output,"UltimateNativeFrame.png"),image.EncodeToPNG());Destroy(image);RenderTexture.active=old;
            }
            yield return new WaitForSecondsRealtime(.7f);
            Debug.Log($"ULTIMATE_TIMING second sample: frames={ultimate.FramesPresented}, video={ultimate.VideoTime:F3}, real={Time.realtimeSinceStartup:F3}, cinematic={f.Cinematic}, scale={Time.timeScale}, elapsed={Time.time-clock:F3}");
            Check(f.Cinematic && Time.timeScale==0 && Mathf.Abs(Time.time-clock)<.02f,"Hit-stop completion cannot accidentally unpause the cut-in");
            Check(ultimate.FramesPresented>frames && ultimate.VideoTime>videoTime,"Video advances on unscaled time instead of freezing with the battle");
            Check(p.Health==playerHealth && b.Health==bossHealth && Vector3.Distance(p.transform.position,playerPos)<.02f && Vector3.Distance(b.transform.position,bossPos)<.02f,"Actors keep their position and HP throughout playback");
            Check(b.SkillsUsed==skills && bolt && Vector3.Distance(bolt.transform.position,boltPos)<.01f && hazard,"AI, overlapping projectile, and pending floor strike remain suspended");
            Check(Vector3.Distance(Camera.main.transform.position,cameraPos)<.01f,"Battle camera also remains frozen behind the video");
            f.SetPause(true);until=Time.realtimeSinceStartup+15;
            while(f.Cinematic && Time.realtimeSinceStartup<until)yield return null;
            Check(!f.Cinematic && f.Paused && Time.timeScale==0,"Completing a video preserves an independently acquired menu pause");
            Check(Mathf.Abs(ultimate.LastCinematicDuration-ultimate.settings.targetDuration)<.45f,"Cinematic completes near the configured 3.3 seconds without cutting its ending");
            Debug.Log($"ULTIMATE_RESPONSE latency={ultimate.LastFirstFrameLatency:F4}s duration={ultimate.LastCinematicDuration:F3}s speed={ultimate.AppliedPlaybackSpeed:F3} voicePlays={ultimate.VoicePlays}");
            Check(!AudioListener.pause && ultimate.CastsCompleted==0 && b.Health==bossHealth,"Video restores world audio and delays damage until menu pause ends");
            f.SetPause(false);until=Time.realtimeSinceStartup+5;
            while(ultimate.Active && Time.realtimeSinceStartup<until)yield return null;
            Check(ultimate.CastsCompleted==1 && !ultimate.LastVideoFailed && b.Health<bossHealth,"Finished video releases the real three-pulse ultimate attack");
            Check(p.Health==playerHealth,"Resuming into an armed hazard does not steal a hit during ultimate recovery");
            Check(!ultimate.Active && !f.Cinematic && Time.timeScale==1 && !AudioListener.pause,"Normal completion releases every pause and presentation resource");
            Check(ultimate.Charge==0,"Ultimate damage cannot refill its own charge meter");
            ultimate.GainCharge(1000);Check(ultimate.Charge==100 && !ultimate.TryActivate(),"Refilled meter still respects the cooldown");
            yield return Reload();AdvanceIntro();f=GameFlow.I;ultimate=f.player.GetComponent<PlayerUltimate>();
            var fallback=Instantiate(ultimate.settings);fallback.video=null;fallback.fallbackDuration=.15f;ultimate.settings=fallback;
            Check(ultimate.TryActivate(),"Missing-clip fallback can still start a legitimate ultimate");
            until=Time.realtimeSinceStartup+5;while(ultimate.Active && Time.realtimeSinceStartup<until)yield return null;
            Check(ultimate.LastVideoFailed && ultimate.CastsCompleted==1 && !f.Cinematic && Time.timeScale==1,"Missing video falls back gracefully and never leaves the game paused");
            yield return Reload();AdvanceIntro();f=GameFlow.I;ultimate=f.player.GetComponent<PlayerUltimate>();
            f.SetPause(true);Check(!ultimate.TryActivate() && ultimate.Charge==100,"An ultimate cannot be activated from the pause menu");f.SetPause(false);
            Check(ultimate.TryActivate(),"Fresh scene can start another cut-in");yield return null;ultimate.enabled=false;
            Check(!f.Cinematic && !ultimate.Active && Time.timeScale==1 && !AudioListener.pause,"Disabling the player during playback safely cancels video and releases pause");
            Finish();
        }
    }
}
