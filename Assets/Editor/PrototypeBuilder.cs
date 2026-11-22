using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace FrostForge.Editor
{
    public static class PrototypeBuilder
    {
        public const string ScenePath="Assets/Scenes/FrostForge.unity";
        const string A="Assets/Art/";
        [MenuItem("霜炉工坊/生成原型场景（会重建演示场景）")]
        public static void Generate()
        {
            if(EditorApplication.isPlaying)throw new Exception("Exit Play mode first.");
            // Native asset creation only. The original LuoWei project is never opened or modified.
            foreach(var file in Directory.GetFiles("Assets/Art","*.png",SearchOption.AllDirectories))
            {
                if(file.Replace('\\','/').Contains("/Rovi/"))continue;
                var ti=(TextureImporter)AssetImporter.GetAtPath(file);
                ti.textureType=TextureImporterType.Sprite;ti.spriteImportMode=SpriteImportMode.Single;ti.spritePixelsPerUnit=file.Contains("Environment")?64: file.Contains("Guardian")?64:256;
                ti.alphaIsTransparency=true;ti.mipmapEnabled=false;ti.filterMode=FilterMode.Bilinear;
                ti.textureCompression=TextureImporterCompression.Uncompressed;ti.maxTextureSize=2048;ti.SaveAndReimport();
            }
            var assets=ScriptableObject.CreateInstance<PrototypeAssets>();
            assets.glow=S("Effects/Glow.png");assets.ring=S("Effects/Ring.png");assets.shard=S("Effects/Shard.png");assets.spark=S("Effects/Spark.png");assets.slash=S("Effects/Slash.png");assets.muzzle=S("Effects/Muzzle.png");assets.smoke=S("Effects/Smoke.png");
            assets.sky=S("Environment/Sky.png");assets.workshop=S("Environment/Workshop.png");assets.pipes=S("Environment/Pipes.png");assets.floorTop=S("Environment/FloorTop.png");assets.floorFill=S("Environment/FloorFill.png");assets.platform=S("Environment/Platform.png");
            assets.font=AssetDatabase.LoadAssetAtPath<Font>(A+"UI/Dialogue.ttf");
            assets.swing=Audio("Swing");assets.impact=Audio("Impact");assets.shoot=Audio("Shoot");assets.dash=Audio("Dash");assets.jump=Audio("Jump");assets.hurt=Audio("Hurt");assets.telegraph=Audio("Telegraph");assets.frost=Audio("Frost");assets.explosion=Audio("Explosion");assets.phase=Audio("Phase");assets.victory=Audio("Victory");
            var mat=new Material(Shader.Find("FrostForge/Additive"));AssetDatabase.CreateAsset(mat,"Assets/Data/Particles.mat");assets.additive=mat;
            var actorMat=new Material(Shader.Find("FrostForge/SpriteFlash"));AssetDatabase.CreateAsset(actorMat,"Assets/Data/Actor.mat");assets.actorMaterial=actorMat;
            assets.player=MakePlayer();assets.boss=MakeBoss();assets.sentry=MakeSentry();
            AssetDatabase.CreateAsset(assets,"Assets/Data/Presentation.asset");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            Physics2D.gravity=new Vector2(0,-9.81f);
            var grid=new GameObject("Terrain • editable Tilemaps",typeof(Grid));
            var floor=Map("Ground",grid.transform,true,0);
            var top=NewTile("FloorTop",assets.floorTop);var fill=NewTile("FloorFill",assets.floorFill);
            for(int x=-28;x<=27;x++)for(int y=-5;y<=-2;y++)floor.SetTile(new Vector3Int(x,y),y==-2?top:fill);
            var platforms=Map("Platforms",grid.transform,true,1);
            platforms.transform.localPosition=Vector3.down;
            var platform=NewTile("Platform",assets.platform);
            platform.colliderType=UnityEngine.Tilemaps.Tile.ColliderType.Sprite;
            for(int x=-18;x<-15;x++)platforms.SetTile(new Vector3Int(x,1),platform);
            for(int x=-11;x<-8;x++)platforms.SetTile(new Vector3Int(x,2),platform);
            // Arena stays open for readable dodging; two low side platforms offer optional elevation.
            for(int x=1;x<4;x++)platforms.SetTile(new Vector3Int(x,1),platform);
            for(int x=18;x<21;x++)platforms.SetTile(new Vector3Int(x,1),platform);
            floor.GetComponent<TilemapCollider2D>().ProcessTilemapChanges();floor.GetComponent<CompositeCollider2D>().GenerateGeometry();
            platforms.GetComponent<TilemapCollider2D>().ProcessTilemapChanges();platforms.GetComponent<CompositeCollider2D>().GenerateGeometry();
            MakeWall("Left level boundary",-27,10);MakeWall("Right level boundary",26,10);
            var gate=MakeWall("Arena lock • closes after entry",-3.4f,9);gate.SetActive(false);
            Background("Sky • distant",assets.sky,-60,.65f,new Vector3(0,4,0),2.2f);
            Background("Workshop • arches",assets.workshop,-40,.18f,new Vector3(0,3.3f,0),1);
            Background("Pipes • midground",assets.pipes,-25,.09f,new Vector3(0,3.3f,0),1);
            RefineRoomLayers();
            for(int x=-24;x<26;x+=4)
            {
                Decor("Floor glow",assets.glow,new Vector2(x,-1),new Vector2(3,.35f),new Color(.15f,.8f,1,.2f),-1);
                if(x%8==0)Decor("Reactor sigil",assets.ring,new Vector2(x,4.7f),Vector2.one*3.1f,new Color(.2f,.7f,.9f,.18f),-15);
            }
            var hero=Actor("萝薇 • player",assets.player,new Vector2(-22,-.99f));
            var rb=hero.AddComponent<Rigidbody2D>();rb.freezeRotation=true;rb.gravityScale=3.3f;rb.interpolation=RigidbodyInterpolation2D.Interpolate;rb.collisionDetectionMode=CollisionDetectionMode2D.Continuous;
            var capsule=hero.AddComponent<CapsuleCollider2D>();capsule.size=new Vector2(.62f,1.65f);capsule.offset=new Vector2(0,.83f);
            var physicsMat=new PhysicsMaterial2D("Character • no friction"){friction=0,bounciness=0};AssetDatabase.CreateAsset(physicsMat,"Assets/Data/CharacterPhysics.physicsMaterial2D");capsule.sharedMaterial=physicsMat;
            var player=hero.AddComponent<PlayerController>();player.faction=Faction.Player;player.maxHealth=120;player.view=hero.GetComponent<ActorPresentation>();player.terrainMask=1<<6;
            var enemy=Actor("Sentry • template",assets.sentry,new Vector2(-14,1.5f));
            var ec=enemy.AddComponent<CircleCollider2D>();ec.radius=.53f;ec.isTrigger=true;
            var sentry=enemy.AddComponent<SentryEnemy>();sentry.faction=Faction.Hostile;sentry.maxHealth=36;sentry.centerOffset=Vector2.zero;sentry.target=player;
            var prefab=PrefabUtility.SaveAsPrefabAsset(enemy,"Assets/Prefabs/Sentry.prefab");
            var enemy2=(GameObject)PrefabUtility.InstantiatePrefab(prefab);enemy2.name="Sentry • second scout";enemy2.transform.position=new Vector2(-7,1.5f);enemy2.GetComponent<SentryEnemy>().target=player;
            var bg=Actor("霜炉守卫 • boss",assets.boss,new Vector2(13,1.1f));
            var bc=bg.AddComponent<CircleCollider2D>();bc.radius=1.3f;bc.isTrigger=true;
            var boss=bg.AddComponent<GuardianBoss>();boss.faction=Faction.Hostile;boss.maxHealth=720;boss.centerOffset=Vector2.zero;boss.target=player;boss.sentryPrefab=prefab;
            PrefabUtility.SaveAsPrefabAsset(hero,"Assets/Prefabs/Rovi.prefab");PrefabUtility.SaveAsPrefabAsset(bg,"Assets/Prefabs/Guardian.prefab");
            var cameraGo=new GameObject("Main Camera",typeof(Camera),typeof(AudioListener),typeof(ArenaCamera));cameraGo.tag="MainCamera";cameraGo.transform.position=new Vector3(-13,2.7f,-10);
            var cam=cameraGo.GetComponent<Camera>();cam.orthographic=true;cam.orthographicSize=6;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.02f,.05f,.09f);
            var follow=cameraGo.GetComponent<ArenaCamera>();follow.player=hero.transform;follow.boss=boss;
            var system=new GameObject("Game • flow / presentation / audio");var fx=system.AddComponent<CombatFeedback>();fx.assets=assets;
            var flow=system.AddComponent<GameFlow>();flow.player=player;flow.boss=boss;flow.arenaLeftWall=gate;flow.assets=assets;
            var hud=system.AddComponent<PrototypeHUD>();hud.assets=assets;
            var environment=system.AddComponent<EnvironmentPresentation>();environment.assets=assets;environment.ground=floor;environment.platforms=platforms;environment.top=top;environment.fill=fill;environment.platform=platform;
            environment.sky=GameObject.Find("Sky • distant").GetComponent<SpriteRenderer>();environment.workshop=GameObject.Find("Workshop • arches").GetComponent<SpriteRenderer>();environment.pipes=GameObject.Find("Pipes • midground").GetComponent<SpriteRenderer>();
            new GameObject("Opt-in native regression runner",typeof(PrototypeVerification));
            PlayerSettings.companyName="Rovi Prototype";PlayerSettings.productName="霜炉工坊 — Holopix Prototype";
            PlayerSettings.defaultScreenWidth=1600;PlayerSettings.defaultScreenHeight=900;PlayerSettings.fullScreenMode=FullScreenMode.Windowed;PlayerSettings.runInBackground=true;
            PlayerSettings.colorSpace=ColorSpace.Gamma;PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),ScenePath);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            AssetDatabase.SaveAssets();Validate();Debug.Log("FROSTFORGE_GENERATED");
        }
        static Sprite S(string path)=>AssetDatabase.LoadAssetAtPath<Sprite>(A+path);
        static AudioClip Audio(string name)=>AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/"+name+".wav");
        static ActorVisuals MakePlayer()
        {
            var names=new[]{"Idle","Run","Jump","Fall","Dash","Melee1","Melee2","Melee3","Shoot","Hurt","Death","Victory"};
            var files=new[]{"idle","run","jump","fall","dash","attack1","attack2","attack2","attack1","hit","die","win"};
            var slots=new AnimationSlot[names.Length];
            for(int i=0;i<names.Length;i++)
            {
                var clip=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animation/Rovi_"+files[i]+".anim"));clip.name="Rovi_"+names[i];AnimationUtility.SetAnimationEvents(clip,Array.Empty<AnimationEvent>());
                var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=names[i]=="Idle"||names[i]=="Run"||names[i]=="Jump"||names[i]=="Fall";AnimationUtility.SetAnimationClipSettings(clip,settings);
                AssetDatabase.CreateAsset(clip,"Assets/Animation/Player_"+names[i]+".anim");slots[i]=new AnimationSlot{state=names[i],clip=clip};
            }
            return Profile("Rovi",slots,1.65f,Vector2.zero);
        }
        static ActorVisuals MakeBoss()
        {
            var names=new[]{"Idle","Move","Cast","Rush","Stagger","Phase","Hurt","Death"};
            var slots=names.Select(n=>new AnimationSlot{state=n,clip=SheetClip("Guardian/"+n+".png","Guardian_"+n,8,n!="Death",192,192)}).ToArray();
            return Profile("Guardian",slots,1.45f,Vector2.zero);
        }
        static ActorVisuals MakeSentry()=>Profile("Sentry",new[]{new AnimationSlot{state="Idle",clip=SheetClip("Guardian/Sentry.png","Sentry_Idle",6,true,96,96)}},1.2f,Vector2.zero);
        static ActorVisuals Profile(string name,AnimationSlot[] slots,float scale,Vector2 offset)
        {
            var c=AnimatorController.CreateAnimatorControllerAtPath("Assets/Animation/"+name+".controller");
            for(int i=0;i<slots.Length;i++){var slot=slots[i];var state=c.layers[0].stateMachine.AddState(slot.state,new Vector3(250+(i%4)*240,80+(i/4)*90));state.motion=slot.clip;state.writeDefaultValues=false;}
            c.layers[0].stateMachine.defaultState=c.layers[0].stateMachine.states[0].state;
            var profile=ScriptableObject.CreateInstance<ActorVisuals>();profile.controller=c;profile.animations=slots;profile.scale=scale;profile.offset=offset;
            AssetDatabase.CreateAsset(profile,"Assets/Data/"+name+"Visuals.asset");return profile;
        }
        static AnimationClip SheetClip(string path,string name,int count,bool loop,int width,int height)
        {
            // Split only our new prototype sheets. Replacement tool uses the same independent PNG workflow.
            var full=A+path;var bytes=File.ReadAllBytes(full);var tex=new Texture2D(2,2);tex.LoadImage(bytes);
            var folder="Assets/Art/Guardian/Frames_"+name;Directory.CreateDirectory(folder);
            for(int i=0;i<count;i++)
            {
                var f=new Texture2D(width,height);f.SetPixels(tex.GetPixels(i*width,0,width,height));f.Apply();File.WriteAllBytes(folder+"/"+i.ToString("00")+".png",f.EncodeToPNG());UnityEngine.Object.DestroyImmediate(f);
            }
            UnityEngine.Object.DestroyImmediate(tex);AssetDatabase.Refresh();
            var frames=new Sprite[count];
            for(int i=0;i<count;i++)
            {
                var p=folder+"/"+i.ToString("00")+".png";var ti=(TextureImporter)AssetImporter.GetAtPath(p);ti.textureType=TextureImporterType.Sprite;ti.spriteImportMode=SpriteImportMode.Single;ti.spritePixelsPerUnit=64;ti.alphaIsTransparency=true;ti.filterMode=FilterMode.Bilinear;ti.textureCompression=TextureImporterCompression.Uncompressed;ti.SaveAndReimport();frames[i]=AssetDatabase.LoadAssetAtPath<Sprite>(p);
            }
            return ReplacementWindow.CreateClip(name,frames,10,loop,"Assets/Animation/"+name+".anim");
        }
        static GameObject Actor(string name,ActorVisuals profile,Vector2 pos)
        {
            var go=new GameObject(name);go.transform.position=pos;
            var visual=new GameObject("Visual • replace through ActorVisuals");visual.transform.SetParent(go.transform,false);visual.transform.localPosition=profile.offset;visual.transform.localScale=Vector3.one*profile.scale;
            var sr=visual.AddComponent<SpriteRenderer>();sr.sortingOrder=20;sr.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Data/Actor.mat");var animator=visual.AddComponent<Animator>();animator.runtimeAnimatorController=profile.controller;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            var view=go.AddComponent<ActorPresentation>();view.visuals=profile;view.renderer2d=sr;view.animator=animator;return go;
        }
        static Tilemap Map(string name,Transform parent,bool solid,int order)
        {
            var go=new GameObject(name,typeof(Tilemap),typeof(TilemapRenderer));go.layer=6;go.transform.SetParent(parent,false);var map=go.GetComponent<Tilemap>();go.GetComponent<TilemapRenderer>().sortingOrder=order;
            if(solid){var rb=go.AddComponent<Rigidbody2D>();rb.bodyType=RigidbodyType2D.Static;var collider=go.AddComponent<TilemapCollider2D>();collider.compositeOperation=Collider2D.CompositeOperation.Merge;go.AddComponent<CompositeCollider2D>();}
            return map;
        }
        static Tile NewTile(string name,Sprite sprite)
        {var t=ScriptableObject.CreateInstance<Tile>();t.sprite=sprite;t.transform=Matrix4x4.identity;t.color=Color.white;t.colliderType=Tile.ColliderType.Grid;AssetDatabase.CreateAsset(t,"Assets/Data/"+name+".asset");return t;}
        static GameObject MakeWall(string name,float x,float height)
        {var go=new GameObject(name);go.layer=6;go.transform.position=new Vector3(x,3,0);go.AddComponent<BoxCollider2D>().size=new Vector2(.3f,height);return go;}
        static void Background(string name,Sprite sprite,int order,float parallax,Vector3 pos,float scale)
        {var go=Decor(name,sprite,pos,Vector2.one*scale,Color.white,order);go.AddComponent<ParallaxLayer>().factor=parallax;}
        static GameObject Decor(string name,Sprite sprite,Vector2 pos,Vector2 scale,Color color,int order)
        {var go=new GameObject(name);go.transform.position=pos;go.transform.localScale=new Vector3(scale.x,scale.y,1);var sr=go.AddComponent<SpriteRenderer>();sr.sprite=sprite;sr.color=color;sr.sortingOrder=order;return go;}
        [MenuItem("霜炉工坊/检查工程引用")]
        public static void Validate()
        {
            var assets=AssetDatabase.LoadAssetAtPath<PrototypeAssets>("Assets/Data/Presentation.asset");
            if(!assets || !assets.player || !assets.boss || !assets.font)throw new Exception("Missing presentation references");
            foreach(var profile in new[]{assets.player,assets.boss,assets.sentry})
            {
                if(!profile.controller)throw new Exception(profile.name+" has no controller");
                foreach(var slot in profile.animations)
                {
                    if(!slot.clip)throw new Exception("Missing animation "+slot.state);
                    var curves=AnimationUtility.GetObjectReferenceCurveBindings(slot.clip);
                    if(curves.Length==0)throw new Exception("Empty sprite animation "+slot.state);
                    foreach(var binding in curves)foreach(var key in AnimationUtility.GetObjectReferenceCurve(slot.clip,binding))if(!key.value)throw new Exception("Broken sprite reference "+slot.state);
                }
            }
            File.WriteAllText("Logs/asset-validation.txt","PASS: all player / guardian / sentry states have valid Sprite curves; presentation references valid.");
            Debug.Log("FROSTFORGE_REFERENCES_PASS");
        }
        public static void Build()
        {
            Validate();Directory.CreateDirectory("Builds/Windows");
            var report=BuildPipeline.BuildPlayer(new[]{ScenePath},"Builds/Windows/FrostForge.exe",BuildTarget.StandaloneWindows64,BuildOptions.Development);
            if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)throw new Exception("Build failed: "+report.summary.result);
            Debug.Log("FROSTFORGE_BUILD_PASS");
        }
        public static void GenerateAndBuild(){Generate();Build();}
        static void RefineRoomLayers()
        {
            foreach(var name in new[]{"Workshop • arches","Pipes • midground"})
            {
                var go=GameObject.Find(name);go.transform.position=new Vector3(0,3.3f,0);go.transform.localScale=new Vector3(1,.58f,1);
                foreach(int side in new[]{-1,1})
                {
                    var duplicate=UnityEngine.Object.Instantiate(go);duplicate.name=name+" • "+(side<0?"west":"east");duplicate.transform.position+=Vector3.right*(side*30);
                }
            }
        }
        public static void FinalizeAndBuild()
        {
            EditorSceneManager.OpenScene(ScenePath);
            RefineRoomLayers();var cam=Camera.main;cam.orthographicSize=6;cam.transform.position=new Vector3(-13,2.7f,-10);
            var follow=cam.GetComponent<ArenaCamera>();follow.orthoSize=6;follow.centerY=2.7f;
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),ScenePath);
            ValidateReplacement();Build();
        }
        public static void FinishTerrainAndBuild()
        {
            EditorSceneManager.OpenScene(ScenePath);
            var map=GameObject.Find("Platforms").GetComponent<Tilemap>();map.transform.localPosition=Vector3.down;
            var tile=AssetDatabase.LoadAssetAtPath<Tile>("Assets/Data/Platform.asset");tile.colliderType=UnityEngine.Tilemaps.Tile.ColliderType.Sprite;EditorUtility.SetDirty(tile);
            map.RefreshAllTiles();map.GetComponent<TilemapCollider2D>().ProcessTilemapChanges();map.GetComponent<CompositeCollider2D>().GenerateGeometry();
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),ScenePath);Build();
        }
        [MenuItem("霜炉工坊/验证动画换图流程")]
        public static void ValidateReplacement()
        {
            var actor=AssetDatabase.LoadAssetAtPath<ActorVisuals>("Assets/Data/GuardianVisuals.asset");
            var original=actor.animations.First(s=>s.state=="Idle").clip;
            var window=ScriptableObject.CreateInstance<ReplacementWindow>();
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            try
            {
                foreach(var pair in new System.Collections.Generic.Dictionary<string,object>{{"actor",actor},{"sheet",AssetDatabase.LoadAssetAtPath<Texture2D>(A+"Guardian/Idle.png")},{"stateIndex",0},{"columns",8},{"rows",1},{"frameCount",8},{"fps",10f},{"loop",true}})
                    typeof(ReplacementWindow).GetField(pair.Key,flags).SetValue(window,pair.Value);
                typeof(ReplacementWindow).GetMethod("ImportGrid",flags).Invoke(window,null);
                var replacement=actor.animations.First(s=>s.state=="Idle").clip;
                if(replacement==original)throw new Exception("Replacement tool did not update animation slot");
                var binding=AnimationUtility.GetObjectReferenceCurveBindings(replacement).Single();
                var keys=AnimationUtility.GetObjectReferenceCurve(replacement,binding);
                if(keys.Length!=9 || keys.Any(k=>!k.value))throw new Exception("Imported frame sequence is incomplete");
                foreach(var key in keys)
                {
                    var sprite=(Sprite)key.value;if(sprite.rect.width!=192 || sprite.rect.height!=192)throw new Exception("Auto-sliced a partial sprite instead of the full frame");
                }
                File.WriteAllText("Logs/replacement-validation.txt","PASS: imported a transparent 8-frame sheet through the actual replacement window; checked full 192x192 frames and Animator slot, then restored original animation. Imported sample retained.");
                Debug.Log("FROSTFORGE_REPLACEMENT_PASS");
            }
            finally {ReplacementWindow.AssignClip(actor,"Idle",original);UnityEngine.Object.DestroyImmediate(window);AssetDatabase.SaveAssets();}
        }
    }
}
