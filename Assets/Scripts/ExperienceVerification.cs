using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace FrostForge
{
    public class ExperienceVerification : MonoBehaviour
    {
        [Serializable] class Report {public bool passed;public List<string> checks=new();public List<string> failures=new();}
        readonly Report report=new();string folder;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {if(Array.IndexOf(Environment.GetCommandLineArgs(),"-experienceTest")>=0)new GameObject("Opt-in presentation and control regression",typeof(ExperienceVerification));}
        void Check(bool value,string message){(value?report.checks:report.failures).Add(message);Debug.Log((value?"PASS: ":"FAIL: ")+message);}
        IEnumerator Capture(string name)
        {
            yield return new WaitForEndOfFrame();
            var camera=Camera.main;var rt=RenderTexture.GetTemporary(1280,720,24);
            var previous=camera.targetTexture;var active=RenderTexture.active;
            camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
            var texture=new Texture2D(1280,720,TextureFormat.RGB24,false);
            texture.ReadPixels(new Rect(0,0,1280,720),0,0);texture.Apply();
            File.WriteAllBytes(Path.Combine(folder,name+".png"),texture.EncodeToPNG());Destroy(texture);
            camera.targetTexture=previous;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);
        }
        IEnumerator Start()
        {
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,Application.isEditor?"../Captures/ExperienceUpdate":"../../../Captures/ExperienceUpdate"));Directory.CreateDirectory(folder);
            CombatInput.simulated=true;yield return new WaitForSeconds(.3f);
            var flow=GameFlow.I;var p=flow.player;var b=flow.boss;var body=p.GetComponent<Rigidbody2D>();
            flow.AdvanceDialogue();flow.AdvanceDialogue();flow.enabled=false;p.testInvulnerable=true;b.enabled=false;
            foreach(var s in FindObjectsByType<SentryEnemy>(FindObjectsSortMode.None))s.enabled=false;
            var display=flow.GetComponent<DisplayOptions>();display.enabled=false;
            var updateMode=InputSystem.settings.updateMode;
            var backgroundBehavior=InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;
            var keyboard=InputSystem.AddDevice<Keyboard>();keyboard.MakeCurrent();
            InputSystem.EnableDevice(keyboard);
            // Evaluate pressed-this-frame inside the same explicit input update,
            // so background-window focus resets cannot clear the synthetic device.
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.NumpadEnter));InputSystem.Update();
            Debug.Log($"KEYBOARD_REGRESSION enabled={keyboard.enabled} current={Keyboard.current==keyboard} held={keyboard.numpadEnterKey.isPressed} pressed={keyboard.numpadEnterKey.wasPressedThisFrame}");
            Check(CombatInput.Confirm,"Numpad Enter reaches the shared confirmation path");
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.LeftAlt,Key.NumpadEnter));InputSystem.Update();
            Check(DisplayOptions.TogglePressed && !CombatInput.Confirm,"Alt+numpad Enter requests fullscreen without also advancing dialogue");
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.F11));InputSystem.Update();
            Check(DisplayOptions.TogglePressed,"F11 reaches the same fullscreen toggle as the pause button");
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.updateMode=updateMode;
            InputSystem.settings.backgroundBehavior=backgroundBehavior;
            display.SetFullscreen(true,false);yield return new WaitForSecondsRealtime(.5f);
            Check(Screen.fullScreenMode==FullScreenMode.FullScreenWindow,"Native player switches to borderless fullscreen");
            display.SetFullscreen(false,false);yield return new WaitForSecondsRealtime(.5f);
            Check(Screen.fullScreenMode==FullScreenMode.Windowed,"Native player switches back to a resizable window");
            var music=flow.GetComponent<BackgroundMusic>();yield return new WaitForSeconds(.1f);
            Check(music && music.Source.isPlaying && music.Source.clip.name=="IceMirrorEcho" && music.Source.clip.loadType==AudioClipLoadType.Streaming && music.Source.loop,"Provided BGM is the live looping streaming music source");
            var ultimate=p.GetComponent<PlayerUltimate>();
            Check(ultimate.settings.voice && ultimate.settings.voice.name=="RoviUltimateVoice" && Mathf.Abs(ultimate.settings.voice.length-3.28f)<.04f && ultimate.settings.voice.loadType==AudioClipLoadType.DecompressOnLoad,"Provided voice retains natural speed with only its leading/trailing silence trimmed");
            Check(ultimate.settings.openingFrame && ultimate.settings.videoVolume==0,"An immediate opening frame exists and the AI video's old soundtrack cannot double the BGM");
            var camera=Camera.main;var follow=camera.GetComponent<ArenaCamera>();
            follow.fixedForCapture=true;camera.transform.position=new Vector3(-13,2.7f,-10);
            foreach(int direction in new[]{1,-1})
            {
                p.transform.position=new Vector2(-14,-.99f);body.linearVelocity=Vector2.zero;
                CombatInput.move=direction;CombatInput.shoot=true;yield return null;
                CombatInput.shoot=false;CombatInput.move=0;
                var delta=p.LastShotOrigin-(Vector2)p.transform.position;
                Check(delta.y>1.3f && delta.y<1.6f && Mathf.Sign(delta.x)==direction && Vector2.Distance(p.LastShotOrigin,p.view.RangedMuzzle())<.08f,"K emits from the animated palm while facing "+direction);
                yield return Capture(direction==1?"Palm_Right":"Palm_Left");yield return new WaitForSeconds(.3f);
            }
            p.enabled=false;body.simulated=false;follow.fixedForCapture=false;
            b.Engage();b.StopAllCoroutines();p.transform.position=new Vector2(8,-.99f);b.transform.position=new Vector2(20,1.15f);
            yield return new WaitForSeconds(2.5f);
            var backdrop=FindFirstObjectByType<PaintedArenaBackdrop>();var position=backdrop.transform.position;var scale=backdrop.transform.localScale;
            float startX=camera.transform.position.x,startSize=camera.orthographicSize,maxDrift=0;
            for(int i=0;i<12;i++)
            {
                b.transform.position=new Vector2(i%2==0?0:22,1.15f);yield return new WaitForSeconds(.06f);
                maxDrift=Mathf.Max(maxDrift,Mathf.Abs(camera.transform.position.x-startX));
            }
            Check(maxDrift<.08f && Mathf.Abs(camera.orthographicSize-startSize)<.02f,"A stationary player's camera does not sway or zoom when the BOSS repositions");
            p.transform.position+=Vector3.left*.4f;yield return new WaitForSeconds(.3f);
            Check(Mathf.Abs(camera.transform.position.x-startX)<.08f,"Small reverse movement remains within the camera deadzone");
            p.transform.position+=Vector3.right*4;yield return new WaitForSeconds(1);
            Check(camera.transform.position.x>startX+2,"Sustained player movement advances the camera through world space");
            Check(Vector3.Distance(backdrop.transform.position,position)<.001f && Vector3.Distance(backdrop.transform.localScale,scale)<.001f,"The painted floor stays fixed while the camera moves and zooms");
            float localY=backdrop.image.sprite.bounds.min.y+backdrop.image.sprite.bounds.size.y*(1-flow.assets.arenaGroundLineFromTop);
            Check(Mathf.Abs(backdrop.transform.TransformPoint(new Vector3(0,localY)).y+1)<.01f,"World-anchored painted floor remains aligned with the native collision plane");
            Check(backdrop.image.bounds.min.y<camera.transform.position.y-camera.orthographicSize-.16f && backdrop.transform.childCount>=2,"The fixed backdrop has bottom shake margin and world continuations");
            p.transform.position=new Vector2(-15,-.99f);body.simulated=true;p.enabled=true;body.linearVelocity=Vector2.zero;CombatInput.move=1;
            for(int i=0;i<40;i++){yield return new WaitForSeconds(.04f);yield return Capture("Walk_"+i.ToString("000"));}
            CombatInput.move=0;
            report.passed=report.failures.Count==0;File.WriteAllText(Path.Combine(folder,"experience-playtest.json"),JsonUtility.ToJson(report,true));
            Debug.Log(report.passed?"FROSTFORGE_EXPERIENCE_PASS":"FROSTFORGE_EXPERIENCE_FAILED");Application.Quit(report.passed?0:1);
        }
    }
}
