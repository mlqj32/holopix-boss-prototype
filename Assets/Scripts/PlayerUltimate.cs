using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace FrostForge
{
    [RequireComponent(typeof(PlayerController))]
    public class PlayerUltimate : MonoBehaviour
    {
        public UltimateSettings settings;
        public float Charge {get;private set;}
        public float CooldownRemaining=>Mathf.Max(0,readyAt-Time.time);
        public bool Active {get;private set;}
        public bool Releasing {get;private set;}
        public bool Ready=>settings && Charge>=99.99f && CooldownRemaining<=0 && !Active;
        public int FramesPresented {get;private set;}
        public int CastsCompleted {get;private set;}
        public bool LastVideoFailed {get;private set;}
        public double VideoTime=>preparedPlayback?preparedTime:videoPlayer?videoPlayer.time:0;
        public Texture VideoTexture=>preparedPlayback?picture.texture:videoPlayer?videoPlayer.texture:null;
        public bool Prewarmed=>settings && settings.HasPreparedFrames || warmReady && videoPlayer && videoPlayer.isPrepared;
        public bool UsingPreparedFrames=>preparedPlayback;
        public Texture PresentedTexture=>picture?picture.texture:null;
        public float LastFirstFrameLatency {get;private set;}=-1;
        public float LastCinematicDuration {get;private set;}
        public float AppliedPlaybackSpeed {get;private set;}=1;
        public int VoicePlays {get;private set;}
        public bool VoicePlaying=>voiceAudio && voiceAudio.isPlaying;
        PlayerController owner;
        GameFlow lockedFlow;
        VideoPlayer videoPlayer;
        AudioSource videoAudio,voiceAudio;
        RawImage picture;Text caption;
        GameObject overlay,videoHost;
        RenderTexture target;
        bool acquired,ended,failed,previousAudioPause,warmReady;
        bool preparedPlayback;double preparedTime;
        float readyAt,activatedAt;
        void Awake(){owner=GetComponent<PlayerController>();Charge=settings?settings.startingCharge:100;}
        void Start(){EnsurePresentation();}
        void EnsurePresentation()
        {
            if(!settings)return;
            if(!overlay){MakeOverlay(out picture,out caption);overlay.SetActive(false);}
            if(videoPlayer && videoPlayer.clip!=settings.video)DisposeDecoder();
            if(settings.video && !videoPlayer){MakeVideo(picture);if(!settings.HasPreparedFrames)videoPlayer.Prepare();}
        }
        public void GainCharge(float damage)
        {if(settings)GainChargePoints(damage*settings.chargePerDamage);}
        public void GainChargePoints(float points)
        {if(!Active)Charge=Mathf.Clamp(Charge+Mathf.Max(0,points),0,100);}
        public bool TryActivate()
        {
            var flow=GameFlow.I;
            if(!Ready || !flow || !flow.ControlsEnabled || owner.Dead || !owner.CanStartUltimate)return false;
            if(!flow.BeginCinematic())return false;
            lockedFlow=flow;acquired=true;previousAudioPause=AudioListener.pause;AudioListener.pause=true;
            Charge=0;readyAt=Time.time+settings.cooldown;Active=true;Releasing=false;
            FramesPresented=0;ended=false;failed=false;LastVideoFailed=false;
            activatedAt=Time.realtimeSinceStartup;LastFirstFrameLatency=-1;
            EnsurePresentation();
            preparedPlayback=settings.HasPreparedFrames;preparedTime=0;
            picture.texture=preparedPlayback?settings.preparedFrames[0]:settings.openingFrame;picture.enabled=picture.texture;
            caption.enabled=!picture.enabled;overlay.SetActive(true);
            owner.PrepareUltimate();StartCoroutine(Cast());return true;
        }
        IEnumerator Cast()
        {
            try
            {
                if(preparedPlayback)
                {
                    AppliedPlaybackSpeed=1;PlayVoice();
                    int previous=-1;
                    float duration=Mathf.Max(.1f,settings.targetDuration);
                    while(Time.realtimeSinceStartup-activatedAt<duration)
                    {
                        preparedTime=Time.realtimeSinceStartup-activatedAt;
                        int frame=Mathf.Min(settings.preparedFrames.Length-1,(int)(preparedTime/duration*settings.preparedFrames.Length));
                        if(frame!=previous)
                        {
                            previous=frame;picture.texture=settings.preparedFrames[frame];picture.enabled=true;caption.enabled=false;FramesPresented++;
                            if(LastFirstFrameLatency<0)LastFirstFrameLatency=Time.realtimeSinceStartup-activatedAt;
                        }
                        yield return null;
                    }
                    preparedTime=duration;ended=true;
                }
                else if(settings.video && videoPlayer)
                {
                    float start=Time.realtimeSinceStartup;
                    while(videoPlayer && !videoPlayer.isPrepared && !failed && Time.realtimeSinceStartup-start<settings.prepareTimeout)yield return null;
                    if(videoPlayer && videoPlayer.isPrepared && !failed)
                    {
                        warmReady=false;
                        float ratio=(float)settings.video.length/settings.targetDuration;
                        AppliedPlaybackSpeed=Mathf.Abs(ratio-1)<.03f?1:Mathf.Clamp(ratio,1,3);
                        if(videoPlayer.canSetPlaybackSpeed)videoPlayer.playbackSpeed=AppliedPlaybackSpeed;
                        else AppliedPlaybackSpeed=1;
                        videoAudio.mute=false;
                        PlayVoice();
                        videoPlayer.Play();start=Time.realtimeSinceStartup;
                        float lastProgress=start;long frame=-1;
                        while(!ended && !failed && Time.realtimeSinceStartup-start<settings.playbackSafetyTimeout)
                        {
                            if(videoPlayer.frame!=frame){frame=videoPlayer.frame;lastProgress=Time.realtimeSinceStartup;}
                            // Update the final UI binding on the main loop as well as
                            // frameReady; a missed callback must not leave the poster up.
                            if(videoPlayer.frame>0 && videoPlayer.texture){picture.texture=target;picture.enabled=true;caption.enabled=false;}
                            // A decoder that never delivers frames must not leave the battle permanently frozen.
                            if(Time.realtimeSinceStartup-lastProgress>settings.prepareTimeout)failed=true;
                            yield return null;
                        }
                        if(!ended)failed=true;
                    }
                    else failed=true;
                }
                else failed=true;
                LastVideoFailed=failed;
                if(failed)
                {
                    if(videoPlayer)videoPlayer.Stop();picture.enabled=false;caption.enabled=true;
                    float until=Time.realtimeSinceStartup+settings.fallbackDuration;
                    while(Time.realtimeSinceStartup<until)yield return null;
                }
            }
            finally {LastCinematicDuration=Time.realtimeSinceStartup-activatedAt;ReleasePresentation();}
            if(!owner || owner.Dead || !GameFlow.I || GameFlow.I!=lockedFlow){Active=false;yield break;}
            // Respect a separate menu pause acquired while the video was playing.
            while(GameFlow.I && GameFlow.I.Paused)yield return null;
            if(!GameFlow.I || GameFlow.I.Lost || GameFlow.I.Victorious){Active=false;yield break;}
            Releasing=true;owner.ReleaseUltimate();
            Projectile.ClearHostile();
            var fx=CombatFeedback.I;var color=fx.assets.playerColor;
            fx.Sound(fx.assets.phase,.85f,1.2f);
            for(int wave=0;wave<3;wave++)
            {
                var center=owner.Center;
                fx.Ring(center,5+wave*3,color,.6f);
                fx.Burst(center,Color.Lerp(color,fx.assets.hotColor,wave*.3f),18+wave*8,7+wave*2);
                fx.Slash(center,owner.view.Facing,3);
                foreach(var enemy in FindObjectsByType<CombatActor>(FindObjectsSortMode.None))
                {
                    if(!enemy || enemy.faction!=Faction.Hostile || enemy.Dead || Vector2.Distance(enemy.Center,center)>settings.radius)continue;
                    var delta=enemy.Center-center;float angle=Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg;
                    var beam=fx.Emit(fx.assets.glow,(center+enemy.Center)*.5f,1,color,.32f,Vector2.zero,0,0,true);
                    if(beam){beam.transform.localScale=new Vector3(delta.magnitude+2,wave==2?1.4f:.65f,1);beam.transform.rotation=Quaternion.Euler(0,0,angle);}
                    fx.Ring(enemy.Center,wave==2?5:3,fx.assets.hotColor,.4f);
                    enemy.Receive(new Hit(settings.damage*(wave==2?.5f:.25f),center,9,true,false));
                }
                fx.Sound(wave==2?fx.assets.explosion:fx.assets.impact,wave==2?.85f:.7f,wave==2?.7f:1.15f);
                ArenaCamera.I?.Shake(wave==2?.3f:.16f,.2f);
                yield return new WaitForSeconds(.16f);
            }
            yield return new WaitForSeconds(.22f);
            Releasing=false;Active=false;CastsCompleted++;
        }
        void PlayVoice()
        {if(settings.voice && voiceAudio){voiceAudio.clip=settings.voice;voiceAudio.volume=settings.voiceVolume;voiceAudio.pitch=1;voiceAudio.Play();VoicePlays++;}}
        void MakeOverlay(out RawImage picture,out Text caption)
        {
            overlay=new GameObject("Ultimate • full screen cinematic",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            var canvas=overlay.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=5000;
            var scaler=overlay.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
            var background=new GameObject("Cinematic backdrop",typeof(RectTransform),typeof(Image));background.transform.SetParent(overlay.transform,false);Fill(background.GetComponent<RectTransform>());background.GetComponent<Image>().color=Color.black;
            var image=new GameObject("Video • keeps original aspect ratio",typeof(RectTransform),typeof(RawImage),typeof(AspectRatioFitter));image.transform.SetParent(overlay.transform,false);
            picture=image.GetComponent<RawImage>();picture.color=Color.white;picture.raycastTarget=false;
            // Fill every viewport edge without stretching the character. The source
            // is 7:4, so fitting it inside a 16:9 window used to leave side bars.
            var aspect=image.GetComponent<AspectRatioFitter>();aspect.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;
            aspect.aspectRatio=settings.video && settings.video.height>0?(float)settings.video.width/settings.video.height:16f/9;
            var title=new GameObject("Cut-in title",typeof(RectTransform),typeof(Text));title.transform.SetParent(overlay.transform,false);Fill(title.GetComponent<RectTransform>());
            caption=title.GetComponent<Text>();caption.font=settings.font;caption.fontSize=62;caption.alignment=TextAnchor.MiddleCenter;caption.color=new Color(1,.84f,.66f);caption.text=settings.displayName;caption.raycastTarget=false;
            foreach(var node in overlay.GetComponentsInChildren<Transform>(true))node.gameObject.layer=5;
        }
        static void Fill(RectTransform rect){rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=Vector2.zero;rect.offsetMax=Vector2.zero;}
        void MakeVideo(RawImage picture)
        {
            videoHost=new GameObject("Ultimate • unscaled video and audio");videoHost.transform.SetParent(transform,false);
            videoAudio=videoHost.AddComponent<AudioSource>();videoAudio.ignoreListenerPause=true;videoAudio.spatialBlend=0;videoAudio.volume=settings.videoVolume;videoAudio.playOnAwake=false;
            videoAudio.mute=true;
            voiceAudio=videoHost.AddComponent<AudioSource>();voiceAudio.ignoreListenerPause=true;voiceAudio.spatialBlend=0;voiceAudio.playOnAwake=false;
            videoPlayer=videoHost.AddComponent<VideoPlayer>();videoPlayer.playOnAwake=false;videoPlayer.source=VideoSource.VideoClip;videoPlayer.clip=settings.video;videoPlayer.isLooping=false;
            // Preserve the opening pose even if the native decoder needs a slow warm-up.
            videoPlayer.timeUpdateMode=VideoTimeUpdateMode.UnscaledGameTime;videoPlayer.waitForFirstFrame=true;videoPlayer.skipOnDrop=true;videoPlayer.sendFrameReadyEvents=true;
            bool hasVideoAudio=settings.videoVolume>0 && settings.video.audioTrackCount>0;
            videoPlayer.audioOutputMode=hasVideoAudio?VideoAudioOutputMode.AudioSource:VideoAudioOutputMode.None;
            if(hasVideoAudio){videoPlayer.controlledAudioTrackCount=1;videoPlayer.EnableAudioTrack(0,true);videoPlayer.SetTargetAudioSource(0,videoAudio);}
            int width=(int)settings.video.width,height=(int)settings.video.height;
            float shrink=Mathf.Min(1,1920f/Mathf.Max(1,width));width=Mathf.Max(2,Mathf.RoundToInt(width*shrink));height=Mathf.Max(2,Mathf.RoundToInt(height*shrink));
            target=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32);target.Create();
            var active=RenderTexture.active;RenderTexture.active=target;GL.Clear(true,true,Color.black);RenderTexture.active=active;
            videoPlayer.renderMode=VideoRenderMode.RenderTexture;videoPlayer.targetTexture=target;picture.texture=target;
            videoPlayer.loopPointReached+=OnEnded;videoPlayer.errorReceived+=OnError;videoPlayer.frameReady+=OnFrame;
            videoPlayer.prepareCompleted+=OnPrepared;
        }
        void OnPrepared(VideoPlayer sender){warmReady=true;}
        void PrimeFirstFrame()
        {
            if(!videoPlayer)return;
            // Prepare in the background without Play/Pause in frameReady. Pausing
            // inside that native callback can stall the next playback until EOF.
            warmReady=false;videoAudio.mute=true;
            videoPlayer.Stop();videoPlayer.Prepare();
        }
        void OnEnded(VideoPlayer sender){if(acquired)ended=true;}
        void OnFrame(VideoPlayer sender,long frame)
        {
            if(!acquired)return;
            FramesPresented++;picture.texture=target;picture.enabled=true;caption.enabled=false;
            if(LastFirstFrameLatency<0)LastFirstFrameLatency=Time.realtimeSinceStartup-activatedAt;
        }
        void OnError(VideoPlayer sender,string message){failed=true;Debug.LogWarning("Ultimate video fallback: "+message);}
        void ReleasePresentation()
        {
            if(voiceAudio)voiceAudio.Stop();
            if(videoAudio)videoAudio.mute=true;
            if(overlay)overlay.SetActive(false);
            if(acquired)
            {acquired=false;AudioListener.pause=previousAudioPause;if(lockedFlow && GameFlow.I==lockedFlow)lockedFlow.EndCinematic();}
            if(isActiveAndEnabled && videoPlayer && settings && !settings.HasPreparedFrames && videoPlayer.clip==settings.video)PrimeFirstFrame();
        }
        void DisposeDecoder()
        {
            warmReady=false;
            if(videoPlayer)
            {videoPlayer.loopPointReached-=OnEnded;videoPlayer.errorReceived-=OnError;videoPlayer.frameReady-=OnFrame;videoPlayer.prepareCompleted-=OnPrepared;videoPlayer.Stop();videoPlayer.targetTexture=null;}
            if(videoAudio)videoAudio.Stop();if(voiceAudio)voiceAudio.Stop();
            if(videoHost){Destroy(videoHost);videoHost=null;}videoPlayer=null;videoAudio=null;voiceAudio=null;
            if(target){target.Release();Destroy(target);target=null;}
        }
        void OnDisable()
        {StopAllCoroutines();ReleasePresentation();DisposeDecoder();if(overlay){Destroy(overlay);overlay=null;}Active=false;Releasing=false;}
    }
}
