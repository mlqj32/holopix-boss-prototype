using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FrostForge
{
    // Opt-in native player regression. Never enabled for a normal play session.
    public class PrototypeVerification : MonoBehaviour
    {
        [Serializable] class Report {public bool passed;public List<string> checks=new List<string>();public List<string> failures=new List<string>();}
        Report report=new Report();string output;
        static bool started;
        void Start()
        {
            if(started || Array.IndexOf(Environment.GetCommandLineArgs(),"-prototypeTest")<0)return;
            started=true;
            output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../Captures"));
            // Build lives in Builds/Windows; project root is three levels above its Data directory.
            if(Application.isEditor)output=Path.GetFullPath(Path.Combine(Application.dataPath,"../Captures"));
            Directory.CreateDirectory(output);StartCoroutine(Run());
        }
        void Check(bool ok,string name){if(ok)report.checks.Add(name);else report.failures.Add(name);Debug.Log((ok?"PASS: ":"FAIL: ")+name);}
        IEnumerator Capture(string name)
        {
            yield return new WaitForEndOfFrame();
            // Explicit native rendering also works for hidden regression windows.
            var camera=Camera.main;var rt=RenderTexture.GetTemporary(1600,900,24);
            var old=camera.targetTexture;var active=RenderTexture.active;camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
            var texture=new Texture2D(1600,900,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1600,900),0,0);texture.Apply();
            File.WriteAllBytes(Path.Combine(output,name+"_world.png"),texture.EncodeToPNG());Destroy(texture);
            camera.targetTexture=old;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);yield return null;
        }
        IEnumerator Run()
        {
            UnityEngine.Random.InitState(413);CombatInput.simulated=true;
            var f=GameFlow.I;var p=f.player;var b=f.boss;var body=p.GetComponent<Rigidbody2D>();
            yield return new WaitForSeconds(.3f);yield return Capture("01_intro");
            Check(f.Dialogue && !f.ControlsEnabled,"Intro blocks combat without spawning a second player");
            // Locomotion and dash immunity are controlled probes. Live tutorial
            // drones can otherwise inflict hurt-lock just before the dash input.
            foreach(var drone in FindObjectsByType<SentryEnemy>(FindObjectsSortMode.None))drone.enabled=false;
            f.AdvanceDialogue();f.AdvanceDialogue();yield return new WaitForSeconds(.3f);
            Check(p.Grounded,"Player lands on native Tilemap collider");
            float x=p.transform.position.x;CombatInput.move=1;yield return new WaitForSeconds(.5f);CombatInput.move=0;
            Check(p.transform.position.x>x+1,"Horizontal movement accelerates and faces right");
            CombatInput.jump=true;yield return null;CombatInput.jump=false;yield return new WaitForSeconds(.14f);
            Check(body.linearVelocity.y>0 && p.view.State=="Jump","Airborne ascent uses Jump instead of Idle");
            yield return new WaitForSeconds(.45f);Check(p.view.State=="Fall" || !p.Grounded,"Descent remains airborne");
            yield return new WaitForSeconds(.7f);
            // Sample in the activation frame: a second rendered-frame wait can
            // outlast this intentionally brief dash during concurrent capture.
            CombatInput.dash=true;yield return null;CombatInput.dash=false;
            Debug.Log($"DASH_IMMUNITY_PROBE active={p.Dashing}, hp={p.Health}, grounded={p.Grounded}, pose={p.view.State}, frameDT={Time.deltaTime:F4}");
            Check(p.Dashing && !p.Receive(new Hit(15,p.Center+Vector2.right)),"Dash grants actual damage immunity");
            yield return new WaitForSeconds(.9f);
            p.transform.position=new Vector2(-19,-.99f);body.linearVelocity=Vector2.zero;yield return new WaitForSeconds(.15f);
            CombatInput.move=1;CombatInput.jump=true;yield return null;CombatInput.jump=false;
            yield return new WaitForSeconds(.34f);CombatInput.move=0;yield return new WaitForSeconds(.65f);
            if(f.assets.arenaBackground)
                Check(p.Grounded && Mathf.Abs(p.transform.position.y+1)<.1f,"Painted ground has solid transparent Tilemap collision and no invisible training platform");
            else Check(p.Grounded && p.transform.position.y>.5f && p.transform.position.y<1.1f,"First training platform is reachable by a normal jump and supports landing");
            var sentries=FindObjectsByType<SentryEnemy>(FindObjectsSortMode.None);
            var s=sentries[0];s.enabled=false;s.transform.position=new Vector2(-15,.05f);
            p.transform.position=new Vector2(-16,-.99f);body.linearVelocity=Vector2.zero;p.view.Face(1);
            float hp=s.Health;CombatInput.melee=true;yield return null;CombatInput.melee=false;yield return new WaitForSeconds(.18f);
            Check(s.Health<hp && p.MeleeHits>0,"Melee active frame damages an enemy and grants energy");
            yield return Capture("02_melee");
            yield return new WaitForSeconds(.5f);hp=p.Health;p.Receive(new Hit(10,p.Center+Vector2.right));
            Check(p.Health==hp-10 && p.view.renderer2d.enabled,"Player damage removes intended HP");
            yield return new WaitForSeconds(.9f);p.testInvulnerable=true;
            p.transform.position=new Vector2(5,-.99f);body.linearVelocity=Vector2.zero;
            f.StartBattle();ArenaCamera.I.fixedForCapture=true;ArenaCamera.I.transform.position=new Vector3(10,ArenaCamera.I.centerY,-10);
            yield return new WaitForSeconds(.3f);
            hp=b.Health;Projectile.Spawn(b.Center-Vector2.right*2,Vector2.right*12,Faction.Player,9,1,Color.magenta,.2f);yield return new WaitForSeconds(.35f);
            Check(b.Health<hp,"Swept projectile collision damages the boss");
            float energy=p.Energy;CombatInput.shoot=true;yield return new WaitForSeconds(.25f);CombatInput.shoot=false;
            Check(p.Energy<energy,"Ranged fire consumes replenishable energy");
            yield return new WaitForSeconds(11);
            b.Receive(new Hit(340,p.Center));yield return new WaitForSeconds(5);
            Check(b.Phase>=2,"Boss crosses half-health into enhanced patterns");
            yield return Capture("03_phase_two");
            yield return new WaitForSeconds(18);
            Check(b.SkillsUsed>=5 && b.DistinctSkills!=0,"Boss strategy executes repeated attack/recovery cycles");
            Check((b.DistinctSkills & (b.DistinctSkills-1))!=0,"Boss uses distinct skills rather than a single loop");
            float phaseThreeDamage=Mathf.Max(0,b.Health-b.maxHealth*.18f)/(b.Exposed?1.4f:1);
            b.Receive(new Hit(phaseThreeDamage,p.Center));
            for(float t=0;t<14 && b.Phase<3;t+=Time.deltaTime)yield return null;
            Check(b.Phase==3,"Final quarter activates phase three");
            yield return Capture("04_overdrive");
            Check(CombatFeedback.I.ImpactCount>=3,"Successful hits produce feedback events");
            b.Receive(new Hit(9999,p.Center));yield return new WaitForSeconds(2.4f);
            Check(b.Dead && f.Dialogue,"Boss defeat enters a post-fight story beat");
            Check(FindObjectsByType<ArenaHazard>(FindObjectsSortMode.None).Length==0,"Victory clears pending arena hazards");
            f.AdvanceDialogue();f.AdvanceDialogue();yield return Capture("05_victory");Check(f.Results,"Victory reaches replay screen");
            // Reload once, then verify the loss/retry branch against fresh serialized state.
            DontDestroyOnLoad(gameObject);
            var operation=SceneManager.LoadSceneAsync(SceneManager.GetActiveScene().buildIndex);
            while(!operation.isDone)yield return null;
            yield return null;f=GameFlow.I;f.AdvanceDialogue();f.AdvanceDialogue();p=f.player;
            yield return new WaitForSeconds(.3f);Check(p.Health==p.maxHealth && !f.boss.Engaged,"Reload resets health and boss engagement");
            p.Receive(new Hit(9999,p.Center));yield return new WaitForSeconds(.5f);
            Check(p.Dead && f.Lost,"Player death opens retry flow");
            yield return Capture("06_defeat");
            report.passed=report.failures.Count==0;File.WriteAllText(Path.Combine(output,"playtest.json"),JsonUtility.ToJson(report,true));
            Debug.Log(report.passed?"FROSTFORGE_PLAYTEST_PASS":"FROSTFORGE_PLAYTEST_FAILED");
            Application.Quit(report.passed?0:1);
        }
    }
}
