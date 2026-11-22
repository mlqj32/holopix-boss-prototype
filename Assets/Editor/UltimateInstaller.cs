using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Video;

namespace FrostForge.Editor
{
    public static class UltimateInstaller
    {
        public const string SettingsPath="Assets/Data/Ultimate.asset";
        [MenuItem("霜炉工坊/接入或定位大招配置")]
        public static void Install()
        {
            if(EditorApplication.isPlaying)throw new Exception("Exit Play mode before installing ultimate.");
            var settings=AssetDatabase.LoadAssetAtPath<UltimateSettings>(SettingsPath);
            if(!settings)
            {
                settings=ScriptableObject.CreateInstance<UltimateSettings>();
                settings.video=AssetDatabase.LoadAssetAtPath<VideoClip>("Assets/Video/RoviUltimatePlaceholder.mp4");
                settings.font=AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/UI/Dialogue.ttf");
                AssetDatabase.CreateAsset(settings,SettingsPath);
            }
            if(!settings.video)throw new Exception("Missing ultimate placeholder VideoClip.");
            var visuals=AssetDatabase.LoadAssetAtPath<ActorVisuals>("Assets/Data/RoviVisuals.asset");
            if(!visuals.animations.Any(s=>s.state=="Ultimate"))
            {
                var clip=UnityEngine.Object.Instantiate(visuals.animations.First(s=>s.state=="Shoot").clip);clip.name="Rovi_Ultimate";
                var clipSettings=AnimationUtility.GetAnimationClipSettings(clip);clipSettings.loopTime=false;AnimationUtility.SetAnimationClipSettings(clip,clipSettings);
                AssetDatabase.CreateAsset(clip,"Assets/Animation/Player_Ultimate.anim");
                var state=((AnimatorController)visuals.controller).layers[0].stateMachine.AddState("Ultimate",new Vector3(250,350));state.motion=clip;state.writeDefaultValues=false;
                visuals.animations=visuals.animations.Concat(new[]{new AnimationSlot{state="Ultimate",clip=clip}}).ToArray();EditorUtility.SetDirty(visuals);EditorUtility.SetDirty(visuals.controller);
            }
            EditorSceneManager.OpenScene(PrototypeBuilder.ScenePath);
            foreach(var player in UnityEngine.Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
            {
                var ultimate=player.GetComponent<PlayerUltimate>();if(!ultimate)ultimate=player.gameObject.AddComponent<PlayerUltimate>();ultimate.settings=settings;EditorUtility.SetDirty(ultimate);
            }
            if(!UnityEngine.Object.FindFirstObjectByType<UltimateVerification>())new GameObject("Opt-in ultimate regression runner",typeof(UltimateVerification));
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),PrototypeBuilder.ScenePath);
            var prefab=PrefabUtility.LoadPrefabContents("Assets/Prefabs/Rovi.prefab");
            try
            {
                var ultimate=prefab.GetComponent<PlayerUltimate>();if(!ultimate)ultimate=prefab.AddComponent<PlayerUltimate>();ultimate.settings=settings;
                PrefabUtility.SaveAsPrefabAsset(prefab,"Assets/Prefabs/Rovi.prefab");
            }
            finally {PrefabUtility.UnloadPrefabContents(prefab);}
            AssetDatabase.SaveAssets();Selection.activeObject=settings;Validate();Debug.Log("FROSTFORGE_ULTIMATE_INSTALLED");
        }
        public static void Validate()
        {
            var settings=AssetDatabase.LoadAssetAtPath<UltimateSettings>(SettingsPath);
            if(!settings || !settings.video || settings.video.width==0 || settings.video.length<.1)throw new Exception("Ultimate VideoClip is missing or empty");
            var profile=AssetDatabase.LoadAssetAtPath<ActorVisuals>("Assets/Data/RoviVisuals.asset");
            if(!profile.animations.Any(s=>s.state=="Ultimate" && s.clip))throw new Exception("Missing Ultimate animation state");
            Directory.CreateDirectory("Logs");File.WriteAllText("Logs/ultimate-assets.txt",$"PASS: full-screen VideoClip {settings.video.width}x{settings.video.height}, {settings.video.length:F2}s; Ultimate animation and settings valid.");
        }
        public static void InstallAndBuild(){Install();PrototypeBuilder.Build();}
    }
}
