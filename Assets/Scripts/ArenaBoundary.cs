using UnityEngine;

namespace FrostForge
{
    // A visible ice seal shares the existing wall's transform and activation.
    // It never adds a second collider or blocks the middle of the arena.
    public class ArenaBoundary : MonoBehaviour
    {
        public PrototypeAssets assets;
        public float floorY=-1,height=8.5f;
        Transform seal;SpriteRenderer beam;
        void Start(){Build();}
        public void Build()
        {
            if(!assets)return;
            seal=transform.Find("Visible frost seal");
            if(seal){beam=seal.Find("Frost core")?.GetComponent<SpriteRenderer>();return;}
            seal=new GameObject("Visible frost seal").transform;seal.SetParent(transform,false);
            float bottom=floorY-transform.position.y;
            SpriteRenderer Part(string name,Sprite sprite,Vector2 point,Vector2 size,Color color,int order,float angle=0)
            {
                var child=new GameObject(name,typeof(SpriteRenderer));child.transform.SetParent(seal,false);child.transform.localPosition=point;
                child.transform.localScale=new Vector3(size.x/Mathf.Max(.01f,sprite.bounds.size.x),size.y/Mathf.Max(.01f,sprite.bounds.size.y),1);
                child.transform.localRotation=Quaternion.Euler(0,0,angle);
                var renderer=child.GetComponent<SpriteRenderer>();renderer.sprite=sprite;renderer.color=color;renderer.sortingOrder=order;return renderer;
            }
            var ice=new Color(.36f,.8f,1,.42f);
            Part("Cold halo",assets.glow,new Vector2(0,bottom+height*.5f),new Vector2(.65f,height),new Color(.2f,.65f,1,.22f),14);
            beam=Part("Frost core",assets.glow,new Vector2(0,bottom+height*.5f),new Vector2(.28f,height),new Color(.65f,.95f,1,.8f),17);
            if(assets.additive)beam.sharedMaterial=assets.additive;
            for(int i=0;i<12;i++)
            {
                int side=i%2==0?-1:1;float y=bottom+.4f+(i/2)*1.3f;
                Part("Ice facet "+i,assets.shard,new Vector2(side*.12f,y),new Vector2(.18f,.9f),ice,16,side*22);
            }
            for(int i=0;i<7;i++)
            {
                float x=(i-3)*.16f;float h=1.3f-Mathf.Abs(i-3)*.2f;
                Part("Ground crystal "+i,assets.shard,new Vector2(x,bottom+h*.4f),new Vector2(.23f,h),new Color(.3f,.68f,.9f,.85f),19,-x*35);
            }
            Part("Ground reflection",assets.glow,new Vector2(0,bottom+.04f),new Vector2(1.6f,.18f),new Color(.3f,.8f,1,.6f),18);
        }
        void Update()
        {
            if(!beam || (GameFlow.I && (GameFlow.I.Cinematic || GameFlow.I.Paused)))return;
            beam.color=new Color(.65f,.95f,1,.76f+Mathf.Sin(Time.time*2.1f)*.08f);
        }
    }
}
