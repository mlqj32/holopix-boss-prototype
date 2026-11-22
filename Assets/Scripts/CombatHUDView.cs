using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace FrostForge
{
    public class CombatHUDView : MonoBehaviour
    {
        public PrototypeAssets assets;
        public Canvas Canvas {get;private set;}
        readonly Color gold=new(.91f,.79f,.54f),pink=new(1,.55f,.69f),cyan=new(.4f,.86f,.96f),muted=new(.58f,.69f,.76f);
        readonly Color ink=new(.025f,.045f,.075f,.95f);
        RectTransform safe,playerPanel,bossPanel,dock,dialogue,overlay,actionPanel,hintPanel;
        Image hp,mp,hpTrail,bossHp,bossTrail,posture,qRing,qGlow,chargeBar;
        Text hpNumber,mpNumber,bossPhase,bossState,bossPercent,qStatus,actionText,objective,resourceText,dialogueLine,overlayTitle,overlayInfo,screenLabel,hintText,chargeText;
        readonly Text[] details=new Text[5];readonly Image[] shades=new Image[5];
        readonly Text[] bindingLabels=new Text[5];Text storyContinue,guideAttacks,guideResources,controlsFooter;
        Button pauseButton;GameObject retryButton;bool menuWasOpen;int promptLayout=-1;
        readonly Image[] skillArt=new Image[5];Image playerPortrait,storyPortrait;
        GameObject continueButton,guide,records;Text recordText;float healthLag=1,bossLag=1,controlsStarted=-1;bool wasReady;
        Sprite panelSprite;Font font;
        protected virtual void Start()
        {
            font=assets.uiFont?assets.uiFont:assets.font;panelSprite=assets.uiPanel;
            var host=new GameObject("Combat interface",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));host.transform.SetParent(transform,false);
            Canvas=host.GetComponent<Canvas>();Canvas.renderMode=RenderMode.ScreenSpaceOverlay;Canvas.sortingOrder=100;
            var scaler=host.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
            safe=Node("Safe area",host.transform,Vector2.zero,Vector2.zero);safe.anchorMin=Vector2.zero;safe.anchorMax=Vector2.one;safe.offsetMin=safe.offsetMax=Vector2.zero;
            if(!FindFirstObjectByType<EventSystem>())
            {var input=new GameObject("UI input",typeof(EventSystem),typeof(InputSystemUIInputModule));input.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();}
            var module=EventSystem.current?EventSystem.current.GetComponent<InputSystemUIInputModule>():null;
            if(module && module.submit?.action!=null)
            {var action=module.submit.action;action.Disable();action.AddBinding("<Keyboard>/z");action.Enable();}
            BuildPlayer();BuildBoss();BuildDock();BuildDialogue();BuildOverlay();
            var meta=Node("Encounter title",safe,new Vector2(1,1),new Vector2(1,1));meta.anchoredPosition=new Vector2(-48,-42);meta.sizeDelta=new Vector2(400,80);
            Label(meta,"霜 炉 工 坊",new Rect(0,0,400,28),22,gold,TextAnchor.MiddleRight);
            objective=Label(meta,"",new Rect(0,34,400,30),16,muted,TextAnchor.MiddleRight);
            pauseButton=Button(meta,"Ⅱ",new Rect(354,82,46,34),()=>GameFlow.I.SetPause(true));
            actionPanel=Panel("Action readout",safe,new Vector2(1,0),new Vector2(-48,174),new Vector2(600,38),null,false);actionPanel.pivot=new Vector2(1,0);
            actionPanel.GetComponent<Image>().color=Color.clear;
            actionText=Label(actionPanel,"",new Rect(0,0,600,38),20,gold,TextAnchor.MiddleRight);
            resourceText=Label(playerPanel,"",new Rect(18,154,390,24),15,pink);
            hintPanel=Panel("Context caption",safe,new Vector2(0,0),new Vector2(48,44),new Vector2(660,62),null,false);
            hintText=Label(hintPanel,"",new Rect(20,10,620,44),18,new Color(.83f,.87f,.91f));
            overlay.SetAsLastSibling();
            RefreshBindings();
        }
        RectTransform Node(string name,Transform parent,Vector2 anchor,Vector2 pivot)
        {
            var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);
            var rect=go.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=anchor;rect.pivot=pivot;return rect;
        }
        RectTransform At(string name,Transform parent,Rect r)
        {var rect=Node(name,parent,new Vector2(0,1),new Vector2(0,1));rect.anchoredPosition=new Vector2(r.x,-r.y);rect.sizeDelta=r.size;return rect;}
        Image Image(Transform parent,string name,Rect r,Sprite sprite,Color color)
        {var image=At(name,parent,r).gameObject.AddComponent<Image>();image.sprite=sprite;image.color=color;image.raycastTarget=false;return image;}
        RectTransform Panel(string name,Transform parent,Vector2 anchor,Vector2 position,Vector2 size,Sprite skin=null,bool border=true)
        {
            var rect=Node(name,parent,anchor,anchor);rect.anchoredPosition=position;rect.sizeDelta=size;
            var image=rect.gameObject.AddComponent<Image>();image.sprite=skin?skin:panelSprite;image.type=UnityEngine.UI.Image.Type.Sliced;image.color=skin?Color.white:ink;image.raycastTarget=false;
            if(border)
            {
                Image(rect,"Top glint",new Rect(16,0,size.x-32,1),null,new Color(gold.r,gold.g,gold.b,.5f));
                Image(rect,"Inset rail",new Rect(16,size.y-2,size.x-32,1),null,new Color(.35f,.58f,.68f,.25f));
                Image(rect,"Gold notch",new Rect(0,18,3,24),null,gold);
            }
            return rect;
        }
        Text Label(Transform parent,string value,Rect rect,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft)
        {
            var text=At(value.Length>0?value:"Live label",parent,rect).gameObject.AddComponent<Text>();
            text.font=font;text.fontSize=size;text.text=value;text.color=color;text.alignment=align;text.raycastTarget=false;
            // CJK fonts have taller ascent/descent metrics than the old pixel font.
            // Center glyphs in their designed slots without discarding whole lines.
            text.horizontalOverflow=HorizontalWrapMode.Wrap;text.verticalOverflow=VerticalWrapMode.Overflow;
            var shadow=text.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color(0,0,0,.6f);shadow.effectDistance=new Vector2(0,-1);return text;
        }
        Image Fill(Transform parent,string name,Rect rect,Color color,bool track=true)
        {
            if(track)Image(parent,name+" track",rect,null,new Color(.13f,.2f,.26f,.9f));
            var fill=Image(parent,name,rect,assets.uiWhite,color);fill.type=UnityEngine.UI.Image.Type.Filled;fill.fillMethod=UnityEngine.UI.Image.FillMethod.Horizontal;fill.fillOrigin=0;return fill;
        }
        Button Button(Transform parent,string title,Rect rect,UnityEngine.Events.UnityAction action)
        {
            var host=At(title,parent,rect);var image=host.gameObject.AddComponent<Image>();image.sprite=panelSprite;image.type=UnityEngine.UI.Image.Type.Sliced;image.color=Color.white;
            var button=host.gameObject.AddComponent<Button>();button.targetGraphic=image;button.onClick.AddListener(action);
            var colors=button.colors;colors.normalColor=new Color(.09f,.16f,.22f,.97f);colors.highlightedColor=new Color(.22f,.33f,.41f);
            colors.selectedColor=new Color(.3f,.42f,.5f);colors.pressedColor=new Color(.34f,.3f,.22f);button.colors=colors;
            Label(host,title,new Rect(8,0,rect.width-16,rect.height),19,gold,TextAnchor.MiddleCenter);return button;
        }
        void BuildPlayer()
        {
            playerPanel=Panel("Rovi vitals",safe,new Vector2(0,1),new Vector2(48,-42),new Vector2(410,146),assets.playerHudFrame);
            playerPortrait=Image(playerPanel,"Portrait",new Rect(8,9,87,127),assets.uiPortrait?assets.uiPortrait:assets.player.DialoguePortrait(false),Color.white);playerPortrait.preserveAspect=true;
            Image(playerPanel,"Portrait divider",new Rect(103,22,1,100),null,new Color(gold.r,gold.g,gold.b,.3f));
            Label(playerPanel,"萝薇",new Rect(120,13,150,33),26,gold);Label(playerPanel,"ROVI",new Rect(120,46,110,18),11,muted);
            hpNumber=Label(playerPanel,"",new Rect(235,42,151,24),16,new Color(.97f,.91f,.91f),TextAnchor.MiddleRight);
            hpTrail=Fill(playerPanel,"Health loss",new Rect(120,74,266,13),new Color(.93f,.79f,.58f));hp=Fill(playerPanel,"Health",new Rect(120,74,266,13),pink,false);
            mpNumber=Label(playerPanel,"",new Rect(120,96,266,21),16,cyan);mp=Fill(playerPanel,"MP",new Rect(120,122,266,6),cyan);
            for(int i=1;i<10;i++)Image(playerPanel,"MP divider",new Rect(120+i*26.6f,122,2,6),null,ink);
        }
        void BuildBoss()
        {
            bossPanel=Panel("Guardian encounter",safe,new Vector2(.5f,1),new Vector2(0,-36),new Vector2(760,114),assets.bossHudFrame);
            bossPhase=Label(bossPanel,"PHASE 01",new Rect(30,15,145,20),12,gold);
            Label(bossPanel,"霜炉守卫",new Rect(170,9,420,36),27,new Color(.92f,.91f,.85f),TextAnchor.MiddleCenter);
            Label(bossPanel,"F R O S T F O R G E   S E N T I N E L",new Rect(190,44,380,17),10,muted,TextAnchor.MiddleCenter);
            bossPercent=Label(bossPanel,"",new Rect(600,18,130,22),14,gold,TextAnchor.MiddleRight);
            bossTrail=Fill(bossPanel,"Boss health loss",new Rect(30,69,700,11),gold);bossHp=Fill(bossPanel,"Boss health",new Rect(30,69,700,11),cyan,false);
            Label(bossPanel,"破甲",new Rect(30,88,43,18),11,muted);posture=Fill(bossPanel,"Armor break",new Rect(75,95,170,3),gold);
            bossState=Label(bossPanel,"",new Rect(275,85,455,24),14,muted,TextAnchor.MiddleRight);
        }
        void BuildDock()
        {
            dock=Node("Skill dock",safe,new Vector2(1,0),new Vector2(1,0));dock.anchoredPosition=new Vector2(-48,40);dock.sizeDelta=new Vector2(600,120);
            string[] names={"星屑连击","星芒","贯星","冲刺","星辉断章"};string[] keys={"X","A","S","C","D"};
            Sprite[] icons={assets.meleeIcon,assets.rangedIcon,assets.chargedIcon,assets.dashIcon,assets.ultimateIcon};float x=0;
            for(int i=0;i<5;i++)
            {
                float width=i==4?168:98;var card=At(names[i],dock,new Rect(x,0,width,120));x+=width+10;
                var background=card.gameObject.AddComponent<Image>();background.sprite=assets.uiSkillCard?assets.uiSkillCard:panelSprite;background.type=UnityEngine.UI.Image.Type.Sliced;background.color=ink;background.raycastTarget=false;
                Image(card,"Edge",new Rect(10,0,width-20,1),null,i==4?gold:new Color(.5f,.65f,.75f,.5f));
                if(i==4)
                {
                    qGlow=Image(card,"Ready halo",new Rect(49,10,70,70),assets.uiDial,new Color(1,.8f,.5f,.15f));
                    qRing=Image(card,"Charge orbit",new Rect(49,10,70,70),assets.uiDial,gold);qRing.type=UnityEngine.UI.Image.Type.Filled;qRing.fillMethod=UnityEngine.UI.Image.FillMethod.Radial360;qRing.fillOrigin=2;
                }
                skillArt[i]=Image(card,"Skill art",new Rect((width-46)/2,23,46,46),icons[i],i==4?gold:i==1||i==2?cyan:pink);skillArt[i].preserveAspect=true;
                bindingLabels[i]=Label(card,keys[i],new Rect(9,4,50,22),14,gold);Label(card,names[i],new Rect(3,76,width-6,23),i==4?19:17,new Color(.88f,.9f,.94f),TextAnchor.MiddleCenter);
                details[i]=Label(card,"",new Rect(3,99,width-6,20),14,muted,TextAnchor.MiddleCenter);
                shades[i]=Image(card,"Unavailable",new Rect(9,18,width-18,56),null,new Color(.01f,.02f,.04f,.48f));
            }
            qStatus=details[4];var chargeMeter=At("Charge meter",dock,new Rect(219,-13,80,3));
            chargeBar=Fill(chargeMeter,"Charged shot channel",new Rect(0,0,80,3),gold);
            chargeText=Label(dock,"",new Rect(142,-43,235,24),14,gold,TextAnchor.MiddleCenter);
        }
        void BuildDialogue()
        {
            dialogue=Panel("Story dialogue",safe,new Vector2(.5f,0),new Vector2(0,148),new Vector2(1320,200),assets.dialogueFrame);
            storyPortrait=Image(dialogue,"Speaker",new Rect(14,10,182,178),assets.player.DialoguePortrait(false),Color.white);storyPortrait.preserveAspect=true;
            Label(dialogue,"萝薇",new Rect(225,18,300,35),25,gold);Image(dialogue,"Speaker rail",new Rect(225,58,1050,1),null,new Color(gold.r,gold.g,gold.b,.2f));
            dialogueLine=Label(dialogue,"",new Rect(225,72,1045,78),26,new Color(.93f,.94f,.97f));storyContinue=Label(dialogue,"Z / Enter   继续",new Rect(1000,163,270,24),15,cyan,TextAnchor.MiddleRight);
        }
        void BuildOverlay()
        {
            overlay=Node("Pause and result screen",safe,Vector2.zero,Vector2.zero);overlay.anchorMax=Vector2.one;overlay.offsetMin=overlay.offsetMax=Vector2.zero;
            var tint=overlay.gameObject.AddComponent<Image>();tint.color=new Color(.012f,.025f,.045f,.92f);
            var card=Panel("Menu composition",overlay,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1100,710));
            overlayTitle=Label(card,"",new Rect(65,32,970,74),42,gold,TextAnchor.MiddleCenter);overlayInfo=Label(card,"",new Rect(60,109,980,40),18,muted,TextAnchor.MiddleCenter);
            var g=At("Combat guide",card,new Rect(75,180,950,310));guide=g.gameObject;
            Label(g,"攻击组合",new Rect(0,0,420,32),22,gold);
            guideAttacks=Label(g,"",new Rect(0,42,470,240),18,new Color(.84f,.88f,.93f));
            Label(g,"资源与大招",new Rect(510,0,420,32),22,gold);
            guideResources=Label(g,"",new Rect(510,45,435,225),18,new Color(.84f,.88f,.93f));
            var r=At("Battle records",card,new Rect(90,190,920,290));records=r.gameObject;recordText=Label(r,"",new Rect(0,0,920,260),26,new Color(.86f,.9f,.95f),TextAnchor.MiddleCenter);
            continueButton=Button(card,"继续战斗",new Rect(75,540,290,62),()=>GameFlow.I.SetPause(false)).gameObject;
            retryButton=Button(card,"重新挑战",new Rect(405,540,290,62),()=>GameFlow.I.Retry()).gameObject;
            var screen=Button(card,"",new Rect(735,540,290,62),()=>GameFlow.I.GetComponent<DisplayOptions>()?.Toggle());screenLabel=screen.GetComponentInChildren<Text>();
            controlsFooter=Label(card,"",new Rect(75,635,950,30),14,muted,TextAnchor.MiddleCenter);
        }
        void RefreshBindings()
        {
            int layout=(CombatInput.UsingGamepad?1:0)+(CombatInput.PlayStation?2:0);if(layout==promptLayout)return;promptLayout=layout;
            string[] keys=CombatInput.UsingGamepad?new[]{CombatInput.PadWest,CombatInput.PadShoulder,CombatInput.PadTrigger,CombatInput.PadEast,CombatInput.PadNorth}:new[]{"X","A","S","C","D"};
            for(int i=0;i<5;i++)bindingLabels[i].text=keys[i];
            storyContinue.text=CombatInput.UsingGamepad?$"{CombatInput.PadSouth}   继续":"Z / Enter   继续";
            guideAttacks.text=$"← → / 左摇杆、十字键  移动\nZ / {CombatInput.PadSouth}  跳跃    X / {CombatInput.PadWest}  普攻\nC / {CombatInput.PadEast}  冲刺\nC → X / {CombatInput.PadEast} → {CombatInput.PadWest}  追击 · 12 MP\nA / {CombatInput.PadShoulder}  连射 · 9 MP\n按住 S / {CombatInput.PadTrigger} 后松开  贯穿 · 25 MP";
            guideResources.text=$"MP：近战命中 +10，消耗后稍候恢复\n自动回复每秒 8，精准闪避额外 +12\n星辉：造成伤害充能，精准闪避 +15\nD / {CombatInput.PadNorth}：星辉满格且冷却结束后释放\n大招不消耗 MP，演出期间战斗暂停";
            controlsFooter.text=$"方向键 / 十字键  选择   Z / Enter / {CombatInput.PadSouth}  确认\nEsc / {CombatInput.PadStart}  暂停或继续    F11 / Alt+Enter  全屏";
        }
        protected virtual void Update()
        {
            if(!Canvas || !GameFlow.I)return;var flow=GameFlow.I;var p=flow.player;var boss=flow.boss;var ult=p.GetComponent<PlayerUltimate>();
            CombatInput.RefreshDeviceHints();RefreshBindings();pauseButton.interactable=!flow.Paused && !flow.Dialogue && !flow.Lost && !flow.Results;
            Canvas.enabled=!flow.Cinematic;if(!Canvas.enabled)return;
            var area=Screen.safeArea;safe.anchorMin=new Vector2(area.x/Screen.width,area.y/Screen.height);safe.anchorMax=new Vector2(area.xMax/Screen.width,area.yMax/Screen.height);
            bossPanel.localScale=Vector3.one*Mathf.Clamp((safe.rect.width-1000)/760,.65f,1);
            // Keep the replacement desk live, including expression changes at the ending.
            playerPanel.GetComponent<Image>().sprite=assets.playerHudFrame?assets.playerHudFrame:panelSprite;
            bossPanel.GetComponent<Image>().sprite=assets.bossHudFrame?assets.bossHudFrame:panelSprite;
            dialogue.GetComponent<Image>().sprite=assets.dialogueFrame?assets.dialogueFrame:panelSprite;
            playerPanel.GetComponent<Image>().color=assets.playerHudFrame?Color.white:ink;
            bossPanel.GetComponent<Image>().color=assets.bossHudFrame?Color.white:ink;
            dialogue.GetComponent<Image>().color=assets.dialogueFrame?Color.white:ink;
            skillArt[0].sprite=assets.meleeIcon;skillArt[1].sprite=assets.rangedIcon;skillArt[2].sprite=assets.chargedIcon;skillArt[3].sprite=assets.dashIcon;skillArt[4].sprite=assets.ultimateIcon;
            storyPortrait.sprite=assets.player.DialoguePortrait(flow.Victorious);storyPortrait.enabled=storyPortrait.sprite;
            playerPortrait.sprite=assets.uiPortrait?assets.uiPortrait:assets.player.DialoguePortrait(false);playerPortrait.enabled=playerPortrait.sprite;
            float health=p.Health/p.maxHealth,bossHealth=boss.Health/boss.maxHealth;
            healthLag=Mathf.MoveTowards(healthLag,health,Time.unscaledDeltaTime*.38f);bossLag=Mathf.MoveTowards(bossLag,bossHealth,Time.unscaledDeltaTime*.24f);
            hp.fillAmount=health;hpTrail.fillAmount=healthLag;mp.fillAmount=p.Energy/100;
            hpNumber.text=$"{Mathf.CeilToInt(p.Health)} / {p.maxHealth:0}";mpNumber.text=$"MP   {Mathf.FloorToInt(p.Energy)} / 100";
            bool low=Time.unscaledTime<p.ResourceWarningUntil;mp.color=low?pink:cyan;resourceText.text=low?"MP 不足 · 近战命中回复魔力":"";
            bossPanel.gameObject.SetActive(boss.Engaged && !boss.Dead && !flow.Results);bossHp.fillAmount=bossHealth;bossTrail.fillAmount=bossLag;posture.fillAmount=boss.PostureRatio;bossPercent.text=$"{bossHealth*100:0}%";
            bossPhase.text=$"PHASE 0{boss.Phase}";bossHp.color=boss.Phase==3?new Color(1,.63f,.3f):cyan;
            bossState.text=boss.Exposed?"核心暴露  ·  伤害 ×1.4":SkillCaption(boss.CurrentSkill);bossState.color=boss.Exposed?gold:muted;
            qRing.fillAmount=ult.Charge/100;qGlow.color=new Color(1,.8f,.5f,ult.Ready?.35f+Mathf.Sin(Time.unscaledTime*3)*.12f:.04f);
            qStatus.text=ult.Active?"释放中":ult.Ready?"100%  ·  可释放":ult.CooldownRemaining>0?$"{ult.Charge:0}%  ·  冷却 {ult.CooldownRemaining:0.0}s":$"{ult.Charge:0}%  ·  命中充能";qStatus.color=ult.Ready?gold:muted;
            details[0].text="命中 +10 MP";details[1].text="9 MP";details[2].text=p.Charging?$"蓄力 {p.ShotCharge*100:0}%":"25 MP · 蓄力";details[3].text=p.DashCooldown>0?$"{p.DashCooldown:0.0}s":"闪避 / 追击";
            shades[0].enabled=false;shades[1].enabled=p.Energy<PlayerController.ShotCost;shades[2].enabled=p.Energy<PlayerController.ChargedShotCost;shades[3].enabled=p.DashCooldown>0;shades[4].enabled=!ult.Ready;
            chargeBar.transform.parent.gameObject.SetActive(p.Charging);chargeBar.fillAmount=p.ShotCharge;chargeText.text=p.Charging?(p.ShotCharge>=1?"蓄力完成 · 松开释放":"凝聚星辉……"):"";
            dock.gameObject.SetActive(!flow.Dialogue && !flow.Lost && !flow.Results);dialogue.gameObject.SetActive(flow.Dialogue && !flow.Paused);dialogueLine.text=flow.Line;
            if(flow.ControlsEnabled && controlsStarted<0)controlsStarted=Time.unscaledTime;
            hintPanel.gameObject.SetActive(!flow.Dialogue && !flow.Paused && !flow.Lost && !flow.Results && (!string.IsNullOrEmpty(flow.Line)||Time.unscaledTime-controlsStarted<12));
            hintText.text=!string.IsNullOrEmpty(flow.Line)?"萝薇："+flow.Line:$"近战回能 · 精准闪避充能\n{CombatInput.PauseHint}  查看战斗指南";
            actionText.text=Time.unscaledTime<p.ActionCaptionUntil?p.ActionCaption:ult.Ready?$"星辉已满 · {CombatInput.UltimateHint} 释放":"";actionPanel.gameObject.SetActive(!flow.Dialogue && !flow.Lost && !flow.Results && !string.IsNullOrEmpty(actionText.text));
            objective.text=boss.Engaged?$"遭遇战   {TimeSpan.FromSeconds(flow.Elapsed):mm\\:ss}":flow.Objective;
            bool show=flow.Paused || flow.Lost || flow.Results;overlay.gameObject.SetActive(show);
            if(show)
            {
                overlayTitle.text=flow.Paused?"战 斗 暂 停":flow.Lost?"星辉尚未熄灭":"霜 炉 已 停 止";
                overlayInfo.text=flow.Paused?"以近战恢复魔力，用追击与贯星创造破甲机会。":flow.Lost?"观察预警，保留一次冲刺；核心暴露时集中进攻。":"警报解除。将这段见闻，记进日记。";
                guide.SetActive(flow.Paused || flow.Lost);records.SetActive(flow.Results && !flow.Paused);
                recordText.text=$"战斗用时    {TimeSpan.FromSeconds(flow.Elapsed):mm\\:ss}\n\n近战命中  {p.MeleeHits}      精准闪避  {p.PerfectDodges}\n\n星芒追击  {p.DashStrikes}      蓄力贯星  {p.ChargedShots}";
                continueButton.SetActive(flow.Paused);screenLabel.text=DisplayOptions.IsFullscreen?"切换窗口":"切换全屏";
            }
            if(EventSystem.current)
            {
                // The A/Z that closes the final story line must not also submit
                // the newly selected Retry button on the result screen.
                EventSystem.current.sendNavigationEvents=show && menuWasOpen;
                if(show && (!menuWasOpen || !EventSystem.current.currentSelectedGameObject))EventSystem.current.SetSelectedGameObject(flow.Paused?continueButton:retryButton);
                else if(!show && menuWasOpen)EventSystem.current.SetSelectedGameObject(null);
            }
            menuWasOpen=show;
            if(ult.Ready && !wasReady && Time.time>1)CombatFeedback.I.Sound(assets.phase,.14f,1.4f);wasReady=ult.Ready;
        }
        string SkillCaption(string key)=>key switch
        {
            "FROST FAN"=>"霜晶扇射", "GLACIAL CASCADE"=>"连锁落冰", "CORE LUNGE"=>"核心突进", "RIME WAVE • JUMP"=>"贴地霜浪",
            "REPAIR SENTRIES"=>"侦察机部署", "WHITEOUT PROTOCOL"=>"白化协议", "CORE OVERDRIVE"=>"核心过载", "REPOSITION"=>"战术机动", "CORE BREAK"=>"核心破防", _=>"霜炉守卫"
        };
    }
}
