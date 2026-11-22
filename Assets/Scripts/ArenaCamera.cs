using UnityEngine;
namespace FrostForge
{
    public class ArenaCamera : MonoBehaviour
    {
        public static ArenaCamera I;
        public Transform player;
        public GuardianBoss boss;
        public float minX=-13,maxX=11,orthoSize=6,centerY=2.7f;
        public float levelLeft=-27,levelRight=26;
        public float arenaLeft=-3.4f,arenaRight=26,boundaryMargin=.65f;
        public bool fixedForCapture;
        public float horizontalDeadZone=1.25f,followDamping=.3f,battleOrthoSize=6.5f;
        Vector3 smooth,velocity;float shakeUntil,shakeForce;
        void Awake(){I=this;smooth=transform.position;GetComponent<Camera>().orthographicSize=orthoSize;}
        public void Shake(float force,float seconds){shakeForce=Mathf.Max(shakeForce,Mathf.Min(force,.16f));shakeUntil=Mathf.Max(shakeUntil,Time.unscaledTime+seconds);}
        void LateUpdate()
        {
            if(GameFlow.I && (GameFlow.I.Cinematic || GameFlow.I.Paused))return;
            if(!player || fixedForCapture)return;
            var camera=GetComponent<Camera>();
            bool battle=boss && boss.Engaged && !boss.Dead;
            float focus=player.position.x+(battle?0:1.2f);
            float delta=focus-smooth.x;
            float x=Mathf.Abs(delta)>horizontalDeadZone?focus-Mathf.Sign(delta)*horizontalDeadZone:smooth.x;
            float left=battle?arenaLeft-boundaryMargin:levelLeft;
            float right=battle?arenaRight+boundaryMargin:levelRight;
            float goalSize=battle?Mathf.Min(battleOrthoSize,(right-left)/(2*camera.aspect)):orthoSize;
            camera.orthographicSize=Mathf.Lerp(camera.orthographicSize,goalSize,1-Mathf.Exp(-Time.unscaledDeltaTime*4));
            float halfWidth=camera.orthographicSize*camera.aspect;minX=left+halfWidth;maxX=right-halfWidth;
            x=minX<=maxX?Mathf.Clamp(x,minX,maxX):(left+right)*.5f;
            smooth=Vector3.SmoothDamp(smooth,new Vector3(x,centerY,-10),ref velocity,followDamping,18,Time.unscaledDeltaTime);
            Vector2 shake=Time.unscaledTime<shakeUntil?Random.insideUnitCircle*shakeForce:Vector2.zero;
            if(shake==Vector2.zero)shakeForce=0;
            // Keep combat shakes inside the same frame as the physical seals.
            // During the initial pan, allow the camera to enter the arena smoothly.
            if(battle && minX<=maxX && smooth.x>=minX-.01f && smooth.x<=maxX+.01f)
            {
                smooth.x=Mathf.Clamp(smooth.x,minX,maxX);
                shake.x=Mathf.Clamp(smooth.x+shake.x,minX,maxX)-smooth.x;
            }
            transform.position=smooth+(Vector3)shake;
        }
    }
}
