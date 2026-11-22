using UnityEngine;
using UnityEngine.Tilemaps;
namespace FrostForge
{
    public class EnvironmentPresentation : MonoBehaviour
    {
        public PrototypeAssets assets;
        public SpriteRenderer sky,workshop,pipes;
        public Tilemap ground,platforms;
        public Tile top,fill,platform;
        void Awake()
        {
            if(assets.arenaBackground)
            {
                // This art already contains its floor. Keep native Tilemap collision but
                // never draw the old tiles or leave invisible floating platforms behind.
                foreach(var renderer in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
                    if(renderer.name.StartsWith("Sky •") || renderer.name.StartsWith("Workshop •") || renderer.name.StartsWith("Pipes •") || renderer.name=="Floor glow" || renderer.name=="Reactor sigil")renderer.enabled=false;
                ground.GetComponent<TilemapRenderer>().enabled=false;
                platforms.gameObject.SetActive(false);
                return;
            }
            Fit(sky,assets.sky);Fit(workshop,assets.workshop);Fit(pipes,assets.pipes);
            foreach(var renderer in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            {
                if(renderer!=workshop && renderer.name.StartsWith("Workshop •"))Fit(renderer,assets.workshop);
                if(renderer!=pipes && renderer.name.StartsWith("Pipes •"))Fit(renderer,assets.pipes);
            }
            Replace(ground,top,assets.floorTop);Replace(ground,fill,assets.floorFill);Replace(platforms,platform,assets.platform);
            foreach(var map in new[]{ground,platforms})
            {map.RefreshAllTiles();map.GetComponent<TilemapCollider2D>().ProcessTilemapChanges();map.GetComponent<CompositeCollider2D>().GenerateGeometry();}
        }
        void Fit(SpriteRenderer renderer,Sprite sprite)
        {
            if(!renderer || !sprite)return;
            var old=renderer.sprite.bounds.size;var size=sprite.bounds.size;var scale=renderer.transform.localScale;
            renderer.transform.localScale=new Vector3(scale.x*old.x/size.x,scale.y*old.y/size.y,1);renderer.sprite=sprite;
        }
        void Replace(Tilemap map,Tile original,Sprite sprite)
        {
            if(!map || !original || !sprite)return;
            var copy=Instantiate(original);copy.sprite=sprite;copy.transform=Matrix4x4.identity;copy.color=Color.white;
            map.SwapTile(original,copy);
        }
    }
}
