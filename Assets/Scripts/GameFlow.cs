using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

namespace FrostForge
{
    public class GameFlow : MonoBehaviour
    {
        public static GameFlow I;
        public PlayerController player;
        public GuardianBoss boss;
        public GameObject arenaLeftWall;
        public PrototypeAssets assets;
        public bool ControlsEnabled => !Paused && !Cinematic && (state==Flow.Explore || state==Flow.Battle);
        public bool Cinematic {get;private set;}
        public bool Victorious => state==Flow.WinDialogue || state==Flow.Results || state==Flow.WinHold;
        public bool Paused {get;private set;}
        public string Line {get;private set;}
        public bool Dialogue => state==Flow.Intro || state==Flow.WinDialogue;
        public bool Results => state==Flow.Results;
        public bool Lost => state==Flow.Defeat;
        public string Objective => state==Flow.Explore?"穿过工坊，查明异常的来源":"制止失控的霜炉守卫";
        enum Flow {Intro,Explore,Battle,Defeat,WinHold,WinDialogue,Results}
        Flow state;
        int dialogueIndex;
        bool retrying;
        float battleLineUntil,startedAt,endedAt=-1;
        public float Elapsed => Mathf.Max(0,(endedAt>=0?endedAt:Time.time)-startedAt);
        readonly string[] intro={"这里的供能管线结霜了……但炉心还亮着。先看看是什么在运转。","那些守卫好像分不清来人了。得让它们停下来，免得伤到其他人。"};
        readonly string[] ending={"警报停了……核心也冷下来了。先别靠近，等余能散尽。","把管线和守卫的反应记下来吧。修好之前，先提醒大家别靠近这里。"};
        void Awake()
        {
            I=this;Time.timeScale=1;state=Flow.Intro;Line=intro[0];startedAt=Time.time;
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-silentTest")>=0)AudioListener.volume=0;
            // RuntimeInitializeOnLoadMethod runs once per application, not on
            // SceneManager.LoadScene retries. Every fresh flow owns its BGM.
            if(!GetComponent<BackgroundMusic>())gameObject.AddComponent<BackgroundMusic>();
            if(!GetComponent<DisplayOptions>())gameObject.AddComponent<DisplayOptions>();
            Application.targetFrameRate=120;QualitySettings.vSyncCount=1;
        }
        void Update()
        {
            if(Cinematic)return;
            if(CombatInput.Pause && !Dialogue && !Lost && !Results)SetPause(!Paused);
            if(Paused)return;
            if(Dialogue && CombatInput.Confirm){CombatInput.ConsumeGameplayForFrame();AdvanceDialogue();return;}
            if((Lost || Results) && ((Keyboard.current?.rKey.wasPressedThisFrame??false) || CombatInput.Confirm))Retry();
            if(state==Flow.Explore && player.transform.position.x>-2.4f)StartBattle();
            if(!Dialogue && Time.time>battleLineUntil)Line=null;
        }
        public void AdvanceDialogue()
        {
            if(!Dialogue)return;dialogueIndex++;
            var lines=state==Flow.Intro?intro:ending;
            if(dialogueIndex<lines.Length){Line=lines[dialogueIndex];return;}
            Line=null;
            if(state==Flow.Intro)state=Flow.Explore;else state=Flow.Results;
            dialogueIndex=0;
        }
        public void StartBattle()
        {
            startedAt=Time.time;endedAt=-1;state=Flow.Battle;arenaLeftWall.SetActive(true);boss.Engage();
            BattleLine("核心周围的护甲在开合。等它出手后，再靠近。",3.5f);
            CombatFeedback.I.Sound(assets.phase,.6f,.85f);
        }
        public void BattleLine(string text,float seconds){Line=text;battleLineUntil=Time.time+seconds;}
        public void Defeat(){if(state==Flow.Defeat)return;endedAt=Time.time;state=Flow.Defeat;Line=null;Projectile.ClearHostile();ArenaHazard.Clear();}
        public void Victory(){if(Victorious)return;endedAt=Time.time;arenaLeftWall.SetActive(false);StartCoroutine(WinSequence());}
        IEnumerator WinSequence()
        {state=Flow.WinHold;Line=null;yield return new WaitForSeconds(2);state=Flow.WinDialogue;dialogueIndex=0;Line=ending[0];CombatFeedback.I.Sound(assets.victory,.65f);}
        public void SetPause(bool pause){Paused=pause;CombatInput.ConsumeGameplayForFrame();RefreshClock();}
        public bool BeginCinematic()
        {if(!ControlsEnabled)return false;Cinematic=true;RefreshClock();return true;}
        public void EndCinematic(){Cinematic=false;RefreshClock();}
        public void RefreshClock(){Time.timeScale=Paused || Cinematic || (CombatFeedback.I && CombatFeedback.I.HitStopped)?0:1;}
        public void Retry(){if(retrying)return;retrying=true;CombatInput.ConsumeGameplayForFrame();Time.timeScale=1;CombatInput.simulated=false;SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);}
    }
}
