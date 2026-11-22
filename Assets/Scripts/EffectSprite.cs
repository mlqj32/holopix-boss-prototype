using UnityEngine;
namespace FrostForge
{
    public class EffectSprite : MonoBehaviour
    {
        public static int Count;
        SpriteRenderer sr;float life,age,spin,grow;Vector2 velocity;Color color;
        Sprite[] frames;
        Vector2 palmOffset;
        ActorPresentation rangedSource;
        public void FollowRangedPalm(ActorPresentation actor)
        {rangedSource=actor;transform.position=actor.RangedMuzzle();}
        public ActorPresentation PalmSource {get;private set;}
        public void FollowMeleePalm(ActorPresentation actor,Vector2 offset=default)
        {PalmSource=actor;palmOffset=offset;transform.position=actor.MeleePalm()+palmOffset;}
        void LateUpdate()
        {
            if(rangedSource){if(rangedSource.State=="Shoot")transform.position=rangedSource.RangedMuzzle();else rangedSource=null;}
            if(!PalmSource)return;
            if(PalmSource.State is "Melee1" or "Melee2" or "Melee3")transform.position=PalmSource.MeleePalm()+palmOffset;
            else PalmSource=null;
        }
        public void Setup(SpriteRenderer renderer,float seconds,Vector2 speed,float rotation,float expansion)
        {sr=renderer;life=seconds;velocity=speed;spin=rotation;grow=expansion;color=sr.color;
            frames=CombatFeedback.I?CombatFeedback.I.assets.FramesFor(sr.sprite):null;}
        void OnEnable(){Count++;}void OnDisable(){Count--;}
        void Update()
        {
            age+=Time.deltaTime;if(age>=life){Destroy(gameObject);return;}
            if(frames!=null && frames.Length>0)
            {var frame=frames[Mathf.Min(frames.Length-1,(int)(age/Mathf.Max(.001f,life)*frames.Length))];if(frame)sr.sprite=frame;}
            transform.position+=(Vector3)(velocity*Time.deltaTime);transform.Rotate(0,0,spin*Time.deltaTime);
            transform.localScale+=Vector3.one*(grow*Time.deltaTime);
            sr.color=new Color(color.r,color.g,color.b,color.a*(1-age/life));
        }
    }
}
