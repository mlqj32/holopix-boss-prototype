using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FrostForge.Editor
{
    // Targeted presentation import; deliberately does not regenerate scenes or controllers.
    public static class CombatPolishInstaller
    {
        const string UI="Assets/Art/UI/Polished/", FX="Assets/Art/Effects/Polished/";
        static Sprite Import(string path,bool effect=false,bool sliced=false)
        {
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
            importer.spritePixelsPerUnit=effect?512:100;importer.alphaIsTransparency=true;importer.mipmapEnabled=false;
            importer.filterMode=FilterMode.Bilinear;importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.spriteBorder=sliced?new Vector4(16,16,16,16):Vector4.zero;
            var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);
            settings.spriteAlignment=(int)SpriteAlignment.Center;settings.spriteMeshType=SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        public static void ConfigureAndBuild()
        {
            if(EditorApplication.isPlaying)throw new Exception("Exit Play mode first.");
            AssetDatabase.Refresh();
            var assets=AssetDatabase.LoadAssetAtPath<PrototypeAssets>("Assets/Data/Presentation.asset");
            assets.uiFont=AssetDatabase.LoadAssetAtPath<Font>(UI+"NotoSansCJKsc-Regular.otf");
            assets.uiPanel=Import(UI+"Panel.png",false,true);assets.uiSkillCard=assets.uiPanel;
            assets.uiWhite=Import(UI+"White.png");assets.uiDial=Import(UI+"Dial.png");assets.uiPortrait=Import(UI+"RoviBadge.png");
            assets.meleeIcon=Import(UI+"Melee.png");assets.rangedIcon=Import(UI+"Ranged.png");assets.chargedIcon=Import(UI+"Charged.png");
            assets.dashIcon=Import(UI+"Dash.png");assets.ultimateIcon=Import(UI+"Ultimate.png");
            foreach(string key in new[]{"slash","ring","muzzle","shard"})
            {
                string folder=FX+char.ToUpperInvariant(key[0])+key.Substring(1);
                var frames=Directory.GetFiles(folder,"frame_*.png").OrderBy(p=>p).Select(p=>Import(p.Replace('\\','/'),true)).ToArray();
                ReplacementWindow.AssignEffectFrames(assets,key,frames);
            }
            EditorUtility.SetDirty(assets);
            var ultimate=AssetDatabase.LoadAssetAtPath<UltimateSettings>(UltimateInstaller.SettingsPath);
            ultimate.cooldown=12;ultimate.chargePerDamage=.32f;ultimate.font=assets.uiFont;EditorUtility.SetDirty(ultimate);
            AssetDatabase.SaveAssets();PrototypeBuilder.Build();
        }
    }
}
