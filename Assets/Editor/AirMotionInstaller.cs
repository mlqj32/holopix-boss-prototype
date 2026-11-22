using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FrostForge.Editor
{
    public static class AirMotionInstaller
    {
        [Serializable] class Manifest {public Entry[] animations;}
        [Serializable] class Entry {public string actor,state;public string[] frames;public float[] frameTimes;public float fps,duration;public bool loop;}
        [MenuItem("霜炉工坊/接入完整空中动作并构建")]
        public static void ImportAndBuild()
        {
            if(EditorApplication.isPlaying)throw new Exception("Exit Play mode first.");
            AssetDatabase.Refresh();
            var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText("Assets/Art/Imported/HolopixDelivery/delivery-manifest.json"));
            var states=new[]{"Jump","Apex","Fall","FallLoop"};
            var entries=manifest.animations.Where(e=>e.actor=="Rovi" && states.Contains(e.state)).ToArray();
            if(entries.Length!=4)throw new Exception("Expected four airborne motion clips.");
            var profile=AssetDatabase.LoadAssetAtPath<ActorVisuals>("Assets/Data/RoviVisuals.asset");
            foreach(var entry in entries)
            {
                if(entry.frames.Length<8)throw new Exception("Air motion must contain unique moving poses: "+entry.state);
                var sprites=entry.frames.Select(path=>
                {
                    var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                    importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.spritePixelsPerUnit=240;
                    importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.filterMode=FilterMode.Bilinear;importer.textureCompression=TextureImporterCompression.Uncompressed;
                    var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);
                    settings.spriteAlignment=(int)SpriteAlignment.Custom;settings.spritePivot=new Vector2(.5f,8f/512);settings.spriteMeshType=SpriteMeshType.FullRect;
                    importer.SetTextureSettings(settings);importer.SaveAndReimport();return AssetDatabase.LoadAssetAtPath<Sprite>(path);
                }).ToArray();
                string path="Assets/Animation/Holopix_Rovi_"+entry.state+".anim";
                var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if(!clip){clip=new AnimationClip();AssetDatabase.CreateAsset(clip,path);}
                clip.name="Holopix_Rovi_"+entry.state;clip.frameRate=entry.fps;
                bool timed=entry.frameTimes!=null && entry.frameTimes.Length==sprites.Length;
                if(timed && (entry.frameTimes[0]!=0 || entry.frameTimes.Last()>=entry.duration || entry.frameTimes.Skip(1).Where((t,i)=>t<=entry.frameTimes[i]).Any()))
                    throw new Exception("Invalid authored animation timings: "+entry.state);
                var keys=sprites.Select((sprite,i)=>new ObjectReferenceKeyframe{time=timed?entry.frameTimes[i]:i/entry.fps,value=sprite}).ToArray();
                AnimationUtility.SetObjectReferenceCurve(clip,new EditorCurveBinding{path="",type=typeof(SpriteRenderer),propertyName="m_Sprite"},keys);
                var clipSettings=AnimationUtility.GetAnimationClipSettings(clip);clipSettings.startTime=0;clipSettings.stopTime=entry.duration;clipSettings.loopTime=entry.loop;
                AnimationUtility.SetAnimationClipSettings(clip,clipSettings);AnimationUtility.SetAnimationEvents(clip,Array.Empty<AnimationEvent>());
                EditorUtility.SetDirty(clip);ReplacementWindow.AssignClip(profile,entry.state,clip);
                Debug.Log($"AIR_MOTION {entry.state}: {sprites.Length} frames; duration={clip.length:F3}; loop={entry.loop}");
            }
            AssetDatabase.SaveAssets();PrototypeBuilder.Build();
        }
    }
}
