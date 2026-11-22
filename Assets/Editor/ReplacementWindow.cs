using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace FrostForge.Editor
{
    public class ReplacementWindow : EditorWindow
    {
        ActorVisuals actor;Texture2D sheet;int stateIndex,columns=8,rows=1,frameCount=8;float fps=12;bool loop=true;Vector2 scroll;
        Texture2D effectSheet;int effectIndex,effectColumns=8,effectRows=1,effectCount=8;
        bool showEnvironment=true,showEffects=true,showUI=true,showAudio;
        static readonly string[] EffectFields={"slash","ring","shard","muzzle"};
        static readonly string[] EffectLabels={"斩击 / 近战","冲击环 / 预警 / 阶段强化","冰晶 / 玩家弹 / BOSS弹 / 碎片","远程枪口光"};
        [MenuItem("霜炉工坊/素材替换工作台")]
        static void Open()=>GetWindow<ReplacementWindow>("素材替换");
        void OnEnable(){if(!actor)actor=AssetDatabase.LoadAssetAtPath<ActorVisuals>("Assets/Data/RoviVisuals.asset");}
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("只替换画面，保留战斗逻辑",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("先把透明背景动画图放进 Assets/Art/Imported，选择角色与动画状态，再导入整齐网格图。工具自动生成切片和动画，不需要编辑代码、动画事件或碰撞框。",MessageType.Info);
            actor=(ActorVisuals)EditorGUILayout.ObjectField("角色配置",actor,typeof(ActorVisuals),false);
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("主角")){actor=AssetDatabase.LoadAssetAtPath<ActorVisuals>("Assets/Data/RoviVisuals.asset");stateIndex=0;}
            if(GUILayout.Button("BOSS")){actor=AssetDatabase.LoadAssetAtPath<ActorVisuals>("Assets/Data/GuardianVisuals.asset");stateIndex=0;}
            if(GUILayout.Button("小怪")){actor=AssetDatabase.LoadAssetAtPath<ActorVisuals>("Assets/Data/SentryVisuals.asset");stateIndex=0;}
            EditorGUILayout.EndHorizontal();
            if(actor && actor.animations!=null)
            {
                stateIndex=Mathf.Clamp(stateIndex,0,actor.animations.Length-1);
                stateIndex=EditorGUILayout.Popup("要替换的状态",stateIndex,actor.animations.Select(s=>s.state).ToArray());
                sheet=(Texture2D)EditorGUILayout.ObjectField("透明网格动画图",sheet,typeof(Texture2D),false);
                columns=Mathf.Max(1,EditorGUILayout.IntField("列数",columns));rows=Mathf.Max(1,EditorGUILayout.IntField("行数",rows));
                frameCount=Mathf.Clamp(EditorGUILayout.IntField("有效帧数",frameCount),1,columns*rows);
                fps=Mathf.Clamp(EditorGUILayout.FloatField("播放帧率",fps),1,60);loop=EditorGUILayout.Toggle("循环",loop);
                EditorGUILayout.LabelField("读取顺序：从左上角开始，逐行读取。",EditorStyles.miniLabel);
                using(new EditorGUI.DisabledScope(!sheet || EditorApplication.isPlaying))
                    if(GUILayout.Button("替换此状态（自动切片 + 生成动画）",GUILayout.Height(36)))ImportGrid();
                GUILayout.Space(15);
                EditorGUI.BeginChangeCheck();
                float scale=EditorGUILayout.FloatField("角色显示缩放",actor.scale);
                Vector2 offset=EditorGUILayout.Vector2Field("相对脚底/中心偏移",actor.offset);
                bool right=EditorGUILayout.Toggle("源图片默认朝右",actor.sourceFacesRight);
                if(EditorGUI.EndChangeCheck())
                {Undo.RecordObject(actor,"Adjust actor visuals");actor.scale=Mathf.Max(.01f,scale);actor.offset=offset;actor.sourceFacesRight=right;EditorUtility.SetDirty(actor);AssetDatabase.SaveAssets();}
                if(GUILayout.Button("定位角色配置 / 所有动画槽位"))Selection.activeObject=actor;
                if(actor.name.Contains("Rovi"))
                    DrawFields(actor,new[]{"portrait","alertPortrait","relievedPortrait"},new[]{"通用对话立绘（可选）","开场·警惕表情（可选）","战后·松一口气表情（可选）"});
            }
            GUILayout.Space(15);EditorGUILayout.LabelField("技能图片 / 场景图片 / 音效",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Presentation.asset 集中保存斩击、冰晶、冲击环、枪口光、背景、Tile贴图和全部音效。将生成的新图片拖到对应槽位即可。场景已经使用原生Tilemap，可以直接刷地形。",MessageType.None);
            if(GUILayout.Button("打开完整素材配置"))Selection.activeObject=AssetDatabase.LoadAssetAtPath<PrototypeAssets>("Assets/Data/Presentation.asset");
            var presentation=AssetDatabase.LoadAssetAtPath<PrototypeAssets>("Assets/Data/Presentation.asset");
            if(presentation)
            {
                showEnvironment=EditorGUILayout.Foldout(showEnvironment,"场景分层 / Tile 地形",true);
                if(showEnvironment)DrawFields(presentation,new[]{"arenaBackground","arenaGroundLineFromTop","sky","workshop","pipes","floorTop","floorFill","platform"},new[]{"完整BOSS场景（已含地面）","画中地面高度（自顶向下比例）","远景天空","工坊背景层","管道中景层","地面顶边 Tile","地面填充 Tile","平台 Tile"});
                showEffects=EditorGUILayout.Foldout(showEffects,"技能特效 / 网格序列帧",true);
                if(showEffects)
                {
                    DrawFields(presentation,new[]{"slash","ring","shard","muzzle","spark","glow"},new[]{"斩击纹理","冲击环 / 法阵纹理","冰晶 / 弹体纹理","枪口光纹理","火花纹理","柔光纹理"});
                    EditorGUILayout.HelpBox("单图直接替换上方 Sprite。动画大图用下方导入：斩击、环、枪口光按技能特效寿命播放一次，弹体以15fps循环；战斗暂停时同步冻结。序列帧共享原有技能时机。",MessageType.Info);
                    effectIndex=EditorGUILayout.Popup("动画用途",effectIndex,EffectLabels);
                    effectSheet=(Texture2D)EditorGUILayout.ObjectField("透明特效网格图",effectSheet,typeof(Texture2D),false);
                    effectColumns=Mathf.Max(1,EditorGUILayout.IntField("特效列数",effectColumns));effectRows=Mathf.Max(1,EditorGUILayout.IntField("特效行数",effectRows));
                    effectCount=Mathf.Clamp(EditorGUILayout.IntField("特效有效帧数",effectCount),1,effectColumns*effectRows);
                    using(new EditorGUI.DisabledScope(!effectSheet || EditorApplication.isPlaying))
                        if(GUILayout.Button("导入此特效动画（自动切片并接入）"))ImportEffect(presentation);
                    if(GUILayout.Button("清空所选用途的动画，恢复单张纹理"))
                    {var data=new SerializedObject(presentation);data.FindProperty(EffectFields[effectIndex]+"Frames").arraySize=0;data.ApplyModifiedProperties();AssetDatabase.SaveAssets();}
                    DrawFields(presentation,new[]{"slashFrames","ringFrames","shardFrames","muzzleFrames"},new[]{"斩击帧（可直接拖序列帧）","环动画帧","弹体动画帧","枪口光动画帧"});
                }
                showUI=EditorGUILayout.Foldout(showUI,"战斗 UI 皮肤 / 技能图标",true);
                if(showUI)
                {
                    EditorGUILayout.HelpBox("导入透明PNG并设为 Sprite (2D and UI)，拖入下方。底框保持透明内区，不要把数字、文字和血条填充画进图片。留空则沿用现有UI。",MessageType.Info);
                    DrawFields(presentation,new[]{"uiFont","uiPanel","uiSkillCard","uiDial","uiPortrait","playerHudFrame","bossHudFrame","dialogueFrame","meleeIcon","rangedIcon","chargedIcon","dashIcon","ultimateIcon"},new[]{"界面字体（非像素中文）","通用九宫格底框","技能卡九宫格底框","大招充能圆环","HUD头像","玩家血条底框（410:146）","BOSS血条底框（760:114）","对话框（1320:200）","近战图标（方形）","远程图标（方形）","贯穿图标（方形）","冲刺图标（方形）","大招图标（方形）"});
                }
                showAudio=EditorGUILayout.Foldout(showAudio,"技能音效",true);
                if(showAudio)DrawFields(presentation,new[]{"swing","impact","shoot","dash","jump","hurt","telegraph","frost","explosion","phase","victory"},new[]{"挥击","命中","远程发射","冲刺","跳跃","受伤","预警","落冰","爆炸","阶段强化 / 大招起手","胜利"});
                if(showAudio)DrawFields(presentation,new[]{"playerHurtVoice","playerHurtVoiceVolume"},new[]{"萝薇受伤配音（独立音源）","受伤配音音量"});
            }
            GUILayout.Space(15);EditorGUILayout.LabelField("大招演出视频",EditorStyles.boldLabel);
            var ultimate=AssetDatabase.LoadAssetAtPath<UltimateSettings>(UltimateInstaller.SettingsPath);
            if(ultimate)
            {
                EditorGUILayout.HelpBox("将站内生成的完整横屏视频拖入下方即可替换。建议 MP4（H.264 视频 / AAC 音频），长度自动读取；播放时冻结战斗，播完再释放大招。",MessageType.Info);
                EditorGUI.BeginChangeCheck();
                var video=(UnityEngine.Video.VideoClip)EditorGUILayout.ObjectField("大招视频",ultimate.video,typeof(UnityEngine.Video.VideoClip),false);
                if(EditorGUI.EndChangeCheck()){Undo.RecordObject(ultimate,"Replace ultimate video");ultimate.video=video;EditorUtility.SetDirty(ultimate);AssetDatabase.SaveAssets();}
                if(GUILayout.Button("打开大招完整配置"))Selection.activeObject=ultimate;
            }
            if(GUILayout.Button("打开演示场景"))UnityEditor.SceneManagement.EditorSceneManager.OpenScene(PrototypeBuilder.ScenePath);
            EditorGUILayout.EndScrollView();
        }
        static void DrawFields(UnityEngine.Object target,string[] fields,string[] labels)
        {
            var serialized=new SerializedObject(target);serialized.Update();EditorGUI.BeginChangeCheck();
            for(int i=0;i<fields.Length;i++)EditorGUILayout.PropertyField(serialized.FindProperty(fields[i]),new GUIContent(labels[i]),true);
            if(EditorGUI.EndChangeCheck()){serialized.ApplyModifiedProperties();AssetDatabase.SaveAssets();}
        }
        void ImportEffect(PrototypeAssets presentation)
        {
            if(effectSheet.width%effectColumns!=0 || effectSheet.height%effectRows!=0)
            {EditorUtility.DisplayDialog("网格不匹配","图片尺寸不能整除行列数。","确定");return;}
            string key=EffectFields[effectIndex],folder="Assets/Art/Imported/Effects/"+key;Directory.CreateDirectory(folder);
            var texture=new Texture2D(2,2);texture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(effectSheet)));
            int width=texture.width/effectColumns,height=texture.height/effectRows;
            var serialized=new SerializedObject(presentation);var previous=serialized.FindProperty(key).objectReferenceValue as Sprite;
            float worldHeight=previous?previous.bounds.size.y:1;
            for(int i=0;i<effectCount;i++)
            {
                var frame=new Texture2D(width,height);frame.SetPixels(texture.GetPixels(i%effectColumns*width,texture.height-(i/effectColumns+1)*height,width,height));frame.Apply();
                File.WriteAllBytes(folder+"/frame_"+i.ToString("00")+".png",frame.EncodeToPNG());DestroyImmediate(frame);
            }
            DestroyImmediate(texture);AssetDatabase.Refresh();var frames=new Sprite[effectCount];
            for(int i=0;i<frames.Length;i++)
            {
                string path=folder+"/frame_"+i.ToString("00")+".png";var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.spritePixelsPerUnit=height/Mathf.Max(.001f,worldHeight);
                importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
                frames[i]=AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            AssignEffectFrames(presentation,key,frames);
        }
        public static void AssignEffectFrames(PrototypeAssets presentation,string key,Sprite[] frames)
        {
            if(!EffectFields.Contains(key) || frames==null || frames.Length==0 || frames.Any(f=>!f))throw new ArgumentException("Valid ordered effect frames are required.");
            Undo.RecordObject(presentation,"Replace effect animation");var serialized=new SerializedObject(presentation);
            var array=serialized.FindProperty(key+"Frames");array.arraySize=frames.Length;
            for(int i=0;i<frames.Length;i++)array.GetArrayElementAtIndex(i).objectReferenceValue=frames[i];
            serialized.FindProperty(key).objectReferenceValue=frames[0];serialized.ApplyModifiedProperties();AssetDatabase.SaveAssets();
        }
        void ImportGrid()
        {
            if(sheet.width%columns!=0 || sheet.height%rows!=0){EditorUtility.DisplayDialog("网格不匹配","图片尺寸不能整除行列数，请确认输入。","确定");return;}
            string state=actor.animations[stateIndex].state;
            string folder="Assets/Art/Imported/"+actor.name+"/"+state;Directory.CreateDirectory(folder);
            var tex=new Texture2D(2,2);tex.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sheet)));
            int w=tex.width/columns,h=tex.height/rows;
            for(int i=0;i<frameCount;i++)
            {
                var frame=new Texture2D(w,h);frame.SetPixels(tex.GetPixels((i%columns)*w,tex.height-((i/columns)+1)*h,w,h));frame.Apply();
                File.WriteAllBytes(folder+"/frame_"+i.ToString("00")+".png",frame.EncodeToPNG());DestroyImmediate(frame);
            }
            DestroyImmediate(tex);AssetDatabase.Refresh();var frames=new Sprite[frameCount];
            for(int i=0;i<frameCount;i++)
            {
                string p=folder+"/frame_"+i.ToString("00")+".png";var imp=(TextureImporter)AssetImporter.GetAtPath(p);
                imp.textureType=TextureImporterType.Sprite;imp.spriteImportMode=SpriteImportMode.Single;imp.spritePixelsPerUnit=h/(actor.name.Contains("Rovi")?1.2f:actor.name.Contains("Sentry")?1.5f:3f);
                var settings=new TextureImporterSettings();imp.ReadTextureSettings(settings);settings.spriteAlignment=(int)(actor.name.Contains("Rovi")?SpriteAlignment.BottomCenter:SpriteAlignment.Center);settings.spritePivot=actor.name.Contains("Rovi")?new Vector2(.5f,0):new Vector2(.5f,.5f);settings.spriteMeshType=SpriteMeshType.FullRect;imp.SetTextureSettings(settings);
                imp.alphaIsTransparency=true;imp.mipmapEnabled=false;imp.filterMode=FilterMode.Point;imp.textureCompression=TextureImporterCompression.Uncompressed;imp.SaveAndReimport();
                frames[i]=AssetDatabase.LoadAssetAtPath<Sprite>(p);
            }
            string path="Assets/Animation/Imported_"+actor.name+"_"+state+".anim";
            var clip=CreateClip(actor.name+"_"+state,frames,fps,loop,path);AssignClip(actor,state,clip);
            Selection.activeObject=clip;EditorGUIUtility.PingObject(clip);
            Debug.Log($"Replaced {actor.name}/{state}: {frameCount} frames at {fps} fps; gameplay unchanged.");
        }
        public static void AssignClip(ActorVisuals actor,string state,AnimationClip clip)
        {
            var controller=actor.controller as AnimatorController;
            if(!controller)throw new Exception("Expected editable AnimatorController");
            var machine=controller.layers[0].stateMachine;
            var node=machine.states.FirstOrDefault(s=>s.state.name==state).state;
            if(!node){node=machine.AddState(state);node.writeDefaultValues=false;}
            Undo.RecordObject(node,"Replace sprite animation");node.motion=clip;
            var slot=actor.animations.FirstOrDefault(s=>s.state==state);
            if(slot==null){slot=new AnimationSlot{state=state};actor.animations=actor.animations.Append(slot).ToArray();}
            slot.clip=clip;EditorUtility.SetDirty(actor);EditorUtility.SetDirty(controller);AssetDatabase.SaveAssets();
        }
        public static AnimationClip CreateClip(string name,Sprite[] frames,float fps,bool loop,string path)
        {
            if(frames==null||frames.Length==0||frames.Any(f=>!f))throw new ArgumentException("All animation frames must be valid sprites.");
            var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if(!clip){clip=new AnimationClip();AssetDatabase.CreateAsset(clip,path);}
            clip.name=name;clip.frameRate=fps;
            var keys=new ObjectReferenceKeyframe[frames.Length+1];
            for(int i=0;i<frames.Length;i++)keys[i]=new ObjectReferenceKeyframe{time=i/fps,value=frames[i]};
            keys[frames.Length]=new ObjectReferenceKeyframe{time=frames.Length/fps,value=frames[frames.Length-1]};
            AnimationUtility.SetObjectReferenceCurve(clip,new EditorCurveBinding{path="",type=typeof(SpriteRenderer),propertyName="m_Sprite"},keys);
            var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=loop;AnimationUtility.SetAnimationClipSettings(clip,settings);AnimationUtility.SetAnimationEvents(clip,Array.Empty<AnimationEvent>());EditorUtility.SetDirty(clip);return clip;
        }
    }
}
