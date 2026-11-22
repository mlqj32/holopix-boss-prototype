using UnityEngine;
namespace FrostForge
{
    public class SentryEnemy : CombatActor
    {
        public PlayerController target;
        public bool arenaSummon;
        float homeY,shotAt,alertAt,attackUntil,hurtUntil;
        public int ShotsFired {get;private set;}
        protected override void Awake(){base.Awake();homeY=transform.position.y;shotAt=Time.time+2;}
        void Update()
        {
            if(Dead || !target || !GameFlow.I || !GameFlow.I.ControlsEnabled)return;
            float distance=Vector2.Distance(Center,target.Center);if(distance>12)return;
            view.Face(target.Center.x-Center.x);
            float goal=target.Center.x+ (Center.x>target.Center.x?4:-4);
            bool moving=Mathf.Abs(goal-transform.position.x)>.08f;
            if(Time.time>=attackUntil && Time.time>=hurtUntil)
                transform.position=new Vector3(Mathf.MoveTowards(transform.position.x,goal,Time.deltaTime*1.6f),homeY+Mathf.Sin(Time.time*2.5f)*.25f,0);
            if(Time.time>shotAt-.5f && Time.time>alertAt)
            {alertAt=shotAt;attackUntil=Time.time+ClipDuration("Attack",.8f);CombatFeedback.I.Ring(Center,.8f,CombatFeedback.I.assets.hotColor,.5f);CombatFeedback.I.Sound(CombatFeedback.I.assets.telegraph,.22f,1.3f);}
            view.Play(Time.time<hurtUntil?"Hurt":Time.time<attackUntil?"Attack":moving?"Move":"Idle");
            if(Time.time>shotAt)
            {
                shotAt=Time.time+2.5f;
                ShotsFired++;
                Projectile.Spawn(Center,(target.Center-Center).normalized*6.5f,faction,10,3,CombatFeedback.I.assets.frostColor,.20f);
                CombatFeedback.I.Sound(CombatFeedback.I.assets.shoot,.3f,.8f);
            }
        }
        float ClipDuration(string state,float fallback)
        {
            if(view && view.visuals && view.visuals.animations!=null)
                foreach(var slot in view.visuals.animations)if(slot.state==state && slot.clip)return slot.clip.length;
            return fallback;
        }
        public override bool Receive(Hit hit)
        {
            bool accepted=base.Receive(hit);
            if(accepted && !Dead){hurtUntil=Time.time+ClipDuration("Hurt",.24f);view.Play("Hurt",true);}
            return accepted;
        }
        protected override void OnDeath()
        {
            foreach(var collider in GetComponentsInChildren<Collider2D>())collider.enabled=false;
            view.Play("Death",true);
            CombatFeedback.I.Burst(Center,CombatFeedback.I.assets.hotColor,18,5);CombatFeedback.I.Sound(CombatFeedback.I.assets.explosion,.4f,1.4f);
            Destroy(gameObject,ClipDuration("Death",1.05f)+.12f);
        }
    }
}
