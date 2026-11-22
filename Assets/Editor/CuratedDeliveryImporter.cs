using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.Video;

namespace FrostForge.Editor
{
    public static class CuratedDeliveryImporter
    {
        const string Root="Assets/Art/Imported/HolopixDelivery/";
        [Serializable] class Manifest {public Entry[] animations;public string background,video;public float groundLineFromTop;}
        [Serializable] class Entry {public string actor,state;public string[] frames;public float fps,ppu;public bool loop,playerPivot;}
        [MenuItem("霜炉工坊/接入已筛选的Holopix交付素材")]
        public static void Import()
        {
            if(EditorApplication.isPlaying)throw new Exception("Exit Play mode before importing delivery.");
            var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText(Root+"delivery-manifest.json"));
            AssetDatabase.Refresh();
            var log=new List<string>();
            foreach(var entry in manifest.animations)
            {
                var profile=AssetDatabase.LoadAssetAtPath<ActorVisuals>("Assets/Data/"+entry.actor+"Visuals.asset");
                var frames=entry.frames.Select(path=>ImportSprite(path,entry.ppu,entry.playerPivot?new Vector2(.5f,8f/512):new Vector2(.5f,.5f))).ToArray();
                string path="Assets/Animation/Holopix_"+entry.actor+"_"+entry.state+".anim";
                var clip=ReplacementWindow.CreateClip("Holopix_"+entry.actor+"_"+entry.state,frames,entry.fps,entry.loop,path);
                ReplacementWindow.AssignClip(profile,entry.state,clip);
                profile.scale=1;profile.offset=Vector2.zero;profile.sourceFacesRight=true;EditorUtility.SetDirty(profile);
                log.Add($"{entry.actor}/{entry.state}: {frames.Length} frames; {entry.fps:F2} fps; loop={entry.loop}");
            }
            var assets=AssetDatabase.LoadAssetAtPath<PrototypeAssets>("Assets/Data/Presentation.asset");
            assets.arenaBackground=ImportSprite(manifest.background,100,new Vector2(.5f,.5f),4096);
            assets.arenaGroundLineFromTop=manifest.groundLineFromTop;
            assets.player.portrait=ImportSprite(Root+"RoviPortrait.png",240,new Vector2(.5f,0));
            EditorUtility.SetDirty(assets);EditorUtility.SetDirty(assets.player);
            var ultimate=AssetDatabase.LoadAssetAtPath<UltimateSettings>(UltimateInstaller.SettingsPath);
            ultimate.video=AssetDatabase.LoadAssetAtPath<VideoClip>(manifest.video);
            if(!ultimate.video)throw new Exception("New ultimate video failed to import.");
            EditorUtility.SetDirty(ultimate);
            if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path!=PrototypeBuilder.ScenePath)
                EditorSceneManager.OpenScene(PrototypeBuilder.ScenePath);
            var environment=UnityEngine.Object.FindFirstObjectByType<EnvironmentPresentation>();
            var ground=environment.ground;ground.ClearAllTiles();
            const string floorPath="Assets/Data/TransparentPaintedFloor.asset";
            var tile=AssetDatabase.LoadAssetAtPath<Tile>(floorPath);
            if(!tile){tile=ScriptableObject.CreateInstance<Tile>();AssetDatabase.CreateAsset(tile,floorPath);}
            tile.name="Transparent painted floor • collision only";tile.sprite=null;tile.colliderType=Tile.ColliderType.Grid;
            tile.color=Color.clear;tile.transform=Matrix4x4.identity;EditorUtility.SetDirty(tile);
            for(int x=-28;x<=27;x++)for(int y=-5;y<=-2;y++)ground.SetTile(new Vector3Int(x,y),tile);
            ground.GetComponent<TilemapRenderer>().enabled=false;
            ground.RefreshAllTiles();ground.GetComponent<TilemapCollider2D>().ProcessTilemapChanges();ground.GetComponent<CompositeCollider2D>().GenerateGeometry();
            environment.platforms.ClearAllTiles();environment.platforms.gameObject.SetActive(false);
            foreach(var renderer in UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
                if(renderer.name.StartsWith("Sky •") || renderer.name.StartsWith("Workshop •") || renderer.name.StartsWith("Pipes •") || renderer.name=="Floor glow" || renderer.name=="Reactor sigil")renderer.enabled=false;
            var backdrop=UnityEngine.Object.FindFirstObjectByType<PaintedArenaBackdrop>();
            if(!backdrop)
            {
                var go=new GameObject("Holopix • painted BOSS arena / registered ground");
                backdrop=go.AddComponent<PaintedArenaBackdrop>();backdrop.image=go.AddComponent<SpriteRenderer>();
            }
            backdrop.assets=assets;backdrop.floorY=-1;backdrop.image.sortingOrder=-60;backdrop.Align(Camera.main);
            foreach(var view in UnityEngine.Object.FindObjectsByType<ActorPresentation>(FindObjectsSortMode.None))UpdateView(view);
            foreach(string path in new[]{"Assets/Prefabs/Rovi.prefab","Assets/Prefabs/Guardian.prefab","Assets/Prefabs/Sentry.prefab"})
            {
                var prefab=PrefabUtility.LoadPrefabContents(path);
                try{UpdateView(prefab.GetComponent<ActorPresentation>());PrefabUtility.SaveAsPrefabAsset(prefab,path);}
                finally{PrefabUtility.UnloadPrefabContents(prefab);}
            }
            EditorUtility.SetDirty(environment);EditorUtility.SetDirty(backdrop);
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),PrototypeBuilder.ScenePath);
            log.Add($"Ultimate: {ultimate.video.name}, {ultimate.video.length:F3}s, audio tracks={ultimate.video.audioTrackCount}");
            log.Add("Painted background: full resolution, preserved aspect; registered to y=-1 transparent native Tilemap floor.");
            log.Add("Old floating platforms removed; original source ZIPs and LuoWei project unchanged.");
            File.WriteAllLines("Logs/holopix-delivery-import.txt",log);PrototypeBuilder.Validate();
            Debug.Log("FROSTFORGE_HOLOPIX_DELIVERY_IMPORTED");
        }
        static void UpdateView(ActorPresentation view)
        {
            if(!view || !view.visuals)return;
            view.ApplyProfile();
            var clip=view.visuals.animations.First(slot=>slot.state=="Idle").clip;
            var binding=AnimationUtility.GetObjectReferenceCurveBindings(clip).First();
            view.renderer2d.sprite=(Sprite)AnimationUtility.GetObjectReferenceCurve(clip,binding)[0].value;
            EditorUtility.SetDirty(view);EditorUtility.SetDirty(view.renderer2d);EditorUtility.SetDirty(view.transform);
        }
        static Sprite ImportSprite(string path,float ppu,Vector2 pivot,int maxSize=2048)
        {
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            if(!importer)throw new Exception("Missing texture "+path);
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
            importer.spritePixelsPerUnit=ppu;importer.alphaIsTransparency=true;importer.mipmapEnabled=false;
            importer.filterMode=FilterMode.Bilinear;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=maxSize;
            var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);
            settings.spriteAlignment=(int)SpriteAlignment.Custom;settings.spritePivot=pivot;settings.spriteMeshType=SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        [MenuItem("霜炉工坊/接入交付素材并构建试玩版")]
        public static void ImportAndBuild(){Import();PrototypeBuilder.Build();}

        // Animation-only delivery must not rebuild or rearrange the user's scene.
        public static void ImportAnimationUpdateAndBuild()
        {
            var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText(Root+"delivery-manifest.json"));
            AssetDatabase.Refresh();var log=new List<string>();
            foreach(var entry in manifest.animations.Where(e=>e.actor=="Sentry" || e.actor=="Guardian" && e.state=="Cast"))
            {
                var profile=AssetDatabase.LoadAssetAtPath<ActorVisuals>("Assets/Data/"+entry.actor+"Visuals.asset");
                var frames=entry.frames.Select(path=>ImportSprite(path,entry.ppu,new Vector2(.5f,.5f))).ToArray();
                string path="Assets/Animation/Holopix_"+entry.actor+"_"+entry.state+".anim";
                var clip=ReplacementWindow.CreateClip("Holopix_"+entry.actor+"_"+entry.state,frames,entry.fps,entry.loop,path);
                ReplacementWindow.AssignClip(profile,entry.state,clip);
                profile.scale=1;profile.offset=Vector2.zero;profile.sourceFacesRight=true;EditorUtility.SetDirty(profile);
                log.Add($"{entry.actor}/{entry.state}: {frames.Length} frames, {clip.length:F3}s, loop={entry.loop}");
            }
            EditorSceneManager.OpenScene(PrototypeBuilder.ScenePath);
            foreach(var view in UnityEngine.Object.FindObjectsByType<ActorPresentation>(FindObjectsSortMode.None))UpdateView(view);
            foreach(string path in new[]{"Assets/Prefabs/Guardian.prefab","Assets/Prefabs/Sentry.prefab"})
            {
                var prefab=PrefabUtility.LoadPrefabContents(path);
                try{UpdateView(prefab.GetComponent<ActorPresentation>());PrefabUtility.SaveAsPrefabAsset(prefab,path);}
                finally{PrefabUtility.UnloadPrefabContents(prefab);}
            }
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),PrototypeBuilder.ScenePath);
            File.WriteAllLines("Logs/new-animation-import.txt",log);PrototypeBuilder.Build();
        }
    }
}
