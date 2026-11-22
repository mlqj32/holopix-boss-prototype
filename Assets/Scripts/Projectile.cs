using System.Collections.Generic;
using UnityEngine;

namespace FrostForge
{
    public class Projectile : MonoBehaviour
    {
        public Faction faction;
        public Vector2 velocity;
        public float damage, radius, life;
        public bool breakable = true;
        public bool heavy;
        public int pierces;
        readonly HashSet<CombatActor> struck=new();
        float born;
        float trailAt;
        SpriteRenderer sprite;
        public static readonly HashSet<Projectile> Active = new HashSet<Projectile>();
        public static Projectile Spawn(Vector2 position, Vector2 velocity, Faction faction, float damage, float life, Color color, float radius=.25f)
        {
            var go=new GameObject(faction==Faction.Player?"Rovi • bolt":"Guardian • frost shard");go.transform.position=position;
            var p=go.AddComponent<Projectile>();p.faction=faction;p.velocity=velocity;p.damage=damage;p.life=life;p.radius=radius;
            p.sprite=go.AddComponent<SpriteRenderer>();p.sprite.sprite=CombatFeedback.I.assets.shard;p.sprite.color=color;p.sprite.sortingOrder=24;
            go.transform.localScale=new Vector3(radius*1.4f,radius*2.8f,1);go.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(velocity.y,velocity.x)*Mathf.Rad2Deg-90);
            var tail=new GameObject("Tapered light wake");tail.transform.SetParent(go.transform,false);
            var trail=tail.AddComponent<TrailRenderer>();trail.sharedMaterial=CombatFeedback.I.assets.additive;trail.time=.13f;
            trail.minVertexDistance=.08f;trail.startWidth=Mathf.Clamp(radius*.5f,.05f,.16f);trail.endWidth=0;
            trail.startColor=new Color(color.r,color.g,color.b,.55f);trail.endColor=new Color(color.r,color.g,color.b,0);trail.sortingOrder=23;
            return p;
        }
        void OnEnable(){Active.Add(this);born=Time.time;}
        void OnDisable(){Active.Remove(this);}
        void Update()
        {
            if (GameFlow.I && (GameFlow.I.Paused || GameFlow.I.Cinematic)) return;
            var frames=CombatFeedback.I.assets.shardFrames;
            if(frames!=null && frames.Length>0)
            {var frame=frames[Mathf.FloorToInt((Time.time-born)*15)%frames.Length];if(frame)sprite.sprite=frame;}
            if (Time.time-born>life) {Destroy(gameObject);return;}
            Vector2 old=transform.position,delta=velocity*Time.deltaTime;
            RaycastHit2D[] hits=Physics2D.CircleCastAll(old,radius*.65f,delta.normalized,delta.magnitude);
            foreach(var h in hits)
            {
                var actor=h.collider.GetComponentInParent<CombatActor>();
                if(actor && actor.faction!=faction && !actor.Dead && !struck.Contains(actor))
                {
                    if(!actor.Receive(new Hit(damage,old,heavy?7:4,heavy)))continue;
                    struck.Add(actor);CombatFeedback.I.Burst(h.point,sprite.color,heavy?10:6,3);
                    if(pierces<=0){Destroy(gameObject);return;}pierces--;
                }
                if(!actor && h.collider.gameObject.layer==6)
                {CombatFeedback.I.Burst(h.point,sprite.color,5,2);Destroy(gameObject);return;}
            }
            // Player bolts intercept one hostile shard. Melee can also clear nearby shards.
            if(faction==Faction.Player)
            {
                foreach(var other in Active)
                    if(other && other!=this && other.faction!=faction && other.breakable && Vector2.Distance(old,other.transform.position)<radius+other.radius+.2f)
                    { CombatFeedback.I.Burst(old,sprite.color,8,3);Destroy(other.gameObject);if(pierces<=0){Destroy(gameObject);return;}pierces--;break; }
            }
            transform.position=old+delta;
            if(Time.time>=trailAt){trailAt=Time.time+.035f;CombatFeedback.I.Dot(old,sprite.color,radius*.7f,.18f);}
        }
        public static void ClearHostile()
        {foreach(var p in new List<Projectile>(Active))if(p && p.faction==Faction.Hostile)Destroy(p.gameObject);}
    }
}
