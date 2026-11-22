using System;
using UnityEngine;
namespace FrostForge
{
    [Serializable] public class AnimationSlot { public string state; public AnimationClip clip; }
    [Serializable] public class SpriteAnchor {public Sprite sprite;public Vector2 localPosition;}
    [CreateAssetMenu(menuName = "Frost Forge/Actor visuals")]
    public class ActorVisuals : ScriptableObject
    {
        public RuntimeAnimatorController controller;
        public AnimationSlot[] animations;
        public Vector2 offset = new Vector2(0,.9f);
        public float scale = 1.6f;
        public bool sourceFacesRight = true;
        public Sprite portrait;
        [Header("Optional dialogue expressions; empty entries use portrait")]
        public Sprite alertPortrait, relievedPortrait;
        [Header("Ranged palm anchors, in unflipped sprite-local coordinates")]
        public SpriteAnchor[] rangedMuzzles;
        [Header("Melee palm anchors, in unflipped sprite-local coordinates")]
        public SpriteAnchor[] meleePalms;
        public Sprite DialoguePortrait(bool relieved)
            =>relieved && relievedPortrait?relievedPortrait:!relieved && alertPortrait?alertPortrait:portrait;
    }
}
