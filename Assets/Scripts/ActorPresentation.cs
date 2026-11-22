using System.Collections;
using UnityEngine;

namespace FrostForge
{
    public class ActorPresentation : MonoBehaviour
    {
        public ActorVisuals visuals;
        public SpriteRenderer renderer2d;
        public Animator animator;
        public string State { get; private set; }
        float flashUntil;
        Color baseColor = Color.white;
        MaterialPropertyBlock block;
        public int Facing { get; private set; } = 1;
        void Awake() { ApplyProfile(); }
        public void ApplyProfile()
        {
            if (!visuals || !renderer2d || !animator) return;
            renderer2d.transform.localPosition = visuals.offset;
            renderer2d.transform.localScale = Vector3.one * visuals.scale;
            animator.runtimeAnimatorController = visuals.controller;
        }
        public void Face(float direction)
        {
            if (Mathf.Abs(direction) < .05f) return;
            Facing = direction > 0 ? 1 : -1;
            renderer2d.flipX = (Facing < 0) == visuals.sourceFacesRight;
        }
        public void Play(string state, bool restart = false)
        {
            if (!animator || (!restart && State == state)) return;
            State = state;
            animator.speed = 1;
            animator.Play(state, 0, 0);
        }
        public void Flash(float duration = .11f) { flashUntil = Time.time + duration; }
        public Vector2 RangedMuzzle()
            =>PalmPosition(visuals.rangedMuzzles);
        public Vector2 MeleePalm()
            =>PalmPosition(visuals.meleePalms);
        Vector2 PalmPosition(SpriteAnchor[] anchors)
        {
            if(anchors!=null)
                foreach(var anchor in anchors)
                    if(anchor.sprite==renderer2d.sprite)
                    {
                        var point=anchor.localPosition;
                        if(renderer2d.flipX)point.x=-point.x;
                        if(renderer2d.flipY)point.y=-point.y;
                        return renderer2d.transform.TransformPoint(point);
                    }
            return transform.TransformPoint(new Vector2(Facing*.6f,1.4f));
        }
        public void Tint(Color color) { baseColor = color; }
        void LateUpdate()
        {
            if (!renderer2d) return;
            renderer2d.color = baseColor;
            block ??= new MaterialPropertyBlock();
            renderer2d.GetPropertyBlock(block);block.SetFloat("_Flash",Mathf.Clamp01((flashUntil-Time.time)/.11f)*.85f);renderer2d.SetPropertyBlock(block);
        }
    }
}
