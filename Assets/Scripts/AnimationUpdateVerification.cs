using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace FrostForge
{
    public class AnimationUpdateVerification : MonoBehaviour
    {
        [Serializable] class Report {public bool passed;public List<string> checks=new();public List<string> failures=new();}
        readonly Report report=new();string folder;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {if(Array.IndexOf(Environment.GetCommandLineArgs(),"-animationUpdateTest")>=0)new GameObject("Opt-in new animation verification",typeof(AnimationUpdateVerification));}
        void Check(bool pass,string message){(pass?report.checks:report.failures).Add(message);Debug.Log((pass?"PASS: ":"FAIL: ")+message);}
        IEnumerator Capture(string name)
        {
            yield return new WaitForEndOfFrame();
            var camera=Camera.main;var rt=RenderTexture.GetTemporary(1280,720,24);
            var previous=camera.targetTexture;var active=RenderTexture.active;
            camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
            File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());Destroy(image);
            camera.targetTexture=previous;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);
        }
        IEnumerator Start()
        {
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,Application.isEditor?"../Captures/NewAnimationReview":"../../../Captures/NewAnimationReview"));Directory.CreateDirectory(folder);
            CombatInput.simulated=true;yield return new WaitForSeconds(.3f);
            var flow=GameFlow.I;var p=flow.player;var b=flow.boss;p.testInvulnerable=true;
            flow.AdvanceDialogue();flow.AdvanceDialogue();flow.enabled=false;b.enabled=false;
            var sentries=FindObjectsByType<SentryEnemy>(FindObjectsSortMode.None);var s=sentries[0];
            foreach(var other in sentries)if(other!=s)other.enabled=false;
            Check(s.view.visuals.animations.Length==5 && s.view.visuals.animations.All(slot=>slot.clip && slot.clip.name.StartsWith("Holopix_Sentry_")),"All five sentry states use the delivered art");
            bool animate=true;
            foreach(var slot in s.view.visuals.animations)
            {
                s.view.animator.Play(slot.state,0,0);s.view.animator.Update(0);var first=s.view.renderer2d.sprite;
                s.view.animator.Update(slot.clip.length*.55f);animate &= first && s.view.renderer2d.sprite && first!=s.view.renderer2d.sprite;
            }
            Check(animate,"Every sentry state changes Sprite in the real Animator");
            p.transform.position=new Vector2(0,-.99f);s.transform.position=new Vector2(-7,1.5f);
            yield return new WaitForSeconds(.16f);
            Check(s.view.State=="Move" && s.view.Facing==1,"Approaching the player uses Move and faces right");
            p.transform.position=new Vector2(-11,-.99f);yield return new WaitForSeconds(.12f);
            Check(s.view.Facing==-1 && s.view.renderer2d.flipX,"Moving to a player on the left flips the delivered sprite");
            p.transform.position=new Vector2(-2,-.99f);s.transform.position=new Vector2(-6,1.5f);
            yield return new WaitForSeconds(.12f);
            Check(s.view.State=="Idle","Holding the firing distance uses Idle");
            float deadline=Time.time+3;
            while(s.view.State!="Attack" && Time.time<deadline)yield return null;
            Check(s.view.State=="Attack","Sentry telegraph enters the dedicated Attack state");
            yield return new WaitForSeconds(.48f);yield return Capture("Sentry_Attack_Live");
            yield return new WaitForSeconds(.12f);
            Check(s.ShotsFired>0,"The attack animation retains actual projectile emission");
            s.Receive(new Hit(2,p.Center,0));yield return new WaitForSeconds(.05f);
            Check(s.view.State=="Hurt","A nonlethal hit visibly enters Hurt");
            yield return new WaitForSeconds(.3f);
            Check(s.view.State!="Hurt","Hurt recovers to the live movement/attack strategy");
            s.Receive(new Hit(999,p.Center,0));yield return new WaitForSeconds(.1f);
            Check(s && s.Dead && s.view.State=="Death" && s.GetComponentsInChildren<Collider2D>().All(c=>!c.enabled),"Death stays visible with its animation and immediately disables combat collision");
            yield return Capture("Sentry_Death_Live");yield return new WaitForSeconds(1.2f);
            Check(!s,"Sentry is removed after its death animation completes");
            var cast=b.view.visuals.animations.First(slot=>slot.state=="Cast").clip;
            Check(cast.name=="Holopix_Guardian_Cast" && !cast.isLooping,"BOSS uses a dedicated single-shot Cast clip");
            b.transform.position=new Vector2(2,1.15f);p.transform.position=new Vector2(-2,-.99f);
            var tell=typeof(GuardianBoss).GetMethod("Tell",BindingFlags.Instance|BindingFlags.NonPublic);
            foreach(float warning in new[]{.4f,.62f,1.1f})
            {
                b.StartCoroutine((IEnumerator)tell.Invoke(b,new object[]{"ANIMATION CHECK",warning}));
                yield return new WaitForSeconds(warning+.02f);
                var state=b.view.animator.GetCurrentAnimatorStateInfo(0);
                Check(b.view.State=="Cast" && state.normalizedTime>=.4f && state.normalizedTime<.62f && Mathf.Approximately(b.view.animator.speed,1),"BOSS release pose aligns with the existing "+warning+"s warning");
            }
            yield return Capture("Boss_Cast_Live");
            b.view.Play("Stagger",true);Check(Mathf.Approximately(b.view.animator.speed,1),"Other animation states restore normal playback speed");
            report.passed=report.failures.Count==0;File.WriteAllText(Path.Combine(folder,"animation-update-playtest.json"),JsonUtility.ToJson(report,true));
            Debug.Log(report.passed?"FROSTFORGE_ANIMATION_UPDATE_PASS":"FROSTFORGE_ANIMATION_UPDATE_FAILED");Application.Quit(report.passed?0:1);
        }
    }
}
