using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace FrostForge
{
    public class ClassicControlsVerification : MonoBehaviour
    {
        [Serializable] class Report {public bool passed;public List<string> checks=new();public List<string> failures=new();}
        readonly Report report=new();Keyboard keyboard;Gamepad pad;string folder;float deadline;bool done;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install(){if(Array.IndexOf(Environment.GetCommandLineArgs(),"-classicControlsTest")>=0)new GameObject("Opt-in actual keyboard and gamepad verification",typeof(ClassicControlsVerification));}
        void Check(bool ok,string label){(ok?report.checks:report.failures).Add(label);Debug.Log((ok?"PASS: ":"FAIL: ")+label);}
        void Update(){if(!done && deadline>0 && Time.realtimeSinceStartup>deadline){Check(false,"Input test watchdog");Finish();}}
        void Finish(){done=true;report.passed=report.failures.Count==0;File.WriteAllText(Path.Combine(folder,"classic-controls-playtest.json"),JsonUtility.ToJson(report,true));Debug.Log(report.passed?"FROSTFORGE_CLASSIC_CONTROLS_PASS":"FROSTFORGE_CLASSIC_CONTROLS_FAILED");Application.Quit(report.passed?0:1);}
        void Neutral(){InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.QueueStateEvent(pad,new GamepadState());InputSystem.Update();}
        void Key(Key value){Neutral();keyboard.MakeCurrent();InputSystem.QueueStateEvent(keyboard,new KeyboardState(value));InputSystem.Update();CombatInput.RefreshDeviceHints();}
        void Pad(GamepadState state){Neutral();pad.MakeCurrent();InputSystem.QueueStateEvent(pad,state);InputSystem.Update();CombatInput.RefreshDeviceHints();}
        Text[] Bindings(CombatHUDView hud)=>(Text[])typeof(CombatHUDView).GetField("bindingLabels",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(hud);
        void Capture(CombatHUDView hud,string name)
        {
            var canvas=hud.Canvas;var camera=Camera.main;var target=RenderTexture.GetTemporary(1280,720,24);var old=camera.targetTexture;var active=RenderTexture.active;
            var mode=canvas.renderMode;var previous=canvas.worldCamera;float distance=canvas.planeDistance;
            camera.targetTexture=target;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            canvas.GetComponent<CanvasScaler>().SendMessage("Update");Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());Destroy(image);
            camera.targetTexture=old;canvas.renderMode=mode;canvas.worldCamera=previous;canvas.planeDistance=distance;canvas.GetComponent<CanvasScaler>().SendMessage("Update");Canvas.ForceUpdateCanvases();RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);
        }
        IEnumerator Start()
        {
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,Application.isEditor?"../Captures/ClassicControls":"../../../Captures/ClassicControls"));Directory.CreateDirectory(folder);deadline=Time.realtimeSinceStartup+45;
            yield return new WaitForSeconds(.35f);var flow=GameFlow.I;var p=flow.player;var body=p.GetComponent<Rigidbody2D>();var hud=FindFirstObjectByType<PrototypeHUD>();
            flow.enabled=false;p.enabled=false;body.simulated=false;flow.boss.enabled=false;
            foreach(var enemy in FindObjectsByType<SentryEnemy>(FindObjectsSortMode.None))enemy.enabled=false;
            flow.GetComponent<DisplayOptions>().enabled=false;CombatInput.simulated=false;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;
            keyboard=InputSystem.AddDevice<Keyboard>();pad=InputSystem.AddDevice<Gamepad>();InputSystem.EnableDevice(keyboard);InputSystem.EnableDevice(pad);
            Key(UnityEngine.InputSystem.Key.LeftArrow);Check(CombatInput.Move==-1,"Left arrow moves left");
            Key(UnityEngine.InputSystem.Key.RightArrow);Check(CombatInput.Move==1,"Right arrow moves right");
            Key(UnityEngine.InputSystem.Key.Numpad4);Check(CombatInput.Move==-1,"Numpad 4 is an optional left alias");
            Key(UnityEngine.InputSystem.Key.Numpad6);Check(CombatInput.Move==1,"Numpad 6 is an optional right alias");
            Key(UnityEngine.InputSystem.Key.Z);Check(CombatInput.Jump && CombatInput.Confirm && !CombatInput.Melee,"Z jumps and confirms without melee");
            Key(UnityEngine.InputSystem.Key.X);Check(CombatInput.Melee && !CombatInput.Jump,"X is normal melee");
            Key(UnityEngine.InputSystem.Key.C);Check(CombatInput.Dash && !CombatInput.Pause,"C dashes without pausing");
            Key(UnityEngine.InputSystem.Key.A);Check(CombatInput.Shoot && CombatInput.Move==0,"A fires remotely without the former WASD left movement");
            Key(UnityEngine.InputSystem.Key.S);Check(CombatInput.ChargeShot && CombatInput.Move==0,"S charges without movement");
            Key(UnityEngine.InputSystem.Key.D);Check(CombatInput.Ultimate && CombatInput.Move==0,"D activates ultimate without the former WASD right movement");
            Key(UnityEngine.InputSystem.Key.LeftCtrl);Check(CombatInput.Dash,"Ctrl remains an optional dash alias");
            Key(UnityEngine.InputSystem.Key.Space);Check(CombatInput.Jump,"Space remains an optional jump alias");
            Key(UnityEngine.InputSystem.Key.NumpadEnter);Check(CombatInput.Confirm,"Numpad Enter confirms");
            Neutral();InputSystem.QueueStateEvent(keyboard,new KeyboardState(UnityEngine.InputSystem.Key.LeftAlt,UnityEngine.InputSystem.Key.NumpadEnter));InputSystem.Update();Check(DisplayOptions.TogglePressed && !CombatInput.Confirm,"Alt+numpad Enter changes display without confirmation");
            Pad(new GamepadState().WithButton(GamepadButton.South));Check(CombatInput.Jump && CombatInput.Confirm,"Gamepad south is jump and confirm");
            Pad(new GamepadState().WithButton(GamepadButton.West));Check(CombatInput.Melee,"Gamepad west is melee");
            Pad(new GamepadState().WithButton(GamepadButton.East));Check(CombatInput.Dash && !CombatInput.Pause,"Gamepad east remains dash and never opens pause");
            Pad(new GamepadState().WithButton(GamepadButton.North));Check(CombatInput.Ultimate,"Gamepad north is ultimate");
            Pad(new GamepadState().WithButton(GamepadButton.RightShoulder));Check(CombatInput.Shoot,"Gamepad RB is remote fire");
            Pad(new GamepadState{leftTrigger=1});Check(CombatInput.ChargeShot,"Gamepad LT is held charge");
            Pad(new GamepadState().WithButton(GamepadButton.Start));Check(CombatInput.Pause,"Gamepad Start opens pause");
            Pad(new GamepadState().WithButton(GamepadButton.DpadLeft));Check(CombatInput.Move==-1,"D-pad left moves left");
            Pad(new GamepadState().WithButton(GamepadButton.DpadRight));Check(CombatInput.Move==1,"D-pad right moves right");
            Pad(new GamepadState{leftStick=new Vector2(.8f,0)});Check(CombatInput.Move>.5f,"Left stick preserves analog movement");
            Pad(new GamepadState{leftStick=new Vector2(.05f,0)});Check(CombatInput.Move==0,"Small stick drift stays inside the dead zone");
            Key(UnityEngine.InputSystem.Key.X);yield return null;
            Check(!CombatInput.UsingGamepad && string.Join(",",Bindings(hud).Select(t=>t.text))=="X,A,S,C,D","Keyboard HUD advertises the actual X A S C D bindings");
            Pad(new GamepadState().WithButton(GamepadButton.West));yield return null;
            Check(CombatInput.UsingGamepad && string.Join(",",Bindings(hud).Select(t=>t.text))=="X,RB,LT,B,Y","Controller input automatically switches the five HUD prompts");
            Neutral();yield return null;
            // Close the final intro line with a real Z event; do not jump as a side effect.
            flow.AdvanceDialogue();p.transform.position=new Vector2(-12,-.99f);body.simulated=true;p.enabled=true;flow.enabled=true;
            Key(UnityEngine.InputSystem.Key.Z);yield return null;Neutral();yield return null;
            Check(!flow.Dialogue && p.Grounded && body.linearVelocity.y<=.1f,"Z closes dialogue without leaking into a jump");
            Capture(hud,"01_KeyboardHUD");
            float start=p.transform.position.x;Key(UnityEngine.InputSystem.Key.RightArrow);yield return new WaitForSeconds(.2f);Neutral();
            Check(p.transform.position.x>start+.6f,"Arrow key events drive actual player movement");
            Key(UnityEngine.InputSystem.Key.Z);yield return null;Neutral();yield return new WaitForSeconds(.1f);
            Check(!p.Grounded && body.linearVelocity.y>0 && p.view.State=="Jump","Actual Z input reaches the dedicated airborne animation");
            yield return new WaitForSeconds(.9f);Key(UnityEngine.InputSystem.Key.X);yield return null;Neutral();
            Check(p.view.State=="Melee1" && p.Combo==1,"Actual X input starts the normal attack");
            yield return new WaitForSeconds(.4f);float shot=p.LastShotAt;Key(UnityEngine.InputSystem.Key.A);yield return null;Neutral();
            Check(p.LastShotAt>shot && p.view.State=="Shoot","Actual A input fires from the existing palm muzzle");
            yield return new WaitForSeconds(.4f);Key(UnityEngine.InputSystem.Key.S);yield return new WaitForSeconds(.7f);
            Check(p.Charging && p.ShotCharge>.99f,"Holding S reaches a full charged attack");Neutral();yield return null;
            Check(!p.Charging && p.ChargedShots==1,"Releasing S fires once and clears the charge pose");
            yield return new WaitForSeconds(.4f);Key(UnityEngine.InputSystem.Key.C);yield return null;Neutral();Check(p.Dashing,"Actual C input starts a dash");
            yield return new WaitForSeconds(.8f);Pad(new GamepadState{leftTrigger=1});yield return new WaitForSeconds(.3f);int chargedBeforeMenu=p.ChargedShots;
            Pad(new GamepadState{leftTrigger=1}.WithButton(GamepadButton.Start));yield return null;Pad(new GamepadState{leftTrigger=1});yield return null;
            yield return new WaitForSecondsRealtime(.2f);
            Check(flow.Paused && EventSystem.current.sendNavigationEvents && EventSystem.current.currentSelectedGameObject?.name=="继续战斗","Start opens pause and focuses Continue for controller navigation");Capture(hud,"02_ControllerGuide");
            Pad(new GamepadState{leftTrigger=1}.WithButton(GamepadButton.DpadRight));yield return null;Pad(new GamepadState{leftTrigger=1});yield return null;
            Check(EventSystem.current.currentSelectedGameObject?.name=="重新挑战","Controller D-pad navigates from Continue to Retry");
            Pad(new GamepadState{leftTrigger=1}.WithButton(GamepadButton.DpadLeft));yield return null;Pad(new GamepadState{leftTrigger=1});yield return null;
            Check(EventSystem.current.currentSelectedGameObject?.name=="继续战斗","Controller D-pad navigates back to Continue");
            Pad(new GamepadState{leftTrigger=1}.WithButton(GamepadButton.South));yield return null;
            Check(!flow.Paused && p.Charging && p.ChargedShots==chargedBeforeMenu,"Menu confirmation preserves a held LT charge instead of accidentally firing it");Neutral();yield return new WaitForSeconds(.1f);
            Check(!flow.Paused && p.Grounded && !EventSystem.current.sendNavigationEvents,"A resumes through the real UI without an accidental jump or active gameplay menu navigation");Capture(hud,"03_ControllerHUD");
            Pad(new GamepadState().WithButton(GamepadButton.East));yield return null;Neutral();
            Check(p.Dashing && !flow.Paused,"Controller B performs a real dash without opening pause");
            yield return new WaitForSeconds(.8f);Key(UnityEngine.InputSystem.Key.D);yield return null;Neutral();yield return new WaitForSecondsRealtime(.15f);
            var ultimate=p.GetComponent<PlayerUltimate>();Check(ultimate.Active && flow.Cinematic && ultimate.FramesPresented>1,"Actual D input immediately starts advancing the protected ultimate presentation");
            while(ultimate.Active)yield return null;
            Check(!flow.Cinematic && ultimate.CastsCompleted==1,"Ultimate completes and restores the game under the new bindings");
            flow.Victory();yield return new WaitForSeconds(2.2f);
            Pad(new GamepadState().WithButton(GamepadButton.South));yield return null;Neutral();yield return null;
            Check(flow.Dialogue,"Controller A advances the first ending line");
            Pad(new GamepadState().WithButton(GamepadButton.South));yield return null;Neutral();yield return null;
            Check(GameFlow.I==flow && flow.Results,"Final dialogue confirmation opens results without also submitting Retry");Finish();
        }
    }
}
