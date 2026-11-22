using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace FrostForge
{
    public class DashHurtVerification : MonoBehaviour
    {
        [Serializable] class Report {public bool passed;public List<string> checks=new();public List<string> failures=new();}
        readonly Report report=new();string folder;float deadline;bool done;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install(){if(Array.IndexOf(Environment.GetCommandLineArgs(),"-dashHurtTest")>=0)new GameObject("Opt-in dash and hurt feedback test",typeof(DashHurtVerification));}
        void Check(bool ok,string name){(ok?report.checks:report.failures).Add(name);Debug.Log((ok?"PASS: ":"FAIL: ")+name);}
        void Update(){if(!done && deadline>0 && Time.realtimeSinceStartup>deadline){Check(false,"Feedback test watchdog");Finish();}}
        void Finish(){done=true;report.passed=report.failures.Count==0;File.WriteAllText(Path.Combine(folder,"dash-hurt-playtest.json"),JsonUtility.ToJson(report,true));Debug.Log(report.passed?"FROSTFORGE_DASH_HURT_PASS":"FROSTFORGE_DASH_HURT_FAILED");Application.Quit(report.passed?0:1);}
        SpriteRenderer[] Ghosts(SpriteRenderer original)=>FindObjectsByType<EffectSprite>(FindObjectsSortMode.None).Select(f=>f.GetComponent<SpriteRenderer>()).Where(s=>s.sortingOrder==original.sortingOrder-1 && s.sharedMaterial==original.sharedMaterial).ToArray();
        void Capture(string name)
        {
            var camera=Camera.main;var old=camera.targetTexture;var active=RenderTexture.active;var target=RenderTexture.GetTemporary(1280,720,24);
            camera.targetTexture=target;camera.Render();RenderTexture.active=target;
            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
            File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());Destroy(image);camera.targetTexture=old;RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);
        }
        IEnumerator Start()
        {
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,Application.isEditor?"../Captures/DashHurtReview":"../../../Captures/DashHurtReview"));Directory.CreateDirectory(folder);deadline=Time.realtimeSinceStartup+30;
            CombatInput.simulated=true;yield return new WaitForSeconds(.3f);
            var flow=GameFlow.I;flow.AdvanceDialogue();flow.AdvanceDialogue();flow.enabled=false;flow.boss.enabled=false;
            foreach(var enemy in FindObjectsByType<SentryEnemy>(FindObjectsSortMode.None))Destroy(enemy.gameObject);
            var p=flow.player;var view=p.view;var body=p.GetComponent<Rigidbody2D>();var feedback=CombatFeedback.I;
            Camera.main.GetComponent<ArenaCamera>().fixedForCapture=true;Camera.main.orthographicSize=3.3f;Camera.main.transform.position=new Vector3(-6,.9f,-10);
            foreach(int direction in new[]{1,-1})
            {
                p.transform.position=new Vector2(direction>0?-8:-4,-.99f);body.linearVelocity=Vector2.zero;view.Face(direction);
                yield return new WaitForSeconds(.8f);
                CombatInput.dash=true;yield return null;CombatInput.dash=false;
                yield return new WaitForSeconds(.09f);yield return new WaitForEndOfFrame();
                var ghosts=Ghosts(view.renderer2d);
                Check(p.Dashing && ghosts.Length>=2 && ghosts.Length<=4,"Actual dash creates a short bounded trail, facing "+direction);
                Check(ghosts.Length>0 && ghosts.All(s=>s.color.a>0 && s.color.a<=.22f && s.flipX==view.renderer2d.flipX && s.sortingLayerID==view.renderer2d.sortingLayerID),"Trail is faint, correctly mirrored and behind the original sorting layer, facing "+direction);
                var echo=ghosts.FirstOrDefault(s=>(view.renderer2d.transform.position.x-s.transform.position.x)*direction>.3f);
                Check(echo,"A visible echo stays behind the moving player, facing "+direction);
                Capture(direction>0?"Dash_Right":"Dash_Left");
                if(echo)
                {
                    Vector3 position=echo.transform.position;float alpha=echo.color.a;
                    yield return new WaitForSeconds(.025f);
                    // Destroy() completes at the end of the frame. An echo
                    // expiring this frame must count as faded, not as unchanged.
                    yield return new WaitForEndOfFrame();
                    Check(!echo || (Vector3.Distance(position,echo.transform.position)<.001f && echo.color.a<alpha),"Echo stays at its captured world position and fades instead of following, facing "+direction);
                }
                int before=feedback.HurtVoicePlays;float health=p.Health;
                Check(!p.Receive(new Hit(10,p.Center+Vector2.right)) && p.Health==health && feedback.HurtVoicePlays==before,"Dash immunity does not trigger a hurt cry, facing "+direction);
                yield return new WaitForSeconds(.4f);
                Check(Ghosts(view.renderer2d).Length==0,"All dash echoes expire shortly after dash ends, facing "+direction);
            }
            yield return new WaitForSeconds(.9f);int plays=feedback.HurtVoicePlays;
            float previous=p.Health;Check(p.Receive(new Hit(7,p.Center+Vector2.right)) && p.Health==previous-7,"Actual hit removes intended health");
            var voice=feedback.HurtVoiceSource;
            Check(voice && voice.isPlaying && voice.clip==flow.assets.playerHurtVoice && voice.clip.name=="RoviHurtVoice" && feedback.HurtVoicePlays==plays+1,"Actual damage immediately plays the supplied preloaded hurt voice once");
            Check(voice && voice.clip.loadType==AudioClipLoadType.DecompressOnLoad && voice.pitch==1 && !voice.loop && voice.volume>0 && voice.clip.length<1.1f,"Hurt voice retains natural pitch, has trimmed edge silence and does not loop");
            previous=p.Health;Check(!p.Receive(new Hit(7,p.Center)) && p.Health==previous && feedback.HurtVoicePlays==plays+1,"Repeated contact during invulnerability cannot spam the voice");
            feedback.Sound(flow.assets.swing,.3f,1.7f);yield return null;
            Check(voice && voice.pitch==1,"Shared combat effect pitch changes do not distort the independent voice source");
            yield return new WaitForSeconds(1.1f);
            Check(!voice.isPlaying,"Hurt voice naturally ends after one play");
            Check(p.Receive(new Hit(7,p.Center)) && feedback.HurtVoicePlays==plays+2 && voice.isPlaying,"A later accepted hit starts one fresh hurt voice");
            yield return new WaitForSeconds(1.1f);p.testInvulnerable=true;plays=feedback.HurtVoicePlays;
            Check(!p.Receive(new Hit(7,p.Center)) && feedback.HurtVoicePlays==plays,"Test immunity and rejected damage produce no voice");p.testInvulnerable=false;
            Check(p.GetComponent<PlayerUltimate>().TryActivate(),"Ultimate can still start after hurt recovery");yield return new WaitForSecondsRealtime(.1f);
            plays=feedback.HurtVoicePlays;Check(!p.Receive(new Hit(7,p.Center)) && feedback.HurtVoicePlays==plays,"Ultimate protection does not trigger a hurt cry");
            p.GetComponent<PlayerUltimate>().enabled=false;yield return null;
            Check(!AudioListener.pause && !flow.Cinematic,"Cancelling the test cinematic restores audio and battle clock");
            Finish();
        }
    }
}
