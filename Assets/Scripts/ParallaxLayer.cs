using UnityEngine;
namespace FrostForge
{
    public class ParallaxLayer : MonoBehaviour
    {
        public float factor=.08f;
        Vector3 origin;
        void Awake(){origin=transform.position;}
        void LateUpdate(){if(ArenaCamera.I)transform.position=origin+Vector3.right*ArenaCamera.I.transform.position.x*factor;}
    }
}
