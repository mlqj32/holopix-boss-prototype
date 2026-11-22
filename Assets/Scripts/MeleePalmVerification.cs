using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace FrostForge
{
    public class MeleePalmVerification : MonoBehaviour
    {
        [Serializable] class Report {public bool passed;public List<string> checks=new();public List<string> failures=new();}
        readonly Report report=new();string folder;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {if(Array.IndexOf(Environment.GetCommandLineArgs(),"-meleePalmTest")>=0)new GameObject("Opt-in melee palm verification",typeof(MeleePalmVerification));}
        void Check(bool ok,string name){(ok?report.checks:report.failures).Add(name);Debug.Log((ok?"PASS: ":"FAIL: ")+name);}
        IEnumerator Capture(string name)
        {
            var camera=Camera.main;var target=RenderTexture.GetTemporary(1280,720,24);
            var previous=camera.targetTexture;var active=RenderTexture.active;
            camera.targetTexture=target;camera.Render();RenderTexture.active=target;
            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
            File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());Destroy(image);
            camera.targetTexture=previous;RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);yield return null;
        }
        IEnumerator Start()
        {
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,Application.isEditor?"../Captures/MeleePalmReview":"../../../Captures/MeleePalmReview"));Directory.CreateDirectory(folder);
            CombatInput.simulated=true;yield return new WaitForSeconds(.3f);
            var flow=GameFlow.I;flow.AdvanceDialogue();flow.AdvanceDialogue();flow.enabled=false;
            var p=flow.player;var view=p.view;var body=p.GetComponent<Rigidbody2D>();p.testInvulnerable=true;
            flow.boss.enabled=false;foreach(var enemy in FindObjectsByType<SentryEnemy>(FindObjectsSortMode.None))Destroy(enemy.gameObject);
            p.enabled=false;body.simulated=false;p.transform.position=new Vector2(-6,-.99f);
            var camera=Camera.main;camera.GetComponent<ArenaCamera>().fixedForCapture=true;camera.orthographicSize=3;camera.transform.position=new Vector3(-6,.6f,-10);
            bool complete=true,mirrored=true;int[] counts={8,9,12};
            for(int combo=1;combo<=3;combo++)
                for(int frame=0;frame<counts[combo-1];frame++)
                {
                    view.Play("Melee"+combo,true);view.animator.Play("Melee"+combo,0,(frame+.2f)/counts[combo-1]);view.animator.Update(0);
                    complete&=view.visuals.meleePalms.Any(anchor=>anchor.sprite==view.renderer2d.sprite);
                    view.Face(1);var right=view.MeleePalm()-(Vector2)p.transform.position;
                    view.Face(-1);var left=view.MeleePalm()-(Vector2)p.transform.position;
                    mirrored&=Mathf.Abs(right.x+left.x)<.001f && Mathf.Abs(right.y-left.y)<.001f;
                }
            Check(complete && view.visuals.meleePalms.Length==29,"All 29 real animation frames across the three melee combos have palm anchors");
            Check(mirrored,"All animation palm anchors mirror horizontally without changing height");
            p.enabled=true;body.simulated=true;view.Play("Idle",true);
            foreach(int facing in new[]{1,-1})
            {
                yield return new WaitForSeconds(.9f);
                for(int combo=1;combo<=3;combo++)
                {
                    p.transform.position=new Vector2(-6,-.99f);body.linearVelocity=Vector2.zero;view.Face(facing);
                    CombatInput.move=facing;CombatInput.melee=true;yield return null;CombatInput.melee=false;
                    float deadline=Time.realtimeSinceStartup+1;EffectSprite arc=null;
                    while(!arc && Time.realtimeSinceStartup<deadline)
                    {arc=FindObjectsByType<EffectSprite>(FindObjectsSortMode.None).FirstOrDefault(fx=>fx.PalmSource==view && fx.GetComponent<SpriteRenderer>().sprite==flow.assets.slash);yield return null;}
                    yield return new WaitForEndOfFrame();
                    Check(p.Combo==combo && arc && Vector2.Distance(arc.transform.position,view.MeleePalm())<.005f,$"Actual J combo {combo}, facing {facing}: slash starts at the animated palm");
                    if(arc)
                    {
                        var before=arc.transform.position;p.transform.position+=Vector3.right*(facing*.15f);
                        yield return new WaitForEndOfFrame();
                        Check(arc && Vector2.Distance(arc.transform.position,view.MeleePalm())<.005f && Vector3.Distance(arc.transform.position,before)>.1f,$"Combo {combo}, facing {facing}: slash follows character movement and the next hand pose");
                        yield return Capture($"Combo{combo}_"+(facing>0?"Right":"Left"));
                    }
                    CombatInput.move=0;yield return new WaitForSeconds(combo==3?.45f:.3f);
                }
            }
            report.passed=report.failures.Count==0;File.WriteAllText(Path.Combine(folder,"melee-palm-playtest.json"),JsonUtility.ToJson(report,true));
            Debug.Log(report.passed?"FROSTFORGE_MELEE_PALM_PASS":"FROSTFORGE_MELEE_PALM_FAILED");Application.Quit(report.passed?0:1);
        }
    }
}
