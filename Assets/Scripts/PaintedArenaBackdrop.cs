using UnityEngine;

namespace FrostForge
{
    // The painted floor is real world scenery. It must never follow the camera:
    // moving a combined floor/background erased the sense of travelling through space.
    [ExecuteAlways,DefaultExecutionOrder(200)]
    public class PaintedArenaBackdrop : MonoBehaviour
    {
        public PrototypeAssets assets;
        public SpriteRenderer image;
        public float floorY=-1;
        public float worldWidth=42,anchorX=11;
        SpriteRenderer west,east;
        public void Align(Camera camera)
        {
            if(!camera || !image || !assets || !assets.arenaBackground)return;
            image.sprite=assets.arenaBackground;
            float fraction=1-assets.arenaGroundLineFromTop;
            float aspect=image.sprite.bounds.size.x/image.sprite.bounds.size.y;
            float width=worldWidth,height=width/aspect;
            transform.position=new Vector3(anchorX,floorY+(.5f-fraction)*height,0);
            transform.localScale=new Vector3(width/image.sprite.bounds.size.x,height/image.sprite.bounds.size.y,1);
            EnsureContinuation(ref west,"Painted continuation west",-1);
            EnsureContinuation(ref east,"Painted continuation east",1);
        }
        void EnsureContinuation(ref SpriteRenderer copy,string name,int side)
        {
            if(!copy)
            {
                var child=transform.Find(name);
                if(!child){child=new GameObject(name,typeof(SpriteRenderer)).transform;child.SetParent(transform,false);}
                copy=child.GetComponent<SpriteRenderer>();
            }
            copy.sprite=image.sprite;copy.sharedMaterial=image.sharedMaterial;copy.color=image.color;
            copy.sortingLayerID=image.sortingLayerID;copy.sortingOrder=image.sortingOrder;
            copy.transform.localPosition=Vector3.right*(side*image.sprite.bounds.size.x);
            copy.transform.localScale=Vector3.one;
        }
        void LateUpdate(){Align(Camera.main);}
    }
}
