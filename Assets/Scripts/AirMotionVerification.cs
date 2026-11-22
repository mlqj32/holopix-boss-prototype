using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FrostForge
{
    // Opt-in native evidence: sample the sprites actually evaluated by Animator.
    public class AirMotionVerification : MonoBehaviour
    {
        [Serializable] class Report
        {
            public bool passed;
            public List<string> checks=new(),failures=new(),transitions=new();
        }
        readonly Report report=new();string folder;float deadline;bool done;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install(){if(Array.IndexOf(Environment.GetCommandLineArgs(),"-airMotionTest")>=0)new GameObject("Opt-in airborne motion verification",typeof(AirMotionVerification));}
        void Check(bool value,string label){(value?report.checks:report.failures).Add(label);Debug.Log((value?"PASS: ":"FAIL: ")+label);}
        void Update(){if(!done && deadline>0 && Time.realtimeSinceStartup>deadline){Check(false,"Air motion watchdog");Finish();}}
        void Finish(){done=true;Time.captureFramerate=0;Time.timeScale=1;report.passed=report.failures.Count==0;File.WriteAllText(Path.Combine(folder,"air-motion-playtest.json"),JsonUtility.ToJson(report,true));Debug.Log(report.passed?"FROSTFORGE_AIR_MOTION_PASS":"FROSTFORGE_AIR_MOTION_FAILED");Application.Quit(report.passed?0:1);}
        void Capture(string prefix,int index)
        {
            var camera=Camera.main;var old=camera.targetTexture;var active=RenderTexture.active;var target=RenderTexture.GetTemporary(960,540,24);
            camera.targetTexture=target;camera.Render();RenderTexture.active=target;
            var image=new Texture2D(960,540,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,960,540),0,0);image.Apply();
            File.WriteAllBytes(Path.Combine(folder,$"{prefix}_{index:000}.png"),image.EncodeToPNG());Destroy(image);
            camera.targetTexture=old;RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);
        }
        IEnumerator Jump(){CombatInput.jump=true;yield return null;CombatInput.jump=false;}
        IEnumerator ResetPlayer(PlayerController p)
        {
            CombatInput.jump=CombatInput.shoot=CombatInput.melee=CombatInput.dash=false;CombatInput.move=0;
            p.transform.position=new Vector2(-6,-.99f);p.GetComponent<Rigidbody2D>().linearVelocity=Vector2.zero;
            yield return new WaitForSeconds(.7f);
        }
        IEnumerator Start()
        {
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,Application.isEditor?"../Captures/JumpPolish/Native":"../../../Captures/JumpPolish/Native"));Directory.CreateDirectory(folder);
            deadline=Time.realtimeSinceStartup+120;CombatInput.simulated=true;Time.captureFramerate=60;yield return new WaitForSeconds(.2f);
            var flow=GameFlow.I;flow.AdvanceDialogue();flow.AdvanceDialogue();flow.enabled=false;flow.boss.enabled=false;
            foreach(var e in FindObjectsByType<SentryEnemy>(FindObjectsSortMode.None))Destroy(e.gameObject);
            var p=flow.player;var view=p.view;var body=p.GetComponent<Rigidbody2D>();p.testInvulnerable=true;
            var camera=Camera.main;camera.GetComponent<ArenaCamera>().fixedForCapture=true;camera.orthographicSize=2.8f;camera.transform.position=new Vector3(-6,1.7f,-10);
            foreach(int direction in new[]{1,-1})
            {
                yield return ResetPlayer(p);view.Face(direction);string side=direction>0?"Right":"Left";
                var sprites=new Dictionary<string,HashSet<Sprite>>();foreach(string s in new[]{"Jump","Apex","Fall","FallLoop","Land"})sprites[s]=new HashSet<Sprite>();
                bool invalid=false,badFacing=false;string last="";float maxY=p.transform.position.y;
                var pushSprites=new HashSet<Sprite>();bool earlyAirborne=false;
                yield return Jump();
                for(int i=0;i<90;i++)
                {
                    yield return new WaitForEndOfFrame();
                    if(sprites.ContainsKey(view.State))sprites[view.State].Add(view.renderer2d.sprite);
                    if(last!=view.State){report.transitions.Add($"{side} {i/60f:F3}s: {view.State}");last=view.State;}
                    invalid|=!p.Grounded && (view.State=="Idle" || view.State=="Run" || view.State=="Land");
                    badFacing|=view.Facing!=direction || view.renderer2d.flipX!=(direction<0);
                    maxY=Mathf.Max(maxY,p.transform.position.y);
                    if(i<5)
                    {
                        pushSprites.Add(view.renderer2d.sprite);earlyAirborne|=!p.Grounded && body.linearVelocity.y>10;
                        Capture(side+"_Takeoff",i);
                        report.transitions.Add($"{side} takeoff {i/60f:F3}s sprite={view.renderer2d.sprite.name}, y={p.transform.position.y:F3}");
                    }
                    if(i%2==0)Capture(side,i/2);
                }
                foreach(var pair in sprites)report.transitions.Add($"{side} evaluated distinct {pair.Key} sprites: {pair.Value.Count}");
                Check(sprites["Jump"].Count>=8,side+" rising animation actually displays at least eight distinct sprites");
                Check(sprites["Apex"].Count>=3,side+" peak uses changing suspended poses");
                Check(sprites["Fall"].Count>=8,side+" descending animation actually displays at least eight distinct sprites");
                Check(sprites["Land"].Count>=4 && p.Grounded && view.State=="Idle",side+" contact completes the existing landing recovery");
                Check(!invalid && !badFacing,side+" airborne poses and source artwork retain correct facing without idle/run in air");
                Check(maxY>1.3f && maxY<1.9f,side+" animation preserves the original physical jump arc");
                Check(pushSprites.Count>=4 && earlyAirborne,side+" initial 67ms displays a changing push-off without delaying physical takeoff");
            }
            yield return ResetPlayer(p);
            // Isolated physical floor: the authored room has upper platforms
            // that can legitimately shorten a drop before a full loop elapses.
            var floor=new GameObject("Temporary long-drop verification floor");floor.layer=Mathf.RoundToInt(Mathf.Log(p.terrainMask.value,2));
            floor.transform.position=new Vector2(-100,-1.5f);floor.AddComponent<BoxCollider2D>().size=new Vector2(8,1);
            p.transform.position=new Vector2(-100,24);body.linearVelocity=new Vector2(0,-2);
            var loopSprites=new HashSet<Sprite>();bool entered=false;int loopChanges=0;Sprite previous=null;float start=Time.time;
            while(!p.Grounded || Time.time-start<.1f)
            {
                yield return new WaitForEndOfFrame();
                if(view.State=="FallLoop")
                {entered=true;loopSprites.Add(view.renderer2d.sprite);if(previous && previous!=view.renderer2d.sprite)loopChanges++;previous=view.renderer2d.sprite;}
            }
            report.transitions.Add($"Long fall: {Time.time-start:F3}s, loop sprites={loopSprites.Count}, changes={loopChanges}, contactY={p.transform.position.y:F3}");
            Check(entered && loopSprites.Count>=10 && loopChanges>16,"Long fall reaches an animated cycle and keeps changing after the first loop");
            Destroy(floor);
            yield return ResetPlayer(p);yield return Jump();yield return new WaitForSeconds(.12f);
            flow.SetPause(true);yield return new WaitForEndOfFrame();var pose=view.renderer2d.sprite;var position=p.transform.position;
            yield return new WaitForSecondsRealtime(.25f);yield return new WaitForEndOfFrame();
            Check(view.renderer2d.sprite==pose && Vector3.Distance(position,p.transform.position)<.001f,"Pause freezes both physical motion and the airborne pose");
            flow.SetPause(false);yield return new WaitForSeconds(.1f);
            Check(Vector3.Distance(position,p.transform.position)>.1f,"Resume continues the same airborne trajectory");
            yield return ResetPlayer(p);yield return Jump();CombatInput.melee=true;yield return null;CombatInput.melee=false;yield return new WaitForEndOfFrame();
            Check(view.State=="Melee1","Airborne attack retains priority over locomotion clips");
            yield return new WaitForSeconds(.31f);yield return new WaitForEndOfFrame();
            Check(!p.Grounded && (view.State=="Apex" || view.State=="Fall" || view.State=="FallLoop" || view.State=="Jump"),"Finishing an airborne melee returns to the appropriate airborne phase");
            Finish();
        }
    }
}
