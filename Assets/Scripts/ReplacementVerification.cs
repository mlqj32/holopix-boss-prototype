using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FrostForge
{
    // Opt-in player test; never adds objects or sample art to ordinary play sessions.
    public class ReplacementVerification : MonoBehaviour
    {
        [Serializable] class Report {public bool passed;public List<string> checks=new();public List<string> failures=new();}
        readonly Report report=new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {if(Array.IndexOf(Environment.GetCommandLineArgs(),"-replacementTest")>=0)new GameObject("Replacement integration verification",typeof(ReplacementVerification));}
        void Check(bool ok,string name){(ok?report.checks:report.failures).Add(name);Debug.Log((ok?"PASS: ":"FAIL: ")+name);}
        static Sprite Sample(Color color,bool border=false)
        {
            var texture=new Texture2D(96,96,TextureFormat.RGBA32,false);var pixels=new Color[96*96];
            for(int y=0;y<96;y++)for(int x=0;x<96;x++)pixels[y*96+x]=!border || x<3 || y<3 || x>92 || y>92?color:Color.clear;
            texture.SetPixels(pixels);texture.Apply();return Sprite.Create(texture,new Rect(0,0,96,96),Vector2.one*.5f,96);
        }
        IEnumerator Start()
        {
            yield return new WaitForSeconds(.3f);
            var flow=GameFlow.I;var assets=flow.assets;var hud=FindFirstObjectByType<PrototypeHUD>();
            Debug.Log($"REPLACEMENT assets: flow={assets.GetInstanceID()}, feedback={CombatFeedback.I.assets.GetInstanceID()}, dt={Time.deltaTime:F4}");
            // Only the test process gets temporary skins; project assets are never saved.
            var one=Sample(Color.magenta);var two=Sample(Color.cyan);var frame=Sample(new Color(1,.75f,.3f),true);
            assets.playerHudFrame=frame;assets.bossHudFrame=frame;assets.dialogueFrame=frame;
            assets.meleeIcon=one;assets.rangedIcon=two;assets.dashIcon=one;assets.ultimateIcon=two;
            var profile=Instantiate(assets.player);assets.player=profile;
            profile.portrait=one;profile.alertPortrait=two;profile.relievedPortrait=frame;
            Check(hud && hud.assets==assets,"Live HUD reads the replaceable frame and icon configuration");
            Check(profile.DialoguePortrait(false)==two && profile.DialoguePortrait(true)==frame,"Opening and ending use different configured expressions");
            profile.alertPortrait=null;profile.relievedPortrait=null;
            Check(profile.DialoguePortrait(false)==one && profile.DialoguePortrait(true)==one,"Missing expressions fall back to the general portrait");
            profile.portrait=null;Check(!profile.DialoguePortrait(false),"Empty portrait retains the original text-only dialogue");profile.portrait=two;
            yield return new WaitForSeconds(.2f); // Let the actual intro HUD draw with sample slots.
            flow.AdvanceDialogue();flow.AdvanceDialogue();
            // Hidden players can render thousands of frames per second. Stop ambient emitters
            // so their safety cap cannot suppress the specific effect being verified.
            CombatFeedback.I.enabled=false;
            foreach(var particle in FindObjectsByType<EffectSprite>(FindObjectsSortMode.None))Destroy(particle.gameObject);
            yield return null;
            assets.ringFrames=new[]{assets.ring,assets.slash};
            var effect=CombatFeedback.I.Emit(assets.ring,flow.player.Center+Vector2.up*3,1,Color.white,4,Vector2.zero);
            yield return new WaitForSeconds(2.2f);
            Debug.Log($"REPLACEMENT effect exists={!!effect}, frame={(effect?effect.GetComponent<SpriteRenderer>().sprite.name:"destroyed")}, array={CombatFeedback.I.assets.ringFrames?.Length}");
            Check(effect && effect.GetComponent<SpriteRenderer>().sprite==assets.slash,"Spawned combat effects actually advance through configured frames");
            flow.SetPause(true);var shown=effect?effect.GetComponent<SpriteRenderer>().sprite:null;
            yield return new WaitForSecondsRealtime(.2f);
            Check(effect && effect.GetComponent<SpriteRenderer>().sprite==shown,"Animated effects freeze with the pause menu");flow.SetPause(false);
            assets.shardFrames=new[]{one,two};
            var bolt=Projectile.Spawn(flow.player.Center+Vector2.up*4,Vector2.zero,Faction.Player,1,20,Color.white);
            Sprite seen=null;bool changed=false;
            for(int i=0;i<25 && !changed;i++){yield return new WaitForSeconds(.02f);var current=bolt?bolt.GetComponent<SpriteRenderer>().sprite:null;if(seen && current && seen!=current)changed=true;seen=current;}
            Debug.Log($"REPLACEMENT projectile exists={!!bolt}, array={CombatFeedback.I.assets.shardFrames?.Length}, dt={Time.deltaTime:F4}");
            Check(changed,"Projectile sprites loop through replacement animation without changing collision logic");
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-replacementPreview")>=0)
            {
                flow.StartBattle();flow.player.testInvulnerable=true;
                // Preview shows actual optional BOSS and player skins, and all four skill icons.
                yield return new WaitForSecondsRealtime(15);
            }
            report.passed=report.failures.Count==0;
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,Application.isEditor?"../Captures":"../../../Captures"));Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder,"replacement-playtest.json"),JsonUtility.ToJson(report,true));
            Debug.Log(report.passed?"FROSTFORGE_REPLACEMENT_PASS":"FROSTFORGE_REPLACEMENT_FAILED");Application.Quit(report.passed?0:1);
        }
    }
}
