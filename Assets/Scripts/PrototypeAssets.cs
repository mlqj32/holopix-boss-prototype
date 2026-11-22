using System;
using UnityEngine;

namespace FrostForge
{
    [CreateAssetMenu(menuName = "Frost Forge/Presentation")]
    public class PrototypeAssets : ScriptableObject
    {
        public ActorVisuals player, boss, sentry;
        public Sprite glow, ring, shard, spark, slash, muzzle, smoke;
        public Sprite sky, workshop, pipes, floorTop, floorFill, platform;
        [Header("Complete painted arena (optional; includes the visible floor)")]
        public Sprite arenaBackground;
        [Range(.5f,.95f)] public float arenaGroundLineFromTop=.835f;
        public AudioClip swing, impact, shoot, dash, jump, hurt, telegraph, frost, explosion, phase, victory;
        public AudioClip backgroundMusic;
        public AudioClip playerHurtVoice;
        [Range(0,1)] public float playerHurtVoiceVolume=.85f;
        [Range(0,1)] public float musicVolume=.4f;
        public Font font;
        public Font uiFont;
        public Sprite uiPanel,uiSkillCard,uiDial,uiWhite,uiPortrait,chargedIcon;
        public Material additive, actorMaterial;
        public Color playerColor = new Color(1f, .63f, .7f);
        public Color frostColor = new Color(.22f, .85f, 1f);
        public Color hotColor = new Color(1f, .58f, .2f);
        [Header("UI skins (optional, transparent PNG; text and bars remain live)")]
        public Sprite playerHudFrame, bossHudFrame, dialogueFrame;
        public Sprite meleeIcon, rangedIcon, dashIcon, ultimateIcon;
        [Header("Effect animation frames (optional, ordered left to right)")]
        public Sprite[] slashFrames, ringFrames, shardFrames, muzzleFrames;
        public Sprite[] FramesFor(Sprite sprite)
        {
            if(!sprite)return null;
            if(sprite==slash)return slashFrames;
            if(sprite==ring)return ringFrames;
            if(sprite==shard)return shardFrames;
            if(sprite==muzzle)return muzzleFrames;
            return null;
        }
    }
}
