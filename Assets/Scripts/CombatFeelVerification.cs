using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FrostForge
{
    public class CombatFeelVerification : MonoBehaviour
    {
        [Serializable] class Report {public bool passed;public List<string> checks=new();public List<string> failures=new();}
        readonly Report report=new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {if(Array.IndexOf(Environment.GetCommandLineArgs(),"-combatFeelTest")>=0)new GameObject("Combat feel regression",typeof(CombatFeelVerification));}
        void Check(bool ok,string name){(ok?report.checks:report.failures).Add(name);Debug.Log((ok?"PASS: ":"FAIL: ")+name);}
        IEnumerator Start()
        {
            CombatInput.simulated=true;yield return null;
            var f=GameFlow.I;var p=f.player;var b=f.boss;var rb=p.GetComponent<Rigidbody2D>();
            f.AdvanceDialogue();f.AdvanceDialogue();
            foreach(var sentry in FindObjectsByType<SentryEnemy>(FindObjectsSortMode.None))Destroy(sentry.gameObject);
            p.transform.position=new Vector2(0,-.99f);rb.linearVelocity=Vector2.zero;f.StartBattle();b.StopAllCoroutines();
            b.transform.position=new Vector2(20,.85f);yield return new WaitForSeconds(.15f);
            Check(b.SelectSkill()==2,"A distant player provokes a gap-closing attack instead of repeated stationary firing");
            Check(GuardianBoss.SweptContact(new Vector2(0,1),new Vector2(10,1),new Vector2(5,1),1.3f)
                && !GuardianBoss.SweptContact(new Vector2(0,1),new Vector2(10,1),new Vector2(5,3),1.3f),"Fast rush segments cover crossed targets while leaving real vertical evasion space");
            p.transform.position=new Vector2(5,-.99f);rb.linearVelocity=Vector2.zero;b.transform.position=new Vector2(13,.85f);
            float hp=p.Health;int hits=p.HitsReceived;
            yield return b.StartCoroutine(b.Rush());
            Check(p.Health==hp-18 && p.HitsReceived==hits+1 && b.RushHits==1,"An actual rush hits for its intended damage once, without contact double damage");
            yield return new WaitForSeconds(1);
            Projectile.ClearHostile();ArenaHazard.Clear();
            for(int i=0;i<5;i++)b.Receive(new Hit(1,p.Center,0,true));
            Check(b.CoreBreaks==1 && b.Exposed,"Committed heavy attacks trigger a real core-break punish window");
            p.transform.position=b.transform.position-Vector3.up*.85f;rb.linearVelocity=Vector2.zero;hp=p.Health;
            yield return new WaitForSeconds(.3f);
            Check(b.Exposed && p.Health==hp,"Melee range is safe from body contact throughout exposed-core recovery");
            float bossHp=b.Health;b.Receive(new Hit(10,p.Center,0));
            Check(Mathf.Abs(bossHp-b.Health-14)<.01f && FindObjectsByType<CombatDamagePopup>(FindObjectsSortMode.None).Length>0,"Core exposure applies 1.4x actual damage and spawns readable damage feedback");
            b.StopAllCoroutines();b.enabled=false;
            p.transform.position=new Vector2(0,-.99f);rb.linearVelocity=Vector2.zero;
            yield return new WaitForSeconds(.9f);int dodges=p.PerfectDodges;
            CombatInput.dash=true;yield return null;CombatInput.dash=false;yield return null;
            hp=p.Health;bool blocked=!p.Receive(new Hit(12,p.Center+Vector2.right));p.Receive(new Hit(12,p.Center+Vector2.right));
            Check(blocked && p.Health==hp && p.PerfectDodges==dodges+1,"A timed dash prevents damage and rewards once even against multiple simultaneous hits");
            foreach(var particle in FindObjectsByType<EffectSprite>(FindObjectsSortMode.None))Destroy(particle.gameObject);yield return null;
            yield return new WaitForSeconds(1);
            Check(EffectSprite.Count<65,"Ambient particles stay bounded by elapsed time even in an uncapped native player");
            CombatFeedback.I.Impact(p.Center,false,false);yield return new WaitForSeconds(.08f);
            bool bounded=true;
            foreach(var particle in FindObjectsByType<EffectSprite>(FindObjectsSortMode.None))
                if(particle.GetComponent<SpriteRenderer>().sprite==CombatFeedback.I.assets.spark && particle.transform.localScale.x>2.5f)bounded=false;
            Check(bounded,"Hit sparks remain compact instead of growing into a character-obscuring cross");
            report.passed=report.failures.Count==0;string folder=Path.GetFullPath(Path.Combine(Application.dataPath,Application.isEditor?"../Captures":"../../../Captures"));Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder,"combat-feel-playtest.json"),JsonUtility.ToJson(report,true));
            Debug.Log(report.passed?"FROSTFORGE_COMBAT_FEEL_PASS":"FROSTFORGE_COMBAT_FEEL_FAILED");Application.Quit(report.passed?0:1);
        }
    }
}
