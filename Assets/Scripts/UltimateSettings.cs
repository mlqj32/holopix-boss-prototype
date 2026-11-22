using UnityEngine;
using UnityEngine.Video;

namespace FrostForge
{
    [CreateAssetMenu(menuName="Frost Forge/Ultimate settings")]
    public class UltimateSettings : ScriptableObject
    {
        public string displayName="星辉断章";
        [Tooltip("将站内生成的横屏视频拖入这里。视频长度自动读取，无需改代码。")]
        public VideoClip video;
        [Header("Prepared full cinematic; only used while preparedVideo matches video")]
        public VideoClip preparedVideo;
        public Texture2D[] preparedFrames;
        public bool HasPreparedFrames=>preparedVideo==video && video && preparedFrames!=null && preparedFrames.Length>1;
        public Font font;
        public Texture2D openingFrame;
        [Tooltip("目标演出时长；长视频按倍速完整播放，保留全部镜头。")]
        [Range(1,5)] public float targetDuration=3.3f;
        public AudioClip voice;
        [Range(0,1)] public float voiceVolume=.95f;
        [Range(0,1)] public float videoVolume=.8f;
        [Min(1)] public float prepareTimeout=8;
        [Tooltip("异常视频的最长等待时间；正常短片会在播放完毕后立即结束。")]
        [Min(5)] public float playbackSafetyTimeout=45;
        [Min(.1f)] public float fallbackDuration=1.5f;
        public float damage=144, radius=15, cooldown=18;
        [Range(0,100)] public float startingCharge=100;
        [Min(0)] public float chargePerDamage=.55f;
    }
}
