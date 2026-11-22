using System.Collections;
using UnityEngine;
namespace FrostForge
{
    public class ArenaHazard : MonoBehaviour
    {
        public static ArenaHazard Spawn(float x,float delay,float damage,float width=1.8f)
        {
            var go=new GameObject("Frost strike • marked floor");go.transform.position=new Vector3(x,-.92f,0);
            var h=go.AddComponent<ArenaHazard>();h.StartCoroutine(h.Sequence(delay,damage,width));return h;
        }
        IEnumerator Sequence(float delay,float damage,float width)
        {
            var a=CombatFeedback.I.assets;var sr=gameObject.AddComponent<SpriteRenderer>();sr.sprite=a.ring;sr.color=a.hotColor;sr.sortingOrder=12;
            transform.localScale=new Vector3(width,.22f,1);
            float t=0;
            while(t<delay)
            {t+=Time.deltaTime;sr.color=Color.Lerp(a.hotColor,Color.white,Mathf.PingPong(t*5,1));yield return null;}
            sr.enabled=false;
            var ice=CombatFeedback.I.Emit(a.shard,new Vector2(transform.position.x,.1f),1,Color.white,.7f,Vector2.zero);
            if(ice)ice.transform.localScale=new Vector3(width*.65f,3.4f,1);
            CombatFeedback.I.Burst(transform.position,a.frostColor,14,6);
            CombatFeedback.I.Ring(transform.position,width,a.frostColor,.4f);
            CombatFeedback.I.Sound(a.frost,.6f,Random.Range(.9f,1.1f));ArenaCamera.I.Shake(.12f,.18f);
            CombatActor.Strike(new Vector2(transform.position.x,.35f),new Vector2(width,2.7f),Faction.Hostile,new Hit(damage,transform.position,5));
            yield return new WaitForSeconds(.8f);Destroy(gameObject);
        }
        public static void Clear(){foreach(var h in FindObjectsByType<ArenaHazard>(FindObjectsSortMode.None))Destroy(h.gameObject);}
    }
}
