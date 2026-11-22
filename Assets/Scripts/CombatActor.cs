using System;
using UnityEngine;

namespace FrostForge
{
    public enum Faction { Player, Hostile }
    public struct Hit
    {
        public float damage, force;
        public Vector2 origin;
        public bool heavy, chargesUltimate;
        public Hit(float damage, Vector2 origin, float force = 3, bool heavy = false, bool chargesUltimate = true)
        { this.damage = damage; this.origin = origin; this.force = force; this.heavy = heavy; this.chargesUltimate=chargesUltimate; }
    }
    public abstract class CombatActor : MonoBehaviour
    {
        public Faction faction;
        public float maxHealth = 100;
        public float Health { get; protected set; }
        public bool Dead => Health <= 0;
        public bool testInvulnerable;
        public ActorPresentation view;
        public Vector2 Center => (Vector2)transform.position + centerOffset;
        public Vector2 centerOffset = new Vector2(0,.85f);
        public int HitsReceived { get; private set; }
        protected virtual void Awake() { Health = maxHealth; if (!view) view = GetComponent<ActorPresentation>(); }
        public virtual bool Receive(Hit hit)
        {
            if (Dead || testInvulnerable || (GameFlow.I && (GameFlow.I.Cinematic || GameFlow.I.Paused))) return false;
            float previous=Health;Health = Mathf.Max(0, Health - hit.damage); HitsReceived++;
            CombatDamagePopup.Show(Center,previous-Health,hit.heavy,faction==Faction.Player);
            if(faction==Faction.Hostile && hit.chargesUltimate && GameFlow.I)GameFlow.I.player.GetComponent<PlayerUltimate>()?.GainCharge(previous-Health);
            if (view) view.Flash();
            CombatFeedback.I?.Impact(Center, hit.heavy, faction == Faction.Player);
            if (Dead) OnDeath();
            return true;
        }
        protected abstract void OnDeath();
        public static int Strike(Vector2 center, Vector2 size, Faction source, Hit hit)
        {
            var hits = Physics2D.OverlapBoxAll(center, size, 0);
            var seen = new System.Collections.Generic.HashSet<CombatActor>(); int count = 0;
            foreach (var collider in hits)
            {
                var actor = collider.GetComponentInParent<CombatActor>();
                if (actor && actor.faction != source && seen.Add(actor) && actor.Receive(hit)) count++;
            }
            return count;
        }
    }
}
