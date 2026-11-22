using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FrostForge
{
    public class DisplayOptions : MonoBehaviour
    {
        const string Preference="FrostForge.Fullscreen";
        int windowWidth=1600,windowHeight=900;
        public static bool IsFullscreen=>Screen.fullScreenMode!=FullScreenMode.Windowed;
        public static bool TogglePressed
        {
            get
            {
                var k=Keyboard.current;if(k==null)return false;
                bool alt=k.leftAltKey.isPressed || k.rightAltKey.isPressed;
                return k.f11Key.wasPressedThisFrame || alt && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {if(GameFlow.I && !GameFlow.I.GetComponent<DisplayOptions>())GameFlow.I.gameObject.AddComponent<DisplayOptions>();}
        void Start()
        {
            // Regression runners and user-supplied command-line display options win.
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-screen-fullscreen")>=0)return;
            SetFullscreen(PlayerPrefs.GetInt(Preference,1)!=0,false);
        }
        void Update()
        {
            if(TogglePressed)Toggle();
        }
        public void Toggle()=>SetFullscreen(!IsFullscreen);
        public void SetFullscreen(bool fullscreen,bool remember=true)
        {
            if(fullscreen)
            {
                if(!IsFullscreen){windowWidth=Screen.width;windowHeight=Screen.height;}
                var resolution=Screen.currentResolution;
                Screen.SetResolution(resolution.width,resolution.height,FullScreenMode.FullScreenWindow);
            }
            else
            {
                int maxWidth=Mathf.Max(640,Screen.currentResolution.width-80),maxHeight=Mathf.Max(360,Screen.currentResolution.height-100);
                Screen.SetResolution(Mathf.Min(windowWidth,maxWidth),Mathf.Min(windowHeight,maxHeight),FullScreenMode.Windowed);
            }
            if(remember){PlayerPrefs.SetInt(Preference,fullscreen?1:0);PlayerPrefs.Save();}
        }
    }
}
