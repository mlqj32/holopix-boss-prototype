using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace FrostForge
{
    public class CinematicArenaVerification : MonoBehaviour
    {
        [Serializable] class Report {public bool passed;public List<string> checks=new();public List<string> failures=new();public List<uint> presentedHashes=new();}
        readonly Report report=new();string folder;bool done;float deadline;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {if(Array.IndexOf(Environment.GetCommandLineArgs(),"-cinematicArenaTest")>=0)new GameObject("Opt-in rendered cinematic and arena regression",typeof(CinematicArenaVerification));}
        void Check(bool ok,string name){(ok?report.checks:report.failures).Add(name);Debug.Log((ok?"PASS: ":"FAIL: ")+name);}
        void Update(){if(!done && deadline>0 && Time.realtimeSinceStartup>deadline){Check(false,"Rendered cinematic / arena watchdog");Finish();}}
        void Finish(){done=true;report.passed=report.failures.Count==0;File.WriteAllText(Path.Combine(folder,"cinematic-arena-playtest.json"),JsonUtility.ToJson(report,true));Debug.Log(report.passed?"FROSTFORGE_CINEMATIC_ARENA_PASS":"FROSTFORGE_CINEMATIC_ARENA_FAILED");Application.Quit(report.passed?0:1);}
        uint Save(RenderTexture target,string name)
        {
            var old=RenderTexture.active;RenderTexture.active=target;
            var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();
            File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());
            uint hash=2166136261;var pixels=image.GetPixels32();for(int i=0;i<pixels.Length;i+=31){hash=(hash^pixels[i].r)*16777619;hash=(hash^pixels[i].g)*16777619;hash=(hash^pixels[i].b)*16777619;}
            Destroy(image);RenderTexture.active=old;return hash;
        }
        uint CaptureOverlay(string name,int width=1280,int height=720,bool checkCoverage=false)
        {
            var picture=FindFirstObjectByType<RawImage>();var canvas=picture.canvas;
            var mode=canvas.renderMode;var previous=canvas.worldCamera;var distance=canvas.planeDistance;
            var host=new GameObject("Temporary UI verification camera",typeof(Camera));var camera=host.GetComponent<Camera>();
            camera.transform.position=new Vector3(1000,1000,-100);camera.cullingMask=1<<5;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            var target=RenderTexture.GetTemporary(width,height,24);camera.targetTexture=target;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;Canvas.ForceUpdateCanvases();camera.Render();
            if(checkCoverage)
            {
                var corners=new Vector3[4];picture.rectTransform.GetWorldCorners(corners);
                var min=camera.WorldToViewportPoint(corners[0]);var max=camera.WorldToViewportPoint(corners[2]);
                float ratio=picture.rectTransform.rect.width/picture.rectTransform.rect.height;
                Check(min.x<=.001f && min.y<=.001f && max.x>=.999f && max.y>=.999f && Mathf.Abs(ratio-1344f/768)<.001f,$"{width}x{height}: cinematic covers all four viewport edges and preserves source proportions");
            }
            uint hash=Save(target,name);
            canvas.renderMode=mode;canvas.worldCamera=previous;canvas.planeDistance=distance;Canvas.ForceUpdateCanvases();
            camera.targetTexture=null;RenderTexture.ReleaseTemporary(target);Destroy(host);return hash;
        }
        void CaptureWorld(string name)
        {
            var camera=Camera.main;var old=camera.targetTexture;var target=RenderTexture.GetTemporary(1280,720,24);
            camera.targetTexture=target;camera.Render();Save(target,name);camera.targetTexture=old;RenderTexture.ReleaseTemporary(target);
        }
        IEnumerator Start()
        {
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,Application.isEditor?"../Captures/CinematicArena":"../../../Captures/CinematicArena"));Directory.CreateDirectory(folder);deadline=Time.realtimeSinceStartup+60;
            CombatInput.simulated=true;yield return null;
            var flow=GameFlow.I;flow.AdvanceDialogue();flow.AdvanceDialogue();flow.enabled=false;
            var p=flow.player;var ultimate=p.GetComponent<PlayerUltimate>();var body=p.GetComponent<Rigidbody2D>();p.testInvulnerable=true;
            foreach(var enemy in FindObjectsByType<SentryEnemy>(FindObjectsSortMode.None))Destroy(enemy.gameObject);
            p.transform.position=new Vector2(5,-.99f);body.linearVelocity=Vector2.zero;flow.StartBattle();flow.boss.StopAllCoroutines();flow.boss.enabled=false;
            var settings=Instantiate(ultimate.settings);settings.cooldown=0;ultimate.settings=settings;
            Check(settings.HasPreparedFrames && settings.preparedFrames.Length==99,"All 99 frames of the full 3.3-second cinematic are resident before Q");
            for(int cast=0;cast<2;cast++)
            {
                if(cast>0)ultimate.GainCharge(1000);
                CombatInput.ultimate=true;yield return null;CombatInput.ultimate=false;
                Check(ultimate.Active && flow.Cinematic && Time.timeScale==0,$"Cast {cast+1}: actual Q input immediately enters protected paused presentation");
                float clock=Time.time;yield return new WaitForSecondsRealtime(.12f);
                var first=ultimate.PresentedTexture;uint a=CaptureOverlay($"Cast{cast+1}_01_Opening");
                yield return new WaitForSecondsRealtime(.7f);
                var middle=ultimate.PresentedTexture;uint b=CaptureOverlay($"Cast{cast+1}_02_Middle");
                if(cast==0)
                {
                    CaptureOverlay("Fill_16x9",1280,720,true);
                    CaptureOverlay("Fill_4x3",960,720,true);
                    CaptureOverlay("Fill_21x9",1680,720,true);
                }
                yield return new WaitForSecondsRealtime(1.3f);
                var last=ultimate.PresentedTexture;uint c=CaptureOverlay($"Cast{cast+1}_03_Finish");
                report.presentedHashes.AddRange(new[]{a,b,c});
                Check(first!=middle && middle!=last && a!=b && b!=c,$"Cast {cast+1}: final Canvas pixels change across opening, middle and finish; poster cannot remain frozen");
                Check(flow.Cinematic && Mathf.Abs(Time.time-clock)<.02f && ultimate.UsingPreparedFrames,$"Cast {cast+1}: cinematic advances independently of the stopped battle clock");
                while(ultimate.Active)yield return null;
                Check(!ultimate.LastVideoFailed && Mathf.Abs(ultimate.LastCinematicDuration-3.3f)<.15f && Time.timeScale==1,$"Cast {cast+1}: full presentation completes in 3.3 seconds and restores battle");
            }
            p.enabled=false;body.simulated=false;var camera=Camera.main;var follow=camera.GetComponent<ArenaCamera>();
            foreach(bool left in new[]{true,false})
            {
                p.transform.position=new Vector2(left?-2.7f:25.2f,-.99f);yield return new WaitForSeconds(2.5f);
                float half=camera.orthographicSize*camera.aspect;
                Debug.Log($"ARENA_CAMERA {(left?"left":"right")}: x={camera.transform.position.x:F4}, size={camera.orthographicSize:F4}, edges=[{camera.transform.position.x-half:F4},{camera.transform.position.x+half:F4}], allowed=[{follow.arenaLeft-follow.boundaryMargin:F4},{follow.arenaRight+follow.boundaryMargin:F4}]");
                Check(camera.transform.position.x-half>=follow.arenaLeft-follow.boundaryMargin-.08f && camera.transform.position.x+half<=follow.arenaRight+follow.boundaryMargin+.08f,(left?"Left":"Right")+" battle camera stays inside actual arena bounds");
                var wall=left?flow.arenaLeftWall:GameObject.Find("Right level boundary");
                float x=camera.WorldToViewportPoint(new Vector3(wall.transform.position.x,1,0)).x;
                Check(wall.GetComponent<ArenaBoundary>() && wall.GetComponentsInChildren<SpriteRenderer>().Length>=20 && (left?x>=0 && x<.12f:x>.88f && x<=1),(left?"Left":"Right")+" collision wall has a visible frost seal at the edge of the viewport");
                var hit=Physics2D.Raycast(new Vector2(left?-2:24,.5f),left?Vector2.left:Vector2.right,3,1<<6);
                Check(hit.collider && hit.collider.gameObject==wall,(left?"Left":"Right")+" seal coincides with the existing physical wall");CaptureWorld(left?"Arena_LeftBoundary":"Arena_RightBoundary");
            }
            flow.Victory();Check(!flow.arenaLeftWall.activeSelf,"Winning releases the entrance seal and its collider together");Finish();
        }
    }
}
