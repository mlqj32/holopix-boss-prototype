using UnityEngine;

namespace FrostForge
{
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public class PlayerController : CombatActor
    {
        public const float ShotCost=9, ChargedShotCost=25, DashStrikeCost=12, MaxEnergy=100, EnergyRegen=8;
        public float runSpeed = 7.5f, jumpSpeed = 13, acceleration = 65, dashSpeed = 19;
        public float meleeDamage = 15, shotDamage = 9;
        public LayerMask terrainMask;
        public float Energy { get; private set; } = 100;
        public bool Grounded { get; private set; }
        public bool Dashing => dashUntil > Time.time;
        public int Combo { get; private set; }
        public int MeleeHits { get; private set; }
        public float LastShotAt {get;private set;}=-100;
        public Vector2 LastShotOrigin {get;private set;}
        public int PerfectDodges {get;private set;}
        public bool Charging {get;private set;}
        public float ShotCharge=>Charging?Mathf.Clamp01((Time.time-chargeStarted)/.65f):0;
        public float DashCooldown=>Mathf.Max(0,dashReady-Time.time);
        public float ResourceWarningUntil {get;private set;}
        public string ActionCaption {get;private set;}
        public float ActionCaptionUntil {get;private set;}
        public int DashStrikes {get;private set;}
        public int ChargedShots {get;private set;}
        Rigidbody2D body;
        float coyote, jumpBuffer, hurtUntil, invulnerableUntil, dashUntil, dashReady, shotReady;
        float attackStart = -100, attackEnd, comboExpiry;
        bool attackHit, comboQueued;
        float dodgeRewardAt,ghostAt;
        float airborneSince = -1, landingUntil, landingDuration = .24f;
        float fallingSince=-1,fallEntryDuration=.28f;
        bool hasApex,hasFallLoop;
        float chargeStarted,chargeFxAt,lastEnergySpent=-100,dashFollowUntil,resourceWarnAt;
        bool dashAttack;
        string MeleeState=>dashAttack?"Melee2":Combo==2?"Melee2":Combo==3?"Melee3":"Melee1";
        PlayerUltimate ultimateAction;
        public bool CanStartUltimate=>!Dead;
        public bool Locked => GameFlow.I && !GameFlow.I.ControlsEnabled;
        protected override void Awake()
        {
            base.Awake(); body = GetComponent<Rigidbody2D>();ultimateAction=GetComponent<PlayerUltimate>();
            foreach(var slot in view.visuals.animations)
            {
                if(slot.state=="Land" && slot.clip)landingDuration=slot.clip.length;
                if(slot.state=="Fall" && slot.clip)fallEntryDuration=slot.clip.length;
                if(slot.state=="Apex" && slot.clip)hasApex=true;
                if(slot.state=="FallLoop" && slot.clip)hasFallLoop=true;
            }
        }
        void Update()
        {
            if(GameFlow.I && (GameFlow.I.Paused || GameFlow.I.Cinematic))return;
            if (Dead) { CancelCharge();view.Play("Death"); return; }
            if(CombatInput.Ultimate && ultimateAction)
            {
                if(ultimateAction.TryActivate())return;
                if(!Locked)Caption(ultimateAction.CooldownRemaining>0?$"星辉断章 · 冷却 {ultimateAction.CooldownRemaining:0.0}s":"星辉不足 · 命中与精准闪避充能");
            }
            if(ultimateAction && ultimateAction.Active)
            {if(ultimateAction.Releasing)view.Play("Ultimate");return;}
            if (Locked)
            {
                CancelCharge();
                body.linearVelocity = new Vector2(0, body.linearVelocity.y);
                view.Play(GameFlow.I && GameFlow.I.Victorious ? "Victory" : "Idle"); return;
            }
            // The feet still overlap terrain briefly after the jump impulse. Never
            // replenish coyote time or show grounded poses while travelling upward.
            Grounded = body.linearVelocity.y <= .1f && Physics2D.OverlapBox((Vector2)transform.position + new Vector2(0,.04f), new Vector2(.52f,.13f),0, terrainMask);
            if(!Grounded)
            {
                if(airborneSince<0)airborneSince=Time.time;
            }
            else if(airborneSince>=0)
            {
                if(Time.time-airborneSince>.08f && !Dashing && Time.time>=hurtUntil && Time.time>=attackEnd && Time.time>=shotReady-.11f)
                    landingUntil=Time.time+landingDuration;
                airborneSince=-1;
            }
            if(Grounded)fallingSince=-1;
            if (Grounded) coyote = Time.time + .11f;
            if (CombatInput.Jump) jumpBuffer = Time.time + .12f;
            if (jumpBuffer > Time.time && coyote > Time.time && !Dashing && Time.time > hurtUntil)
            {
                body.linearVelocity = new Vector2(body.linearVelocity.x, jumpSpeed); coyote = 0; jumpBuffer = 0; Grounded = false;
                airborneSince=Time.time;landingUntil=0;
                CombatFeedback.I.Sound(CombatFeedback.I.assets.jump,.5f,1);
                CombatFeedback.I.Burst(transform.position, CombatFeedback.I.assets.frostColor, 6, 2);
            }
            if (CombatInput.Dash && Time.time >= dashReady && Time.time > hurtUntil)
            {
                view.Face(CombatInput.Move);
                dashUntil = Time.time + .18f; dashReady = Time.time + .7f; invulnerableUntil = dashUntil + .04f;
                dashFollowUntil=dashUntil+.12f;CancelCharge();
                attackEnd = 0; comboQueued = false; CombatFeedback.I.Sound(CombatFeedback.I.assets.dash,.55f);
                landingUntil=0;
                ghostAt=Time.time;
                CombatFeedback.I.Ring(Center, .8f, CombatFeedback.I.assets.playerColor,.25f);
            }
            if(CombatInput.ChargeShot && !Charging && !Dashing && Time.time>=attackEnd && Time.time>=shotReady && Time.time>hurtUntil)
            {
                if(Energy>=ChargedShotCost)
                {Charging=true;chargeStarted=Time.time;chargeFxAt=0;view.Play("Shoot",true);view.animator.Play("Shoot",0,.55f);view.animator.Update(0);view.animator.speed=0;CombatFeedback.I.Sound(CombatFeedback.I.assets.phase,.18f,1.6f);}
                else WarnResource();
            }
            if(Charging && !CombatInput.ChargeShot)
            {
                float power=ShotCharge;CancelCharge();
                if(power>=.3f && SpendEnergy(ChargedShotCost))FireChargedShot(power);
            }
            if(Charging && Time.time>=chargeFxAt)
            {chargeFxAt=Time.time+.055f;CombatFeedback.I.ChargeMote(view,ShotCharge);}
            if (CombatInput.Melee && Time.time > hurtUntil)
            {
                if(Dashing || Time.time<dashFollowUntil)
                {if(SpendEnergy(DashStrikeCost))BeginDashStrike();}
                else if (Time.time < attackEnd) comboQueued = true;
                else BeginMelee();
            }
            if (Time.time < attackEnd)
            {
                // First palm thrust reaches its forward pose on frame 3 (0.10875s).
                float active = dashAttack?.09f:Combo == 3 ? .16f : Combo == 1 ? .11f : .09f;
                if (!attackHit && Time.time >= attackStart + active)
                {
                    attackHit = true;
                    Vector2 origin = Center + Vector2.right * view.Facing * 1.1f;
                    int n = Strike(origin, new Vector2(dashAttack?3:2.25f,2.25f), faction, new Hit(dashAttack?24:meleeDamage*(Combo==3?1.8f:1),Center,dashAttack?7:Combo==3?6:2,dashAttack||Combo==3));
                    MeleeHits += n;
                    if(n>0){Energy=Mathf.Min(MaxEnergy,Energy+10);CombatFeedback.I.EnergyReturn(Center);}
                    CombatFeedback.I.Slash(Center, view.Facing, dashAttack?2:Combo, view);
                    if(dashAttack)CombatFeedback.I.DashThrust(view);
                }
                if (Time.time > attackEnd - .04f && comboQueued) { comboQueued = false; BeginMelee(); }
            }
            else if (CombatInput.Shoot && Time.time >= shotReady && !Charging && !Dashing && Time.time > hurtUntil && SpendEnergy(ShotCost))
            {
                shotReady = Time.time + .23f;
                landingUntil=0;
                LastShotAt=Time.time;
                view.Face(CombatInput.Move);view.Play("Shoot",true);view.animator.Update(0);
                Vector2 pos = view.RangedMuzzle();LastShotOrigin=pos;
                Projectile.Spawn(pos,Vector2.right*view.Facing*19,faction,shotDamage,2.0f,CombatFeedback.I.assets.playerColor,.22f);
                CombatFeedback.I.Muzzle(pos,view.Facing);CombatFeedback.I.Sound(CombatFeedback.I.assets.shoot,.45f,Random.Range(.97f,1.05f));
            }
            if(Time.time>lastEnergySpent+.65f)Energy=Mathf.Min(MaxEnergy,Energy+EnergyRegen*Time.deltaTime);
            float x=CombatInput.Move;
            if(Mathf.Abs(x)>.1f)landingUntil=0;
            if (!Dashing && Time.time >= attackEnd && Time.time > hurtUntil) view.Face(x);
            if (Dashing) view.Play("Dash");
            else if (Time.time < hurtUntil) view.Play("Hurt");
            else if (Time.time < attackEnd) view.Play(MeleeState);
            else if (Charging) view.Play("Shoot");
            else if (Time.time < shotReady-.11f) view.Play("Shoot");
            else if (!Grounded) PlayAirbornePose();
            else if (Time.time < landingUntil) view.Play("Land");
            else view.Play(Mathf.Abs(x)>.1f?"Run":"Idle");
            view.renderer2d.enabled = Time.time > invulnerableUntil || Dashing || Mathf.FloorToInt(Time.time*24)%2==0;
        }
        void PlayAirbornePose()
        {
            float vertical=body.linearVelocity.y;
            if(vertical>2.25f)
            {fallingSince=-1;view.Play("Jump");}
            else if(hasApex && Mathf.Abs(vertical)<=2.25f && Time.time-airborneSince>.15f)
            {fallingSince=-1;view.Play("Apex");}
            else if(vertical>0)
            {fallingSince=-1;view.Play("Jump");}
            else
            {
                if(fallingSince<0)fallingSince=Time.time;
                view.Play(hasFallLoop && Time.time-fallingSince>=fallEntryDuration?"FallLoop":"Fall");
            }
        }
        void LateUpdate()
        {
            // Snapshot the actual animated pose after Animator evaluation. Leave
            // the echo behind in world space, rather than dragging it with us.
            if(Dead || Locked || !Dashing || (GameFlow.I && GameFlow.I.Cinematic))return;
            if(Time.time>=ghostAt && body.linearVelocity.sqrMagnitude>16)
            {ghostAt=Time.time+.045f;CombatFeedback.I.Ghost(view.renderer2d,true);}
        }
        void FixedUpdate()
        {
            if (Dead || Locked) return;
            body.gravityScale = Dashing ? 0 : 3.3f;
            if(ultimateAction && ultimateAction.Active)body.linearVelocity=new Vector2(0,body.linearVelocity.y);
            else if (Dashing) body.linearVelocity = new Vector2(view.Facing*dashSpeed,0);
            else if (Time.time > hurtUntil)
            {
                float speed=runSpeed*(Charging?.55f:Time.time<attackEnd?dashAttack?.65f:.42f:1);
                body.linearVelocity = new Vector2(Mathf.MoveTowards(body.linearVelocity.x,CombatInput.Move*speed,acceleration*Time.fixedDeltaTime),Mathf.Max(body.linearVelocity.y,-20));
            }
            if (transform.position.y < -8) Receive(new Hit(999,Center));
        }
        void BeginMelee()
        {
            CancelCharge();dashAttack=false;
            landingUntil=0;
            Combo = Time.time < comboExpiry ? Combo % 3+1 : 1;
            comboExpiry=Time.time+.85f; attackStart=Time.time; attackEnd=Time.time+(Combo==3?.43f:.29f);attackHit=false;
            view.Face(CombatInput.Move);view.Play(Combo==2?"Melee2":Combo==3?"Melee3":"Melee1",true);
            CombatFeedback.I.Sound(CombatFeedback.I.assets.swing,.65f,Combo==3?.8f:1.1f);
            body.linearVelocity=new Vector2(view.Facing*3,body.linearVelocity.y);
        }
        void BeginDashStrike()
        {
            CancelCharge();dashUntil=0;dashFollowUntil=0;dashAttack=true;DashStrikes++;
            Combo=2;comboExpiry=0;comboQueued=false;attackStart=Time.time;attackEnd=Time.time+.36f;attackHit=false;landingUntil=0;
            view.Face(CombatInput.Move);view.Play("Melee2",true);body.linearVelocity=new Vector2(view.Facing*8,body.linearVelocity.y);
            Caption("星芒追击");CombatFeedback.I.Sound(CombatFeedback.I.assets.swing,.7f,.9f);
        }
        void FireChargedShot(float power)
        {
            ChargedShots++;shotReady=Time.time+.34f;landingUntil=0;LastShotAt=Time.time;
            view.Face(CombatInput.Move);view.Play("Shoot",true);view.animator.Update(0);
            Vector2 pos=view.RangedMuzzle();LastShotOrigin=pos;
            var bolt=Projectile.Spawn(pos,Vector2.right*view.Facing*24,faction,Mathf.Lerp(20,36,power),1.7f,CombatFeedback.I.assets.playerColor,.34f);
            bolt.pierces=2;bolt.heavy=true;bolt.breakable=false;
            CombatFeedback.I.ChargedRelease(view,power);CombatFeedback.I.Sound(CombatFeedback.I.assets.shoot,.7f,.72f);
            Caption(power>=.95f?"星辉贯穿 · 满蓄力":"星辉贯穿");
        }
        bool SpendEnergy(float amount)
        {
            if(Energy<amount){WarnResource();return false;}
            Energy-=amount;lastEnergySpent=Time.time;return true;
        }
        void WarnResource()
        {if(Time.time<resourceWarnAt)return;resourceWarnAt=Time.time+.7f;ResourceWarningUntil=Time.unscaledTime+1.2f;}
        void Caption(string caption){ActionCaption=caption;ActionCaptionUntil=Time.unscaledTime+1.2f;}
        void CancelCharge(){if(!Charging)return;Charging=false;if(view && view.animator)view.animator.speed=1;}
        public void PrepareUltimate()
        {CancelCharge();attackEnd=0;dashUntil=0;dashFollowUntil=0;landingUntil=0;comboQueued=false;view.renderer2d.enabled=true;view.Play("Ultimate",true);}
        public void ReleaseUltimate()
        {invulnerableUntil=Time.time+1.2f;view.renderer2d.enabled=true;view.Play("Ultimate",true);}
        public override bool Receive(Hit hit)
        {
            if(Dashing && !Locked && !Dead && Time.time>=dodgeRewardAt && dashUntil-Time.time>.055f)
            {
                dodgeRewardAt=Time.time+1.2f;PerfectDodges++;Energy=Mathf.Min(MaxEnergy,Energy+12);ultimateAction?.GainChargePoints(15);Caption("精准闪避 · MP +12  星辉 +15");
                CombatFeedback.I.Ring(Center,2,CombatFeedback.I.assets.playerColor,.28f);
                CombatFeedback.I.Sound(CombatFeedback.I.assets.phase,.28f,1.5f);
            }
            if (Time.time < invulnerableUntil || Locked || Dead || (ultimateAction && ultimateAction.Active)) return false;
            if (!base.Receive(hit)) return false;
            CancelCharge();dashFollowUntil=0;
            invulnerableUntil=Time.time+.85f;hurtUntil=Time.time+.20f;attackEnd=0;comboQueued=false;
            landingUntil=0;
            body.linearVelocity=new Vector2(Mathf.Sign(Center.x-hit.origin.x)*hit.force,4);
            CombatFeedback.I.Sound(CombatFeedback.I.assets.hurt,.65f);
            CombatFeedback.I.PlayerHurtVoice();
            return true;
        }
        protected override void OnDeath()
        {
            view.renderer2d.enabled=true;body.linearVelocity=Vector2.zero;view.Play("Death",true);GameFlow.I.Defeat();
        }
    }
}
