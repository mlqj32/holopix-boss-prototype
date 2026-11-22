using System.Collections;
using UnityEngine;

namespace FrostForge
{
    public class CombatFeedback : MonoBehaviour
    {
        public static CombatFeedback I;
        public PrototypeAssets assets;
        AudioSource source;
        float stopUntil;
        bool freezeRunning;
        public bool HitStopped=>Time.unscaledTime<stopUntil;
        int voices;
        float snowAt;
        public int ImpactCount { get; private set; }
        public AudioSource HurtVoiceSource {get;private set;}
        public int HurtVoicePlays {get;private set;}
        void Awake(){I=this;source=gameObject.AddComponent<AudioSource>();source.spatialBlend=0;}
        public void Sound(AudioClip clip,float volume=.6f,float pitch=1)
        {if(!clip)return;source.pitch=pitch;source.PlayOneShot(clip,volume);voices++;}
        public void PlayerHurtVoice()
        {
            if(!assets.playerHurtVoice)return;
            if(!HurtVoiceSource)
            {
                var host=new GameObject("Voice • Rovi hurt");host.transform.SetParent(transform,false);
                HurtVoiceSource=host.AddComponent<AudioSource>();HurtVoiceSource.playOnAwake=false;
                HurtVoiceSource.spatialBlend=0;HurtVoiceSource.priority=24;HurtVoiceSource.loop=false;
            }
            // The shared impact source changes pitch for each effect. Keep the
            // supplied voice natural, and replace an older cry instead of stacking.
            HurtVoiceSource.Stop();HurtVoiceSource.clip=assets.playerHurtVoice;
            HurtVoiceSource.pitch=1;HurtVoiceSource.volume=assets.playerHurtVoiceVolume;
            HurtVoiceSource.Play();HurtVoicePlays++;
        }
        public void Impact(Vector2 position,bool heavy,bool playerHurt)
        {
            ImpactCount++;
            var color=playerHurt?new Color(1,.31f,.35f):assets.playerColor;
            Burst(position,color,heavy?22:12,heavy?8:5);
            Ring(position,heavy?2.1f:1.1f,color,.27f);
            Emit(assets.spark,position,.85f,color,.16f,Vector2.zero,90,.6f,true);
            for(int i=0;i<(heavy?7:4);i++)
            {
                float angle=Random.Range(0,360);var dir=new Vector2(Mathf.Cos(angle*Mathf.Deg2Rad),Mathf.Sin(angle*Mathf.Deg2Rad));
                var streak=Emit(assets.glow,position+dir*.12f,1,color,heavy?.19f:.12f,dir*3,0,0,true);
                if(streak){streak.transform.localScale=new Vector3(heavy?.7f:.35f,.025f,1);streak.transform.rotation=Quaternion.Euler(0,0,angle);}
            }
            Sound(assets.impact,heavy?.8f:.52f,heavy?.8f:Random.Range(.95f,1.15f));
            ArenaCamera.I?.Shake(heavy?.21f:.10f,heavy?.24f:.12f);
            HitStop(heavy?.065f:.035f);
        }
        public void HitStop(float seconds)
        {
            stopUntil=Mathf.Max(stopUntil,Time.unscaledTime+seconds);
            if(!freezeRunning)StartCoroutine(Freeze());
        }
        IEnumerator Freeze()
        {
            freezeRunning=true;Time.timeScale=0;
            while(Time.unscaledTime<stopUntil)yield return null;
            freezeRunning=false;if(GameFlow.I)GameFlow.I.RefreshClock();else Time.timeScale=1;
        }
        public EffectSprite Emit(Sprite sprite,Vector2 position,float size,Color color,float life,Vector2 velocity,float spin=0,float grow=0,bool additive=false)
        {
            if(EffectSprite.Count>250)return null;
            var go=new GameObject("VFX • "+(sprite?sprite.name:"particle"));go.transform.position=position;
            go.transform.localScale=Vector3.one*size;
            var sr=go.AddComponent<SpriteRenderer>();sr.sprite=sprite;sr.color=color;sr.sortingOrder=30;
            if(additive && assets.additive)sr.sharedMaterial=assets.additive;
            var fx=go.AddComponent<EffectSprite>();fx.Setup(sr,life,velocity,spin,grow);return fx;
        }
        public void Dot(Vector2 p,Color c,float size,float life){Emit(assets.glow,p,size*3,c,life,Vector2.zero,0,.1f,true);}
        public void Ring(Vector2 p,float size,Color c,float life)
        {Emit(assets.ring,p,size,c,life,Vector2.zero,45,size*1.5f,true);Emit(assets.glow,p,size*.8f,new Color(c.r,c.g,c.b,.65f),life,Vector2.zero,0,.3f,true);}
        public void Burst(Vector2 p,Color c,int n,float force)
        {
            for(int i=0;i<n;i++)
            {
                var vel=Random.insideUnitCircle.normalized*Random.Range(force*.3f,force);
                var f=Emit(i%4==0?assets.spark:assets.shard,p,Random.Range(.09f,.26f),c,Random.Range(.22f,.55f),vel,Random.Range(-220,220),-.06f,true);
                if(f)f.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(vel.y,vel.x)*Mathf.Rad2Deg-90);
            }
        }
        public void Slash(Vector2 p,int facing,int combo,ActorPresentation palm=null)
        {
            Color c=combo==3?assets.hotColor:assets.playerColor;
            var origin=palm?palm.MeleePalm():p+Vector2.right*facing*.7f;
            float spin=combo==2?-220:220;
            float size=palm?(combo==3?2:1.55f):(combo==3?2.6f:2.1f);
            var fx=Emit(assets.slash,origin,size,c,palm && combo==3?.15f:.17f,palm?Vector2.zero:Vector2.right*facing*1.8f,palm?spin*facing:spin,.8f,true);
            var echo=Emit(assets.slash,origin,palm?1.3f:1.65f,Color.white,.11f,palm?Vector2.zero:Vector2.right*facing*2,0,.8f,true);
            if(palm)
            {
                // Slash.png opens upward; rotate it toward the striking palm's
                // forward sweep, with an upward finisher and mirrored left swings.
                float angle=(combo==3?-35:combo==2?-65:-115)*facing;
                foreach(var arc in new[]{fx,echo})
                    if(arc){arc.transform.rotation=Quaternion.Euler(0,0,angle);arc.GetComponent<SpriteRenderer>().flipX=facing<0;arc.FollowMeleePalm(palm);}
                var flash=Emit(assets.glow,origin,.4f,c,.1f,Vector2.zero,0,.5f,true);
                if(flash)flash.FollowMeleePalm(palm);
                // A short tapered light joins the palm flash to the crescent;
                // the hollow slash texture alone looks detached from the hand.
                float heading=angle+90;var direction=new Vector2(Mathf.Cos(heading*Mathf.Deg2Rad),Mathf.Sin(heading*Mathf.Deg2Rad));
                var trail=Emit(assets.glow,origin,1,c,.11f,Vector2.zero,0,0,true);
                if(trail){trail.transform.localScale=new Vector3(combo==3?1.1f:.85f,.14f,1);trail.transform.rotation=Quaternion.Euler(0,0,heading);trail.FollowMeleePalm(palm,direction*(combo==3?.45f:.35f));}
            }
            else if(fx){fx.transform.rotation=Quaternion.Euler(0,0,facing>0?0:180);if(combo==2)fx.transform.localScale=new Vector3(fx.transform.localScale.x,-fx.transform.localScale.y,1);}
            foreach(var bolt in new System.Collections.Generic.List<Projectile>(Projectile.Active))
                if(bolt && bolt.faction==Faction.Hostile && Vector2.Distance(bolt.transform.position,p+Vector2.right*facing)<2)
                {Burst(bolt.transform.position,c,5,2);Destroy(bolt.gameObject);}
        }
        public void Muzzle(Vector2 p,int facing)
        {Emit(assets.muzzle,p,.55f,assets.playerColor,.12f,Vector2.zero,0,.6f,true);ArenaCamera.I?.Shake(.035f,.05f);}
        public void EnergyReturn(Vector2 p)
        {
            for(int i=0;i<4;i++)
            {
                float angle=i*Mathf.PI*.5f+Time.time;var offset=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*.5f;
                Emit(assets.spark,p+offset,.14f,new Color(1,.87f,.6f,.8f),.23f,-offset*3,100,0,true);
            }
        }
        public void ChargeMote(ActorPresentation actor,float power)
        {
            var p=actor.RangedMuzzle();float angle=Time.time*13;
            var offset=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*(.2f+.13f*power);
            Emit(assets.spark,p+offset,.09f+power*.05f,assets.playerColor,.12f,-offset*4,80,0,true);
            var light=Emit(assets.glow,p,.25f+power*.3f,new Color(1,.82f,.94f,.5f),.09f,Vector2.zero,0,0,true);
            if(light)light.FollowRangedPalm(actor);
        }
        public void ChargedRelease(ActorPresentation actor,float power)
        {
            var p=actor.RangedMuzzle();var ring=Emit(assets.ring,p,1,assets.playerColor,.24f,Vector2.zero,0,1,true);
            if(ring)ring.transform.localScale=new Vector3(.35f,.8f+power*.5f,1);
            Emit(assets.muzzle,p,.8f,Color.white,.19f,Vector2.zero,0,0,true);
            Burst(p,assets.playerColor,10,4);ArenaCamera.I?.Shake(.065f,.1f);
        }
        public void DashThrust(ActorPresentation actor)
        {
            var p=actor.MeleePalm();
            for(int i=0;i<3;i++)
            {
                var f=Emit(assets.glow,p+Vector2.up*(i-1)*.14f,1,assets.playerColor,.15f,Vector2.right*actor.Facing*5,0,0,true);
                if(f)f.transform.localScale=new Vector3(1.1f,.045f,1);
            }
            Emit(assets.spark,p,.55f,Color.white,.12f,Vector2.zero,90,0,true);
        }
        public void Ghost(SpriteRenderer original,bool subtle=false)
        {
            if(!original || !original.sprite || !original.enabled)return;
            var tint=subtle?new Color(.96f,.79f,.88f,.22f):new Color(.5f,.9f,1,.45f);
            var fx=Emit(original.sprite,original.transform.position,1,tint,subtle?.14f:.18f,Vector2.zero);
            if(!fx)return;fx.transform.localScale=original.transform.lossyScale;fx.GetComponent<SpriteRenderer>().flipX=original.flipX;
            fx.transform.rotation=original.transform.rotation;
            var ghost=fx.GetComponent<SpriteRenderer>();ghost.flipY=original.flipY;
            ghost.sharedMaterial=original.sharedMaterial;ghost.sortingLayerID=original.sortingLayerID;ghost.sortingOrder=original.sortingOrder-1;
        }
        void Update()
        {
            if(GameFlow.I && (GameFlow.I.Cinematic || GameFlow.I.Paused))return;
            if(Time.time<snowAt || !ArenaCamera.I || EffectSprite.Count>160)return;
            snowAt=Time.time+.05f;
            var p=ArenaCamera.I.transform.position;
            Emit(assets.spark,new Vector2(p.x+Random.Range(-14,14),p.y+8),Random.Range(.025f,.07f),new Color(.55f,.85f,1,.4f),6,new Vector2(-.3f,-2));
        }
        void OnDestroy(){Time.timeScale=1;if(I==this)I=null;}
    }
}
