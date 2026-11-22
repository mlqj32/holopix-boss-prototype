using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FrostForge.Editor
{
    public static class ExperienceUpdateInstaller
    {
        public static void ConfigureAndBuild()
        {
            if(EditorApplication.isPlaying)throw new Exception("Exit Play mode before configuring presentation.");
            AssetDatabase.Refresh();
            ConfigureAudio("Assets/Audio/Imported/IceMirrorEcho.mp3",AudioClipLoadType.Streaming,false);
            ConfigureAudio("Assets/Audio/Imported/RoviUltimateVoice.wav",AudioClipLoadType.DecompressOnLoad,true);
            var assets=AssetDatabase.LoadAssetAtPath<PrototypeAssets>("Assets/Data/Presentation.asset");
            assets.backgroundMusic=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Imported/IceMirrorEcho.mp3");assets.musicVolume=.4f;EditorUtility.SetDirty(assets);
            var ultimate=AssetDatabase.LoadAssetAtPath<UltimateSettings>(UltimateInstaller.SettingsPath);
            ultimate.video=AssetDatabase.LoadAssetAtPath<UnityEngine.Video.VideoClip>("Assets/Video/RoviUltimateFast.mp4");
            ultimate.targetDuration=3.3f;ultimate.voice=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Imported/RoviUltimateVoice.wav");ultimate.voiceVolume=.95f;
            // Use the supplied BGM and voice, avoiding a second soundtrack baked into the AI video.
            ultimate.videoVolume=0;
            var poster=(TextureImporter)AssetImporter.GetAtPath("Assets/Video/RoviUltimateOpening.png");
            poster.textureType=TextureImporterType.Default;poster.mipmapEnabled=false;poster.maxTextureSize=2048;poster.textureCompression=TextureImporterCompression.Uncompressed;poster.SaveAndReimport();
            ultimate.openingFrame=AssetDatabase.LoadAssetAtPath<Texture2D>(poster.assetPath);EditorUtility.SetDirty(ultimate);
            var visuals=assets.player;
            var clip=visuals.animations.First(slot=>slot.state=="Shoot").clip;
            var curve=AnimationUtility.GetObjectReferenceCurve(clip,AnimationUtility.GetObjectReferenceCurveBindings(clip).First());
            var sprites=curve.Select(key=>key.value as Sprite).Distinct().ToArray();
            Vector2[] palms={new(397,157),new(397,157),new(397,157),new(397,157),new(350,151)};
            visuals.rangedMuzzles=sprites.Select((sprite,index)=>new SpriteAnchor{
                sprite=sprite,localPosition=new Vector2((palms[index].x-sprite.pivot.x)/sprite.pixelsPerUnit,
                    (sprite.rect.height-palms[index].y-sprite.pivot.y)/sprite.pixelsPerUnit)}).ToArray();
            EditorUtility.SetDirty(visuals);
            PlayerSettings.fullScreenMode=FullScreenMode.FullScreenWindow;PlayerSettings.defaultIsNativeResolution=true;
            // One owner for Alt+Enter: avoid the engine and our handler toggling twice.
            PlayerSettings.resizableWindow=true;PlayerSettings.allowFullscreenSwitch=false;
            EditorSceneManager.OpenScene(PrototypeBuilder.ScenePath);
            var camera=UnityEngine.Object.FindFirstObjectByType<ArenaCamera>();
            camera.horizontalDeadZone=1.25f;camera.followDamping=.3f;camera.battleOrthoSize=6.5f;EditorUtility.SetDirty(camera);
            var backdrop=UnityEngine.Object.FindFirstObjectByType<PaintedArenaBackdrop>();
            backdrop.worldWidth=42;backdrop.anchorX=11;backdrop.Align(Camera.main);EditorUtility.SetDirty(backdrop);
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),PrototypeBuilder.ScenePath);
            File.WriteAllText("Logs/experience-install.txt",$"Configured: borderless/fullscreen shortcuts, 5 palm anchors, world-anchored painted floor, player camera deadzone, streaming {assets.backgroundMusic.name}, {ultimate.voice.length:F2}s natural-speed voice, {ultimate.targetDuration:F2}s cinematic, prewarmed video/poster.");
            PrototypeBuilder.Build();
        }
        static void ConfigureAudio(string path,AudioClipLoadType loadType,bool preload)
        {
            var importer=(AudioImporter)AssetImporter.GetAtPath(path);
            var settings=importer.defaultSampleSettings;settings.loadType=loadType;
            settings.compressionFormat=loadType==AudioClipLoadType.Streaming?AudioCompressionFormat.Vorbis:AudioCompressionFormat.PCM;settings.quality=.85f;
            settings.preloadAudioData=preload;importer.defaultSampleSettings=settings;importer.loadInBackground=loadType==AudioClipLoadType.Streaming;importer.SaveAndReimport();
        }
    }
}
