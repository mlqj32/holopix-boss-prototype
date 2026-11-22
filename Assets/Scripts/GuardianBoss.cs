using System.Collections;
using UnityEngine;

namespace FrostForge
{
    public class GuardianBoss : CombatActor
    {
        public PlayerController target;
        public GameObject sentryPrefab;
        public bool Engaged { get; private set; }
        public int Phase { get; private set; }=1;
        public bool Exposed { get; private set; }
        public string CurrentSkill { get; private set; }="DORMANT";
        public int SkillsUsed { get; private set; }
        public int DistinctSkills => skillMask;
        public float PostureRatio=>Mathf.Clamp01(posture/90);
        public int CoreBreaks {get;private set;}
        public int ChainedAttacks {get;private set;}
        public int RushHits {get;private set;}
        int skillMask,lastSkill=-1,attackCount;
        float posture,postureAt,contactAt,ultimateReady,summonReady;bool activeAttack,repositioning;
        Coroutine battle;
        Color Color => Phase==3?CombatFeedback.I.assets.hotColor:UnityEngine.Color.Lerp(CombatFeedback.I.assets.frostColor,CombatFeedback.I.assets.hotColor,Phase==2?.28f:0);
        protected override void Awake(){base.Awake();}
        public void Engage()
        {if(Engaged || Dead)return;Engaged=true;battle=StartCoroutine(Battle());}
        void Update()
        {
            if(GameFlow.I && (GameFlow.I.Cinematic || GameFlow.I.Paused))return;
            if(Dead)return;
            if(!Engaged){view.Play("Idle");return;}
            if(target && !activeAttack && !repositioning)view.Face(target.Center.x-Center.x);
            if(Time.time>postureAt)posture=Mathf.MoveTowards(posture,0,Time.deltaTime*7);
            if(!target || target.Dead)return;
            // A stationary cast or exposed core must remain safe to punish with melee.
            if(!Exposed && view.State=="Move" && Time.time>contactAt && Vector2.Distance(Center,target.Center)<1.5f)
            {if(target.Receive(new Hit(12,Center,7)))contactAt=Time.time+1;}
        }
        IEnumerator Battle()
        {
            yield return new WaitForSeconds(.6f);
            while(!Dead && target && !target.Dead)
            {
                int desired=Health/maxHealth<.25f?3:Health/maxHealth<.57f?2:1;
                if(desired>Phase)
                {
                    Phase=desired;Projectile.ClearHostile();ArenaHazard.Clear();activeAttack=true;
                    CurrentSkill="CORE OVERDRIVE";view.Play("Phase",true);
                    GameFlow.I.BattleLine(Phase==2?"核心升温了……它在改变攻击方式。":"能量越来越不稳定。要在它失控前停下来。",3.2f);
                    CombatFeedback.I.Sound(CombatFeedback.I.assets.phase,.75f);
                    for(int n=0;n<3;n++){CombatFeedback.I.Ring(Center,3+n,Color,.6f);yield return new WaitForSeconds(.35f);}
                    activeAttack=false;
                }
                Exposed=false;
                // Close distance while recovering; the guardian does not remain at a fixed firing station.
                CurrentSkill="REPOSITION";view.Play("Move");
                repositioning=true;
                float distance=Mathf.Abs(target.Center.x-Center.x);
                float moveTime=distance>8?.68f:distance<3?.3f:.42f;
                float side=Center.x>target.Center.x?1:-1;
                for(float t=0;t<moveTime;t+=Time.deltaTime)
                {
                    float goal=Mathf.Clamp(target.transform.position.x+side*4.4f,-.4f,21.5f);
                    view.Face(goal-transform.position.x);
                    transform.position=Vector2.MoveTowards(transform.position,new Vector2(goal,1.15f+Mathf.Sin(Time.time*2)*.18f),Time.deltaTime*(Phase==1?6:Phase==2?7.2f:8.2f));yield return null;
                }
                repositioning=false;
                int skill=SelectSkill();lastSkill=skill;SkillsUsed++;skillMask|=1<<skill;attackCount++;
                if(skill==0)yield return Volley();
                else if(skill==1)yield return FrostRain();
                else if(skill==2)yield return Rush();
                else if(skill==3)yield return Sweep();
                else if(skill==4)yield return Summon();
                else yield return Ultimate();
                // A readable follow-up, not unlimited overlapping attacks. Rain and the
                // signature ultimate retain their own clear recovery windows.
                if(!Dead && Phase>=2 && (skill==0 || skill==3) && attackCount%(Phase==3?2:3)==0 && Mathf.Abs(target.Center.x-Center.x)>4)
                {
                    yield return new WaitForSeconds(.2f);
                    ChainedAttacks++;SkillsUsed++;skillMask|=1<<2;lastSkill=2;
                    yield return Rush();
                }
                activeAttack=false;
                // Every committed attack offers a visible, finite punish window.
                Exposed=true;CurrentSkill="CORE EXPOSED";view.Play("Stagger",true);
                CombatFeedback.I.Ring(Center,2.8f,CombatFeedback.I.assets.playerColor,.5f);
                yield return new WaitForSeconds(Phase==1?.95f:Phase==2?.7f:.6f);
                Exposed=false;
            }
        }
        internal int SelectSkill()
        {
            float d=Mathf.Abs(target.Center.x-Center.x);
            if(d>9 && lastSkill!=2)return 2;
            if(Phase>=2 && attackCount>=3 && Time.time>=ultimateReady)
            {ultimateReady=Time.time+(Phase==3?13:17);return 5;}
            bool room=FindObjectsByType<SentryEnemy>(FindObjectsSortMode.None).Length<2;
            var weights=new[]{d<3.8f?1f:3f, d<3.8f?3f:2f, d>6?4f:.6f, d<3.8f?5f:1f,
                room && attackCount>=2 && Time.time>=summonReady?1.1f:0};
            if(!target.Grounded){weights[0]+=3;weights[3]*=.35f;}
            if(d>5 && Time.time-target.LastShotAt<1.2f){weights[2]+=5;weights[1]+=1.5f;}
            if(lastSkill>=0 && lastSkill<weights.Length)weights[lastSkill]*=.12f;
            float sum=0;foreach(float weight in weights)sum+=weight;
            float roll=Random.value*sum;int pick=0;
            for(int i=0;i<weights.Length;i++){roll-=weights[i];if(roll<=0){pick=i;break;}}
            if(pick==4)summonReady=Time.time+14;
            return pick;
        }
        IEnumerator Tell(string name,float seconds)
        {
            activeAttack=true;CurrentSkill=name;view.Play("Cast",true);
            // Curated attack source frame17 is the release peak (key 9 of 21).
            // Match that pose to each skill's existing warning, preserving combat timing.
            foreach(var slot in view.visuals.animations)
                if(slot.state=="Cast" && slot.clip)view.animator.speed=slot.clip.length*(9f/21)/seconds;
            view.Face(target.Center.x-Center.x);
            CombatFeedback.I.Sound(CombatFeedback.I.assets.telegraph,.5f,Phase==3?1.15f:1);
            CombatFeedback.I.Ring(Center,2.3f,CombatFeedback.I.assets.hotColor,seconds);
            yield return new WaitForSeconds(seconds);
            if(view.State=="Cast")view.animator.speed=1;
        }
        IEnumerator Volley()
        {
            yield return Tell("FROST FAN",.62f);
            for(int wave=0;wave<(Phase==1?2:3);wave++)
            {
                Vector2 dir=(target.Center-Center).normalized;
                int n=Phase==1?3:5;
                for(int i=0;i<n;i++)
                {
                    Vector2 v=Quaternion.Euler(0,0,(i-(n-1)/2f)*12)*dir;
                    Projectile.Spawn(Center+dir*.9f,v*(Phase==1?7.5f:9),faction,12,3.4f,Color,.24f);
                }
                CombatFeedback.I.Burst(Center,Color,7,3);CombatFeedback.I.Sound(CombatFeedback.I.assets.shoot,.5f,.72f);
                if(Phase>=2 && wave==1)ArenaHazard.Spawn(target.Center.x,.9f,15);
                yield return new WaitForSeconds(Phase==1?.4f:.32f);
            }
        }
        IEnumerator FrostRain()
        {
            yield return Tell("GLACIAL CASCADE",.4f);
            float x=Mathf.Clamp(target.Center.x,-1,22);
            int n=Phase==1?3:5;
            for(int i=0;i<n;i++)
            {
                float xx=Mathf.Clamp(x+(i%2==0?1:-1)*((i+1)/2)*2.6f,-1,22);
                ArenaHazard.Spawn(xx,Phase==1?.9f:.72f,16,1.8f);
                if(Phase==3 && i==2)Projectile.Spawn(Center,(target.Center-Center).normalized*8,faction,12,3,Color);
                yield return new WaitForSeconds(.22f);
            }
            yield return new WaitForSeconds(.8f);
        }
        internal IEnumerator Rush()
        {
            view.Face(target.Center.x-Center.x);
            Vector2 end=new Vector2(Mathf.Clamp(target.Center.x+view.Facing*2,-.5f,21.5f),.85f);
            Vector2 start=transform.position;
            var line=CombatFeedback.I.Emit(CombatFeedback.I.assets.glow,(start+end)*.5f,1,CombatFeedback.I.assets.hotColor,.75f,Vector2.zero);
            if(line){line.transform.localScale=new Vector3(Vector2.Distance(start,end),.18f,1);line.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(end.y-start.y,end.x-start.x)*Mathf.Rad2Deg);}
            yield return Tell("CORE LUNGE",.72f);
            view.Play("Rush",true);CombatFeedback.I.Sound(CombatFeedback.I.assets.dash,.8f,.65f);
            bool struck=false;float ghostAt=0;
            for(float t=0;t<1;t+=Time.deltaTime*(Phase==1?2.5f:3.1f))
            {
                Vector2 previous=Center;transform.position=Vector2.Lerp(start,end,t);
                if(!struck && SweptContact(previous,Center,target.Center,1.3f) && target.Receive(new Hit(18,Center,9,true)))
                {struck=true;RushHits++;contactAt=Time.time+1;}
                if(Time.time>=ghostAt){ghostAt=Time.time+.035f;CombatFeedback.I.Ghost(view.renderer2d);}yield return null;
            }
            Vector2 beforeEnd=Center;
            transform.position=end;CombatFeedback.I.Burst(Center,Color,22,6);CombatFeedback.I.Sound(CombatFeedback.I.assets.explosion,.6f);ArenaCamera.I.Shake(.2f,.2f);
            if(!struck && SweptContact(beforeEnd,Center,target.Center,1.3f) && target.Receive(new Hit(18,Center,9,true)))RushHits++;
            if(Phase>=2){ArenaHazard.Spawn(end.x-3,.75f,15);ArenaHazard.Spawn(end.x+3,.75f,15);}
        }
        internal static bool SweptContact(Vector2 from,Vector2 to,Vector2 point,float radius)
        {var delta=to-from;float t=delta.sqrMagnitude<.0001f?0:Mathf.Clamp01(Vector2.Dot(point-from,delta)/delta.sqrMagnitude);return Vector2.Distance(from+delta*t,point)<radius;}
        IEnumerator Sweep()
        {
            yield return Tell("RIME WAVE • JUMP",.8f);
            view.Play("Rush",true);CombatFeedback.I.Sound(CombatFeedback.I.assets.frost,.65f,.7f);
            for(int s=-1;s<=1;s+=2)
            {
                var p=Projectile.Spawn(new Vector2(Center.x+s*1.2f,-.45f),new Vector2(s*(Phase==1?7:9),0),faction,16,3,Color,.34f);
                p.breakable=false;p.transform.localScale=new Vector3(.55f,1.1f,1);
            }
            if(Phase>=2)
            {
                yield return new WaitForSeconds(.6f);
                Projectile.Spawn(Center,(target.Center-Center).normalized*9,faction,12,3,Color);
                CombatFeedback.I.Sound(CombatFeedback.I.assets.shoot,.5f,.8f);
            }
        }
        IEnumerator Summon()
        {
            yield return Tell("REPAIR SENTRIES",.8f);
            int existing=FindObjectsByType<SentryEnemy>(FindObjectsSortMode.None).Length;
            for(int i=0;i<Mathf.Min(2,3-existing);i++)
            {
                var pos=new Vector2(Mathf.Clamp(Center.x+(i==0?-4:4),0,21),2.8f);
                CombatFeedback.I.Ring(pos,2,Color,.6f);
                var s=Instantiate(sentryPrefab,pos,Quaternion.identity).GetComponent<SentryEnemy>();s.target=target;s.arenaSummon=true;
            }
            yield return new WaitForSeconds(.4f);
        }
        IEnumerator Ultimate()
        {
            yield return Tell("WHITEOUT PROTOCOL",1.1f);
            CombatFeedback.I.Sound(CombatFeedback.I.assets.phase,.75f,.8f);
            // Alternating marked lanes leave two-unit gaps; no unavoidable full-screen damage.
            for(int wave=0;wave<(Phase==3?3:2);wave++)
            {
                float offset=wave%2==0?0:2.7f;
                for(int i=0;i<5;i++)ArenaHazard.Spawn(.5f+i*5.2f+offset,1.05f,19,2.2f);
                CombatFeedback.I.Ring(Center,6+wave,Color,.6f);
                yield return new WaitForSeconds(1.25f);
            }
            yield return new WaitForSeconds(.35f);
        }
        public override bool Receive(Hit hit)
        {
            if(!Engaged || Dead)return false;
            if(Exposed)hit.damage*=1.4f;
            bool accepted=base.Receive(hit);
            if(accepted && !Dead)
            {
                posture+=hit.heavy?20:hit.damage*.25f;postureAt=Time.time+2;
                // Damage does not cancel all casts. A deliberate melee finisher is needed for a true stagger.
                if(posture>=90 && hit.heavy && !Exposed)
                {posture=0;if(battle!=null)StopCoroutine(battle);battle=StartCoroutine(StaggerAndResume());}
            }
            return accepted;
        }
        IEnumerator StaggerAndResume()
        {
            CoreBreaks++;repositioning=false;activeAttack=false;Exposed=true;CurrentSkill="CORE BREAK";view.Play("Stagger",true);
            CombatFeedback.I.Ring(Center,4,CombatFeedback.I.assets.playerColor,.5f);
            CombatFeedback.I.Burst(Center,CombatFeedback.I.assets.hotColor,26,7);
            CombatFeedback.I.Sound(CombatFeedback.I.assets.phase,.65f,1.25f);CombatFeedback.I.HitStop(.095f);
            yield return new WaitForSeconds(1.3f);Exposed=false;battle=StartCoroutine(Battle());
        }
        protected override void OnDeath()
        {
            StopAllCoroutines();Projectile.ClearHostile();ArenaHazard.Clear();
            foreach(var s in FindObjectsByType<SentryEnemy>(FindObjectsSortMode.None))if(s.arenaSummon)Destroy(s.gameObject);
            view.Play("Death",true);CurrentSkill="SHUTDOWN";CombatFeedback.I.Burst(Center,Color,48,8);
            CombatFeedback.I.Sound(CombatFeedback.I.assets.explosion,.85f,.65f);ArenaCamera.I.Shake(.35f,.5f);GameFlow.I.Victory();
        }
    }
}
