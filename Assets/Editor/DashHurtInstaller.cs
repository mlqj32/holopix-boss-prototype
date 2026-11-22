using UnityEditor;
using UnityEngine;

namespace FrostForge.Editor
{
    public static class DashHurtInstaller
    {
        public static void ConfigureAndBuild()
        {
            AssetDatabase.Refresh();
            const string path="Assets/Audio/Imported/RoviHurtVoice.wav";
            var importer=(AudioImporter)AssetImporter.GetAtPath(path);
            var settings=importer.defaultSampleSettings;settings.loadType=AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat=AudioCompressionFormat.PCM;settings.preloadAudioData=true;
            importer.defaultSampleSettings=settings;importer.loadInBackground=false;importer.SaveAndReimport();
            var assets=AssetDatabase.LoadAssetAtPath<PrototypeAssets>("Assets/Data/Presentation.asset");
            assets.playerHurtVoice=AssetDatabase.LoadAssetAtPath<AudioClip>(path);assets.playerHurtVoiceVolume=.85f;
            EditorUtility.SetDirty(assets);AssetDatabase.SaveAssets();PrototypeBuilder.Build();
        }
    }
}
