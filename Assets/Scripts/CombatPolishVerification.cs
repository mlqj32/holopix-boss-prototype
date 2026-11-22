using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace FrostForge
{
    // Explicit command-line regression. Never runs in a regular session.
    public class CombatPolishVerification : MonoBehaviour
    {
        [Serializable] class Report {public bool passed;public List<string> checks=new();public List<string> failures=new();public int peakEffects,peakProjectiles;}
        readonly Report report=new();string folder;float deadline;bool done;PrototypeHUD hud;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {if(Array.IndexOf(Environment.GetCommandLineArgs(),"-combatPolishTest")>=0)new GameObject("Opt-in combat and rendered interface verification",typeof(CombatPolishVerification));}
        void Check(bool ok,string name){(ok?report.checks:report.failures).Add(name);Debug.Log((ok?"PASS: ":"FAIL: ")+name);}
        void Update()
        {
            report.peakEffects=Mathf.Max(report.peakEffects,EffectSprite.Count);report.peakProjectiles=Mathf.Max(report.peakProjectiles,Projectile.Active.Count);
            if(!done && deadline>0 && Time.realtimeSinceStartup>deadline){Check(false,"Combat polish watchdog");Finish();}
        }
        void Finish()
        {
            done=true;report.passed=report.failures.Count==0;
            File.WriteAllText(Path.Combine(folder,"combat-polish-playtest.json"),JsonUtility.ToJson(report,true));
            Debug.Log(report.passed?"FROSTFORGE_COMBAT_POLISH_PASS":"FROSTFORGE_COMBAT_POLISH_FAILED");Application.Quit(report.passed?0:1);
        }
        void SetEnergy(PlayerController p,float amount)
        {typeof(PlayerController).GetProperty("Energy").SetValue(p,amount);typeof(PlayerController).GetField("lastEnergySpent",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(p,Time.time);}
        CombatPolishTarget Target(Vector2 center)
        {
            var go=new GameObject("Verification-only target");go.transform.position=center;
            go.AddComponent<BoxCollider2D>().size=new Vector2(.5f,2);
            var target=go.AddComponent<CombatPolishTarget>();target.Initialize();return target;
        }
        void ClearBolts(){foreach(var bolt in new List<Projectile>(Projectile.Active))if(bolt)Destroy(bolt.gameObject);}
        void Capture(string name,int width=1600,int height=900)
        {
            var canvas=hud.Canvas;var camera=Camera.main;var old=camera.targetTexture;var active=RenderTexture.active;
            var mode=canvas.renderMode;var previous=canvas.worldCamera;float distance=canvas.planeDistance;
            var target=RenderTexture.GetTemporary(width,height,24);camera.targetTexture=target;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            canvas.GetComponent<CanvasScaler>().SendMessage("Update");Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
            var image=new Texture2D(width,height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();
            File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());Destroy(image);
            camera.targetTexture=old;canvas.renderMode=mode;canvas.worldCamera=previous;canvas.planeDistance=distance;
            canvas.GetComponent<CanvasScaler>().SendMessage("Update");Canvas.ForceUpdateCanvases();RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);
        }
        void CheckText()
        {
            Canvas.ForceUpdateCanvases();
            foreach(var label in hud.GetComponentsInChildren<Text>())
            {
                if(!label.isActiveAndEnabled || string.IsNullOrEmpty(label.text))continue;
                var generator=new TextGenerator();var settings=label.GetGenerationSettings(label.rectTransform.rect.size);
                generator.Populate(label.text,settings);
                Check(generator.characterCountVisible>=label.text.Count(c=>!char.IsWhiteSpace(c)),"Visible UI text fits: "+label.text.Replace('\n',' '));
            }
        }
        IEnumerator Start()
        {
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,Application.isEditor?"../Captures/CommercialPass":"../../../Captures/CommercialPass"));Directory.CreateDirectory(folder);
            deadline=Time.realtimeSinceStartup+110;CombatInput.simulated=true;CombatInput.chargeShot=false;
            yield return new WaitForSeconds(.4f);var flow=GameFlow.I;hud=FindFirstObjectByType<PrototypeHUD>();
            var p=flow.player;var body=p.GetComponent<Rigidbody2D>();var ultimate=p.GetComponent<PlayerUltimate>();var boss=flow.boss;
            Check(hud && hud.Canvas && hud.assets.uiFont && hud.Canvas.renderMode==RenderMode.ScreenSpaceOverlay,"Serialized HUD migrated to native Canvas with non-pixel CJK font");
            Check(flow.assets.slashFrames.Length==16 && flow.assets.ringFrames.Length==14 && flow.assets.muzzleFrames.Length==10 && flow.assets.shardFrames.Length==12,"All 52 layered VFX animation frames are assigned");
            Capture("01_Story");CheckText();flow.AdvanceDialogue();flow.AdvanceDialogue();flow.enabled=false;p.testInvulnerable=true;
            foreach(var enemy in FindObjectsByType<SentryEnemy>(FindObjectsSortMode.None))Destroy(enemy.gameObject);
            p.transform.position=new Vector2(5,-.99f);body.linearVelocity=Vector2.zero;p.view.Face(1);
            flow.StartBattle();boss.StopAllCoroutines();boss.enabled=false;boss.testInvulnerable=true;boss.transform.position=new Vector2(13,1.15f);
            var camera=Camera.main;camera.GetComponent<ArenaCamera>().fixedForCapture=true;camera.transform.position=new Vector3(10,2.7f,-10);camera.orthographicSize=6;
            yield return new WaitForSeconds(.2f);Capture("02_BattleHUD");CheckText();
            SetEnergy(p,100);CombatInput.shoot=true;yield return new WaitForSeconds(.26f);CombatInput.shoot=false;
            Check(p.Energy>=73 && p.Energy<=91,"Actual K fire spends 9 MP per shot, without instant passive refund");ClearBolts();
            yield return new WaitForSeconds(.35f);SetEnergy(p,40);var a=Target(p.Center+Vector2.right*1.2f);var b=Target(p.Center+Vector2.right*1.3f);
            Physics2D.SyncTransforms();CombatInput.melee=true;yield return null;CombatInput.melee=false;yield return new WaitForSeconds(.17f);
            Check(a.HitsReceived==1 && b.HitsReceived==1 && Mathf.Abs(p.Energy-50)<.1f,"One melee swing damages multiple enemies but restores only 10 MP total");
            Capture("03_MeleeHit");Destroy(a.gameObject);Destroy(b.gameObject);
            yield return new WaitForSeconds(.6f);float energy=p.Energy;yield return new WaitForSeconds(.3f);
            Check(Mathf.Abs((p.Energy-energy)-2.4f)<.5f,"Passive MP recovers at 8 per second after the spend delay");
            p.transform.position=new Vector2(5,-.99f);body.linearVelocity=Vector2.zero;SetEnergy(p,70);
            a=Target(p.Center+Vector2.right*2);b=Target(p.Center+Vector2.right*3);var c=Target(p.Center+Vector2.right*4);Physics2D.SyncTransforms();
            CombatInput.chargeShot=true;yield return new WaitForSeconds(.7f);
            Check(p.Charging && p.ShotCharge>=.99f && p.view.State=="Shoot" && p.view.animator.speed==0,"Holding L uses a stable hand-aligned charge pose and reaches full charge in 0.65s");Capture("04_ChargedReady");
            CombatInput.chargeShot=false;yield return null;yield return new WaitForSeconds(.04f);Capture("05_ChargedRelease");
            Check(p.ChargedShots==1 && p.Energy>=44.9f && p.Energy<47 && p.view.animator.speed==1,"Releasing L spends 25 MP once and restores Animator playback");
            yield return new WaitForSeconds(.28f);
            Check(a.HitsReceived==1 && b.HitsReceived==1 && c.HitsReceived==1 && Mathf.Abs(a.Health-64)<.1f,"Full charged projectile pierces three targets exactly once at 36 damage");Destroy(a.gameObject);Destroy(b.gameObject);Destroy(c.gameObject);ClearBolts();
            yield return new WaitForSeconds(.2f);p.transform.position=new Vector2(5,-.99f);body.linearVelocity=Vector2.zero;SetEnergy(p,60);
            CombatInput.chargeShot=true;yield return new WaitForSeconds(.08f);CombatInput.chargeShot=false;yield return null;
            Check(!p.Charging && p.ChargedShots==1 && Mathf.Abs(p.Energy-60)<.1f && p.view.animator.speed==1,"Short charge cancellation is free and cannot leave animation frozen");
            CombatInput.chargeShot=true;yield return new WaitForSeconds(.2f);CombatInput.dash=true;yield return null;CombatInput.dash=false;CombatInput.chargeShot=false;yield return null;
            Check(!p.Charging && p.Dashing && p.view.animator.speed==1,"Dodge immediately cancels charging and restores movement");
            ultimate.GainChargePoints(100);typeof(PlayerUltimate).GetProperty("Charge").SetValue(ultimate,40f);SetEnergy(p,50);
            float hp=p.Health;p.Receive(new Hit(12,p.Center+Vector2.right));
            Check(p.Health==hp && p.PerfectDodges==1 && Mathf.Abs(ultimate.Charge-55)<.1f && Mathf.Abs(p.Energy-62)<.1f,"Perfect dodge prevents damage and grants 15 charge points plus 12 MP");
            a=Target(p.Center+Vector2.right*1.3f);Physics2D.SyncTransforms();CombatInput.melee=true;yield return null;CombatInput.melee=false;
            yield return new WaitForSeconds(.12f);
            Check(p.DashStrikes==1 && a.HitsReceived==1 && Mathf.Abs(a.Health-76)<.1f,"Ctrl then J commits a dedicated heavy 24-damage dash follow-up");
            Check(p.Energy>=59.9f && p.Energy<=60.1f,"Dash follow-up spends 12 MP and returns 10 only on accepted hit");Capture("06_DashFollow");Destroy(a.gameObject);
            yield return new WaitForSeconds(.5f);SetEnergy(p,0);CombatInput.shoot=true;yield return new WaitForSeconds(.15f);CombatInput.shoot=false;
            Check(p.Energy<.1f && p.ResourceWarningUntil>Time.unscaledTime,"Empty MP blocks ordinary shots and shows a resource-specific warning");Capture("07_EmptyMP");
            flow.SetPause(true);yield return null;Capture("08_PauseGuide");CheckText();
            Check(Time.timeScale==0 && !flow.ControlsEnabled && hud.Canvas.enabled,"Native pause guide freezes combat while remaining readable");flow.SetPause(false);
            ultimate.GainChargePoints(100);Check(ultimate.Ready && p.Energy<1,"Ultimate readiness is independent of MP");
            CombatInput.ultimate=true;yield return null;CombatInput.ultimate=false;yield return new WaitForSecondsRealtime(.1f);
            Check(ultimate.Active && flow.Cinematic && Time.timeScale==0 && !hud.Canvas.enabled && ultimate.FramesPresented>1,"Q immediately advances the cinematic, hides HUD, and freezes combat");
            while(ultimate.Active)yield return null;
            Check(ultimate.CastsCompleted==1 && !ultimate.LastVideoFailed && !flow.Cinematic && hud.Canvas.enabled,"Ultimate returns to native HUD, resumes battle and keeps the delivered voice/video");
            Check(ultimate.CooldownRemaining>10 && ultimate.CooldownRemaining<=12 && Mathf.Abs(ultimate.settings.chargePerDamage-.32f)<.001f,"Post-ultimate cooldown is 12 combat seconds; damage charge rate is 0.32 points");
            yield return null;Capture("09_UltimateCooldown");CheckText();
            foreach(var size in new[]{new Vector2Int(960,720),new Vector2Int(1680,720)})
            {
                Screen.SetResolution(size.x,size.y,false);yield return new WaitForSecondsRealtime(.4f);Capture($"10_Aspect_{size.x}x{size.y}",size.x,size.y);
            }
            Screen.SetResolution(1280,720,false);yield return new WaitForSecondsRealtime(.4f);
            // Native montage: actual input and boss AI, captured at real rendered frames.
            SetEnergy(p,100);p.transform.position=new Vector2(9,-.99f);body.linearVelocity=Vector2.zero;boss.transform.position=new Vector2(12,1.15f);boss.enabled=true;
            boss.testInvulnerable=false;typeof(CombatActor).GetProperty("Health").SetValue(boss,boss.maxHealth*.54f);boss.StartCoroutine("Battle");
            for(int i=0;i<42;i++)
            {
                CombatInput.melee=i%6==0;CombatInput.shoot=i>=18 && i<29;CombatInput.chargeShot=i>=30 && i<38;
                if(i==12)CombatInput.dash=true;else CombatInput.dash=false;
                yield return new WaitForSeconds(.09f);Capture($"Motion_{i:00}",1280,720);
            }
            CombatInput.melee=CombatInput.shoot=CombatInput.chargeShot=CombatInput.dash=false;
            for(int i=0;i<60;i++)
            {
                CombatInput.shoot=i>=5 && i<20;CombatInput.chargeShot=i>=24 && i<32;CombatInput.melee=i>=40 && i%5==0;
                if(i==24)SetEnergy(p,80);
                yield return new WaitForSeconds(.09f);Capture($"Encounter_{i:00}",1280,720);
            }
            CombatInput.shoot=CombatInput.chargeShot=CombatInput.melee=false;
            Check(boss.Phase==2 && boss.SkillsUsed>0,"Second-phase live boss continues its own committed attacks under player pressure");Capture("12_BossPhase2");
            Check(report.peakEffects<=251 && report.peakProjectiles<120,"Repeated attacks and native boss AI keep transient effects and projectiles within bounded counts");
            boss.StopAllCoroutines();boss.enabled=false;ClearBolts();ArenaHazard.Clear();flow.Victory();float battleDuration=flow.Elapsed;yield return new WaitForSeconds(2.2f);flow.AdvanceDialogue();flow.AdvanceDialogue();yield return null;
            Check(Mathf.Abs(flow.Elapsed-battleDuration)<.01f,"Results freeze the battle timer without including the ending dialogue hold");
            Capture("11_Results");CheckText();Check(flow.Results,"Victory presents native results and actual attack counters");Finish();
        }
    }
    public class CombatPolishTarget : CombatActor
    {
        public void Initialize(){faction=Faction.Hostile;centerOffset=Vector2.zero;Health=maxHealth=100;}
        protected override void OnDeath(){}
    }
}
