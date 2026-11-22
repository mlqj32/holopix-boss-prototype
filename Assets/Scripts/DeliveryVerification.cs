using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace FrostForge
{
    // Opt-in checks against the delivered art and actual native world collision.
    public class DeliveryVerification : MonoBehaviour
    {
        [Serializable] class Report {public bool passed;public List<string> checks=new();public List<string> failures=new();}
        readonly Report report=new();string folder;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {if(Array.IndexOf(Environment.GetCommandLineArgs(),"-deliveryTest")>=0)new GameObject("Opt-in Holopix delivery verification",typeof(DeliveryVerification));}
        void Check(bool pass,string message){(pass?report.checks:report.failures).Add(message);Debug.Log((pass?"PASS: ":"FAIL: ")+message);}
        IEnumerator Capture(string path)
        {
            yield return new WaitForEndOfFrame();
            // Hidden Windows players can have a black swapchain. Render the real
            // world camera explicitly instead of recording an empty backbuffer.
            var camera=Camera.main;var rt=RenderTexture.GetTemporary(1280,720,24);
            var previous=camera.targetTexture;var active=RenderTexture.active;
            camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
            File.WriteAllBytes(Path.Combine(folder,path+".png"),image.EncodeToPNG());Destroy(image);
            camera.targetTexture=previous;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);
        }
        IEnumerator Start()
        {
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,Application.isEditor?"../Captures/HolopixDelivery":"../../../Captures/HolopixDelivery"));Directory.CreateDirectory(folder);
            CombatInput.simulated=true;UnityEngine.Random.InitState(451);
            yield return new WaitForSeconds(.3f);
            var flow=GameFlow.I;var p=flow.player;var b=flow.boss;var environment=FindFirstObjectByType<EnvironmentPresentation>();
            var backdrop=FindFirstObjectByType<PaintedArenaBackdrop>();var body=p.GetComponent<Rigidbody2D>();
            Check(flow.assets.arenaBackground && backdrop && backdrop.image.sprite==flow.assets.arenaBackground,"New painted arena is the live scene background");
            Check(!environment.ground.GetComponent<TilemapRenderer>().enabled && !environment.platforms.gameObject.activeSelf,"Old terrain graphics and unsupported floating platforms are absent");
            Check(environment.ground.GetTile<Tile>(new Vector3Int(5,-2)) is Tile tile && !tile.sprite && tile.colliderType==Tile.ColliderType.Grid,"Invisible floor is a real solid grid Tile, independent of sprite alpha");
            Check(p.view.visuals.animations.All(slot=>slot.clip && slot.clip.name.StartsWith("Holopix_Rovi_")) && b.view.visuals.animations.All(slot=>slot.clip && slot.clip.name.StartsWith("Holopix_Guardian_")),"All 13 player and 8 BOSS states use the new art, including fallback action states");
            var ultimate=p.GetComponent<PlayerUltimate>();
            Check(ultimate.settings.video && ultimate.settings.video.name=="RoviUltimateHolopix" && ultimate.settings.video.length>6 && ultimate.settings.video.audioTrackCount>0,"Delivered 6.58-second ultimate and its audio track are wired to the player");
            yield return Capture("01_Opening");flow.AdvanceDialogue();flow.AdvanceDialogue();
            foreach(var drone in FindObjectsByType<SentryEnemy>(FindObjectsSortMode.None))drone.enabled=false;
            p.testInvulnerable=true;
            bool supportsAll=true,alignsAll=true;
            foreach(float x in new[]{-24f,-15f,-4f,5f,14f,23f})
            {
                p.transform.position=new Vector2(x,-.8f);body.linearVelocity=Vector2.zero;
                yield return new WaitForSeconds(.28f);
                supportsAll &= p.Grounded && Mathf.Abs(p.transform.position.y+1)<.1f;
                var sprite=backdrop.image.sprite;float localY=sprite.bounds.min.y+sprite.bounds.size.y*(1-flow.assets.arenaGroundLineFromTop);
                alignsAll &= Mathf.Abs(backdrop.transform.TransformPoint(new Vector3(0,localY)).y+1)<.01f;
            }
            Check(supportsAll,"Native floor supports the player across six exploration and BOSS positions");
            Check(alignsAll,"Painted floor remains registered to the y=-1 collision line while the camera moves");
            bool animate=true;p.enabled=false;
            foreach(var view in new[]{p.view,b.view})
            foreach(var slot in view.visuals.animations)
            {
                view.animator.Play(slot.state,0,0);view.animator.Update(0);var first=view.renderer2d.sprite;
                view.animator.Update(slot.clip.length*.62f);
                animate &= first && view.renderer2d.sprite && first!=view.renderer2d.sprite;
            }
            Check(animate,"Every delivered action actually changes Sprite in its live Animator state");
            p.enabled=true;p.view.Play("Idle",true);b.view.Play("Idle",true);
            p.transform.position=new Vector2(5,-.99f);body.linearVelocity=Vector2.zero;p.view.Face(1);flow.StartBattle();
            // Record ordinary battle code with synthetic controls, never an art-only mockup.
            for(int i=0;i<64;i++)
            {
                float distance=b.Center.x-p.Center.x;
                CombatInput.move=Mathf.Abs(distance)>2.3f?Mathf.Sign(distance):0;
                CombatInput.melee=i%3==0;CombatInput.shoot=Mathf.Abs(distance)>4;
                CombatInput.jump=i==12 || i==37;CombatInput.dash=i==24 || i==51;
                yield return new WaitForSeconds(.10f);yield return Capture("Combat_"+i.ToString("000"));
            }
            CombatInput.move=0;CombatInput.melee=CombatInput.shoot=CombatInput.jump=CombatInput.dash=false;
            Check(p.MeleeHits>0 && b.SkillsUsed>0,"New sprites retain real melee damage and BOSS skill execution");
            yield return Capture("02_Combat");
            report.passed=report.failures.Count==0;File.WriteAllText(Path.Combine(folder,"delivery-playtest.json"),JsonUtility.ToJson(report,true));
            Debug.Log(report.passed?"FROSTFORGE_DELIVERY_PASS":"FROSTFORGE_DELIVERY_FAILED");Application.Quit(report.passed?0:1);
        }
    }
}
