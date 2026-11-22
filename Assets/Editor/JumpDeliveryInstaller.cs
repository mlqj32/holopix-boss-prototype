using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FrostForge.Editor
{
    // Retain the old menu while preserving authored airborne frame timings.
    public static class JumpDeliveryInstaller
    {
        [Serializable] class Manifest { public Entry[] animations; }
        [Serializable] class Entry {public string actor,state;public string[] frames;public float fps;}
        [MenuItem("霜炉工坊/接入跳跃落地动画并构建")]
        public static void ImportAndBuild()
        {
            if(EditorApplication.isPlaying)throw new Exception("Exit Play mode first.");
            AssetDatabase.Refresh();
            var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText("Assets/Art/Imported/HolopixDelivery/delivery-manifest.json"));
            var profile=AssetDatabase.LoadAssetAtPath<ActorVisuals>("Assets/Data/RoviVisuals.asset");
            var entries=manifest.animations.Where(e=>e.actor=="Rovi" && e.state=="Land").ToArray();
            if(entries.Length!=1)throw new Exception("Expected one Land delivery.");
            foreach(var entry in entries)
            {
                var sprites=entry.frames.Select(path=>
                {
                    var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                    importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
                    importer.spritePixelsPerUnit=240;importer.alphaIsTransparency=true;importer.mipmapEnabled=false;
                    importer.filterMode=FilterMode.Bilinear;importer.textureCompression=TextureImporterCompression.Uncompressed;
                    var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);
                    settings.spriteAlignment=(int)SpriteAlignment.Custom;settings.spritePivot=new Vector2(.5f,8f/512);
                    settings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(settings);importer.SaveAndReimport();
                    return AssetDatabase.LoadAssetAtPath<Sprite>(path);
                }).ToArray();
                var clip=ReplacementWindow.CreateClip("Holopix_Rovi_"+entry.state,sprites,entry.fps,false,"Assets/Animation/Holopix_Rovi_"+entry.state+".anim");
                ReplacementWindow.AssignClip(profile,entry.state,clip);
                Debug.Log($"JUMP_DELIVERY {entry.state}: {sprites.Length} supplied frames; {clip.length:F3}s");
            }
            AssetDatabase.SaveAssets();AirMotionInstaller.ImportAndBuild();
        }
    }
}
