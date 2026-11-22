using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FrostForge.Editor
{
    public static class MeleePalmInstaller
    {
        [MenuItem("霜炉工坊/配置近战手掌锚点")]
        public static void Configure()
        {
            if(EditorApplication.isPlaying)throw new Exception("Exit Play mode before configuring palm anchors.");
            var visuals=AssetDatabase.LoadAssetAtPath<ActorVisuals>("Assets/Data/RoviVisuals.asset");
            // Pixel coordinates from the curated 512x512 frames, measured from top left.
            Vector2[][] points={
                new Vector2[]{new(318,171),new(276,184),new(295,178),new(399,155),new(410,169),new(409,169),new(371,168),new(354,183)},
                new Vector2[]{new(328,190),new(329,190),new(382,181),new(424,184),new(449,184),new(453,187),new(452,187),new(421,176),new(328,190)},
                new Vector2[]{new(209,266),new(203,264),new(208,271),new(411,180),new(387,77),new(369,78),new(380,83),new(385,84),new(380,88),new(229,276),new(225,275),new(227,276)}
            };
            var anchors=new System.Collections.Generic.List<SpriteAnchor>();
            for(int combo=1;combo<=3;combo++)
            {
                var clip=visuals.animations.First(slot=>slot.state=="Melee"+combo).clip;
                var binding=AnimationUtility.GetObjectReferenceCurveBindings(clip).First();
                var sprites=AnimationUtility.GetObjectReferenceCurve(clip,binding).Select(key=>key.value as Sprite).Distinct().ToArray();
                var palms=points[combo-1];
                if(sprites.Length!=palms.Length)throw new Exception($"Melee{combo}: expected {palms.Length} curated frames, got {sprites.Length}. Review palm coordinates after replacing art.");
                for(int i=0;i<sprites.Length;i++)
                {
                    var sprite=sprites[i];var pixel=palms[i];
                    anchors.Add(new SpriteAnchor{sprite=sprite,localPosition=new Vector2((pixel.x-sprite.pivot.x)/sprite.pixelsPerUnit,(sprite.rect.height-pixel.y-sprite.pivot.y)/sprite.pixelsPerUnit)});
                }
            }
            visuals.meleePalms=anchors.ToArray();EditorUtility.SetDirty(visuals);AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Logs");File.WriteAllText("Logs/melee-palm-install.txt",$"PASS: {anchors.Count} per-frame palm anchors across all three melee combos; damage/hitbox settings unchanged.");
            Debug.Log("FROSTFORGE_MELEE_PALMS_INSTALLED");
        }
        public static void ConfigureAndBuild(){Configure();PrototypeBuilder.Build();}
    }
}
