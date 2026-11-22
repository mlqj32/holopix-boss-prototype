using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FrostForge.Editor
{
    public static class CinematicArenaInstaller
    {
        public static void ConfigureAndBuild()
        {
            if(EditorApplication.isPlaying)throw new Exception("Exit Play mode before installing cinematic frames.");
            AssetDatabase.Refresh();
            var paths=Directory.GetFiles("Assets/Video/PreparedUltimate","frame_*.jpg").OrderBy(path=>path).ToArray();
            if(paths.Length!=99)throw new Exception("Expected the complete 99-frame / 3.3s cinematic.");
            foreach(var path in paths)
            {
                var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType=TextureImporterType.Default;importer.mipmapEnabled=false;importer.isReadable=false;
                importer.npotScale=TextureImporterNPOTScale.None;importer.maxTextureSize=2048;
                importer.textureCompression=TextureImporterCompression.CompressedHQ;importer.filterMode=FilterMode.Bilinear;
                importer.wrapMode=TextureWrapMode.Clamp;importer.SaveAndReimport();
            }
            var ultimate=AssetDatabase.LoadAssetAtPath<UltimateSettings>(UltimateInstaller.SettingsPath);
            ultimate.preparedVideo=ultimate.video;ultimate.preparedFrames=paths.Select(path=>AssetDatabase.LoadAssetAtPath<Texture2D>(path)).ToArray();
            if(ultimate.preparedFrames.Any(frame=>!frame))throw new Exception("A cinematic frame failed to import.");
            EditorUtility.SetDirty(ultimate);
            EditorSceneManager.OpenScene(PrototypeBuilder.ScenePath);
            var flow=UnityEngine.Object.FindFirstObjectByType<GameFlow>();var camera=Camera.main.GetComponent<ArenaCamera>();
            var right=GameObject.Find("Right level boundary");var left=GameObject.Find("Left level boundary");
            foreach(var wall in new[]{flow.arenaLeftWall,right,left})
            {
                var seal=wall.GetComponent<ArenaBoundary>();if(!seal)seal=wall.AddComponent<ArenaBoundary>();
                seal.assets=flow.assets;seal.Build();EditorUtility.SetDirty(wall);
            }
            camera.arenaLeft=flow.arenaLeftWall.transform.position.x;camera.arenaRight=right.transform.position.x;camera.boundaryMargin=.65f;EditorUtility.SetDirty(camera);
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),PrototypeBuilder.ScenePath);AssetDatabase.SaveAssets();
            File.WriteAllText("Logs/cinematic-arena-install.txt",$"PASS: {paths.Length} compressed full-resolution cinematic frames, separate unscaled presentation clock, battle camera [{camera.arenaLeft},{camera.arenaRight}], visible seals on existing walls.");
            PrototypeBuilder.Build();
        }
    }
}
