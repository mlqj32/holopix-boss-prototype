using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FrostForge
{
    // Opt-in native playtest; absent during normal play.
    public class JumpVerification : MonoBehaviour
    {
        [Serializable] class Report {public bool passed;public List<string> checks=new();public List<string> failures=new();public List<string> transitions=new();}
        readonly Report report=new();string folder;float deadline;bool done;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {if(Array.IndexOf(Environment.GetCommandLineArgs(),"-jumpTest")>=0)new GameObject("Opt-in jump lifecycle verification",typeof(JumpVerification));}
        void Check(bool ok,string text){(ok?report.checks:report.failures).Add(text);Debug.Log((ok?"PASS: ":"FAIL: ")+text);}
        void Update(){if(!done && deadline>0 && Time.realtimeSinceStartup>deadline){Check(false,"Jump playtest completed before watchdog");Finish();}}
        void Finish(){done=true;report.passed=report.failures.Count==0;File.WriteAllText(Path.Combine(folder,"jump-playtest.json"),JsonUtility.ToJson(report,true));Debug.Log(report.passed?"FROSTFORGE_JUMP_PASS":"FROSTFORGE_JUMP_FAILED");Application.Quit(report.passed?0:1);}
        void Capture(string name)
        {
            var camera=Camera.main;var old=camera.targetTexture;var active=RenderTexture.active;
            var target=RenderTexture.GetTemporary(960,540,24);camera.targetTexture=target;camera.Render();RenderTexture.active=target;
            var image=new Texture2D(960,540,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,960,540),0,0);image.Apply();
            File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());Destroy(image);
            camera.targetTexture=old;RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);
        }
        IEnumerator PressJump(){CombatInput.jump=true;yield return null;CombatInput.jump=false;yield return new WaitForEndOfFrame();}
        void CaptureFacing(string name,PlayerController player)
        {
            var camera=Camera.main;var previous=camera.transform.position;
            camera.transform.position=new Vector3(player.transform.position.x,1,-10);
            Capture(name);camera.transform.position=previous;
        }
        IEnumerator ResetPlayer(PlayerController p)
        {
            CombatInput.move=0;CombatInput.dash=CombatInput.melee=CombatInput.shoot=CombatInput.jump=false;
            p.transform.position=new Vector2(-6,-.99f);p.GetComponent<Rigidbody2D>().linearVelocity=Vector2.zero;
            yield return new WaitForSeconds(.9f);
        }
        IEnumerator Start()
        {
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,Application.isEditor?"../Captures/JumpPlaytest":"../../../Captures/JumpPlaytest"));Directory.CreateDirectory(folder);
            deadline=Time.realtimeSinceStartup+45;CombatInput.simulated=true;yield return new WaitForSeconds(.2f);
            var flow=GameFlow.I;flow.AdvanceDialogue();flow.AdvanceDialogue();flow.enabled=false;
            flow.boss.enabled=false;foreach(var enemy in FindObjectsByType<SentryEnemy>(FindObjectsSortMode.None))Destroy(enemy.gameObject);
            var p=flow.player;var body=p.GetComponent<Rigidbody2D>();var view=p.view;p.testInvulnerable=true;
            Camera.main.GetComponent<ArenaCamera>().fixedForCapture=true;Camera.main.orthographicSize=3.5f;Camera.main.transform.position=new Vector3(-6,1,-10);
            yield return ResetPlayer(p);Check(p.Grounded,"Player is physically supported before takeoff");
            foreach(int facing in new[]{1,-1})
            {
                view.Face(facing);float floor=p.transform.position.y;yield return PressJump();
                Check(!p.Grounded && body.linearVelocity.y>10 && view.State=="Jump","Jump input applies immediate impulse and jump pose, facing "+facing);
                float start=Time.time;bool up=false,down=false,land=false,invalid=false,reGroundedUp=false;float peak=floor;
                string previous="";
                for(int frame=0;frame<40;frame++)
                {
                    yield return new WaitForEndOfFrame();
                    peak=Mathf.Max(peak,p.transform.position.y);
                    if(view.State!=previous){report.transitions.Add($"Facing {facing}: {Time.time-start:F3}s {view.State}, y={p.transform.position.y:F3}");previous=view.State;}
                    if(!p.Grounded && body.linearVelocity.y>1)up|=view.State=="Jump";
                    if(!p.Grounded && body.linearVelocity.y< -1)down|=view.State=="Fall";
                    land|=p.Grounded && view.State=="Land";
                    invalid|=!p.Grounded && (view.State=="Run"||view.State=="Idle"||view.State=="Land");
                    reGroundedUp|=p.Grounded && body.linearVelocity.y>1;
                    if(facing==1)Capture("Sequence_"+frame.ToString("000"));
                    if(frame==5){CombatInput.jump=true;}else CombatInput.jump=false;
                    yield return new WaitForSeconds(1f/30);
                }
                CombatInput.jump=false;
                Check(up && down && land && !invalid && !reGroundedUp,"Rising -> falling -> grounded landing, no airborne run/idle or false grounding, facing "+facing);
                Check(peak-floor>2.3f && peak-floor<2.9f,"Jump height remains physical; re-press in air does not create an accidental second jump, facing "+facing);
                Check(p.Grounded && view.State=="Idle" && Mathf.Abs(p.transform.position.y-floor)<.06f,"Landing recovers to idle on the same physical floor, facing "+facing);
                if(facing<0)Capture("Landing_Left");
                yield return ResetPlayer(p);
            }
            // Capture actual running/takeoff/air/fall/land art side by side. A
            // logical Facing value alone cannot detect reversed source artwork.
            foreach(int direction in new[]{1,-1})
            {
                yield return ResetPlayer(p);string side=direction>0?"Right":"Left";
                CombatInput.move=direction;yield return new WaitForSeconds(.1f);yield return new WaitForEndOfFrame();
                CaptureFacing(side+"_1_Run",p);float startX=p.transform.position.x;
                Check(view.State=="Run" && view.Facing==direction,"Moving run establishes visual direction "+side);
                yield return PressJump();yield return new WaitForSeconds(.04f);yield return new WaitForEndOfFrame();
                CaptureFacing(side+"_2_Takeoff",p);
                yield return new WaitForSeconds(.15f);yield return new WaitForEndOfFrame();CaptureFacing(side+"_3_Air",p);
                Check(!p.Grounded && view.State=="Jump" && view.Facing==direction && (p.transform.position.x-startX)*direction>.8f,"Moving jump retains travel direction "+side);
                while(body.linearVelocity.y>=-1)yield return null;yield return new WaitForEndOfFrame();CaptureFacing(side+"_4_Fall",p);
                CombatInput.move=0;while(!p.Grounded)yield return null;yield return new WaitForEndOfFrame();CaptureFacing(side+"_5_Land",p);
                Check(view.State=="Land" && view.Facing==direction,"Fall and landing retain direction after releasing movement "+side);
            }
            yield return ResetPlayer(p);view.Face(1);yield return PressJump();
            CombatInput.move=-1;yield return new WaitForSeconds(.08f);
            Check(view.Facing==-1 && body.linearVelocity.x<0 && !p.Grounded,"Airborne reversal changes travel and visual facing immediately");
            CombatInput.shoot=true;yield return null;CombatInput.shoot=false;yield return new WaitForEndOfFrame();
            CaptureFacing("AirReverse_ShootLeft",p);
            Check(view.State=="Shoot" && p.LastShotOrigin.x<p.transform.position.x && view.Facing==-1,"Airborne shot after reversal still emits from the left palm");
            yield return new WaitForSeconds(.18f);yield return new WaitForEndOfFrame();CaptureFacing("AirReverse_ResumeLeft",p);
            Check((view.State=="Jump" || view.State=="Apex" || view.State=="Fall" || view.State=="FallLoop") && view.Facing==-1,"Finishing an airborne shot returns to the corrected left airborne art");
            yield return ResetPlayer(p);
            // A press shortly before contact must survive the input buffer and
            // interrupt landing without a new key press or animation lock.
            yield return PressJump();
            while(body.linearVelocity.y>=0 || p.transform.position.y>-.35f)yield return null;
            yield return PressJump();
            bool bounced=false;float until=Time.time+.3f;
            while(Time.time<until){yield return new WaitForEndOfFrame();bounced|=body.linearVelocity.y>10 && view.State=="Jump";}
            Check(bounced,"Buffered jump before touchdown immediately rebounds without waiting for Land");
            yield return ResetPlayer(p);
            // Land can be cancelled by movement, melee or Ctrl/gamepad dash.
            foreach(string action in new[]{"move","melee","dash"})
            {
                yield return PressJump();while(!p.Grounded)yield return null;yield return new WaitForEndOfFrame();
                Check(view.State=="Land","Actual contact enters landing before "+action);
                CombatInput.move=action=="move"?1:0;CombatInput.melee=action=="melee";CombatInput.dash=action=="dash";
                yield return null;yield return new WaitForEndOfFrame();
                Check(view.State==(action=="move"?"Run":action=="melee"?"Melee1":"Dash"),"Landing is immediately interruptible by "+action);
                yield return ResetPlayer(p);
            }
            Finish();
        }
    }
}
