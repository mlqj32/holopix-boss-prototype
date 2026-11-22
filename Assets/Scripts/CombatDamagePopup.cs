using UnityEngine;

namespace FrostForge
{
    // Actual accepted damage only. Screen labels never become gameplay colliders.
    public class CombatDamagePopup : MonoBehaviour
    {
        static int count;
        float age;bool heavy,player;string caption;Vector3 origin;GUIStyle style;
        public static void Show(Vector2 point,float amount,bool heavy,bool player)
        {
            if(amount<=0 || count>=14 || !CombatFeedback.I)return;
            var popup=new GameObject("Damage • "+Mathf.CeilToInt(amount)).AddComponent<CombatDamagePopup>();
            popup.origin=point+Vector2.up*.7f;popup.heavy=heavy;popup.player=player;popup.caption=Mathf.CeilToInt(amount).ToString();
        }
        void OnEnable(){count++;}void OnDisable(){count--;}
        void Update(){age+=Time.deltaTime;if(age>.65f)Destroy(gameObject);}
        void OnGUI()
        {
            if(!Camera.main || !CombatFeedback.I || (GameFlow.I && (GameFlow.I.Cinematic || GameFlow.I.Paused || GameFlow.I.Dialogue || GameFlow.I.Results || GameFlow.I.Lost)))return;
            var point=Camera.main.WorldToScreenPoint(origin+Vector3.up*age*.8f);if(point.z<=0)return;
            style??=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,font=CombatFeedback.I.assets.uiFont?CombatFeedback.I.assets.uiFont:CombatFeedback.I.assets.font,fontStyle=FontStyle.Bold};
            float scale=Mathf.Clamp(Screen.height/900f,.65f,1.6f)*(1+.18f*Mathf.Exp(-age*18));
            style.fontSize=Mathf.RoundToInt((heavy?32:23)*scale);
            float alpha=Mathf.Clamp01((.65f-age)/.22f);var rect=new Rect(point.x-70,Screen.height-point.y-30,140,60);
            style.normal.textColor=new Color(0,0,0,alpha*.9f);GUI.Label(new Rect(rect.x+2,rect.y+2,rect.width,rect.height),caption,style);
            var color=player?new Color(1,.36f,.4f):heavy?new Color(1,.84f,.45f):new Color(1,.97f,.92f);
            color.a=alpha;style.normal.textColor=color;GUI.Label(rect,caption,style);
        }
    }
}
