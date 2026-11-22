# 本次 Holopix 素材接入记录

原始 ZIP、背景和大招视频保留在 D 盘根目录，不修改原文件。原工程 LuoWei 未改动。

## 动作对应

| 角色 | 状态 | 原包 | 选入帧数 | 时长 |
|---|---|---|---:|---:|
| Rovi | Idle | 萝薇站立.zip | 16 | 1.60s |
| Rovi | Run | 萝薇跑步.zip | 10 | 0.72s |
| Rovi | Jump | 萝薇跑步.zip | 3 | 0.18s |
| Rovi | Fall | 萝薇跑步.zip | 2 | 0.16s |
| Rovi | Dash | 萝薇跑步.zip | 4 | 0.18s |
| Rovi | Melee1 | 萝薇攻击1.zip | 8 | 0.29s |
| Rovi | Melee2 | 萝薇重击.zip | 9 | 0.29s |
| Rovi | Melee3 | 萝薇攻击3.zip | 12 | 0.43s |
| Rovi | Shoot | 萝薇攻击2.zip | 5 | 0.17s |
| Rovi | Hurt | 萝薇倒地.zip | 4 | 0.20s |
| Rovi | Death | 萝薇倒地.zip | 14 | 1.05s |
| Rovi | Victory | 萝薇站立.zip | 16 | 1.60s |
| Rovi | Ultimate | 萝薇攻击3.zip | 8 | 0.54s |
| Guardian | Idle | BOSS待机.zip | 19 | 1.60s |
| Guardian | Move | BOSS行走.zip | 19 | 1.20s |
| Guardian | Rush | BOSS行走.zip | 10 | 0.60s |
| Guardian | Cast | BOSS待机.zip | 13 | 0.85s |
| Guardian | Phase | BOSS待机.zip | 14 | 1.05s |
| Guardian | Hurt | BOSS受击.zip | 7 | 0.28s |
| Guardian | Stagger | BOSS受击.zip | 7 | 0.70s |
| Guardian | Death | BOSS死亡.zip | 17 | 1.50s |

## 筛选与兼容处理

- 跳跃包正面转身：不用于横版空中状态，暂用新跑步包侧视腾空姿势。
- 受击包正面：主角暂用新倒地包侧视后仰；正面包用作对话立绘。
- BOSS死亡前7帧机体顶部裁切且尺寸突变，排除；死亡尾部长时间重复趴地，截短。
- 施法/强化/突进暂无独立生成包，复用新待机或移动序列，沿用实际技能特效。
- 跑步序列再剔除第7、13索引的腿部轮廓断裂帧。

- 白底转换为真实透明通道，保留衣服与眼睛的白色细节，并处理深色场景下的白边。
- 同一动画使用固定缩放和锚点；非循环动作末帧保持，避免死亡后恢复站立。
- 跑步、待机保留循环；近战三段动画长度按现有 0.29 / 0.29 / 0.43 秒动作锁定对齐，没有修改攻击伤害。

## 场景与视频

- 新背景：Assets/Art/Imported/HolopixDelivery/BossArena.png。
- 新大招源视频：Assets/Video/RoviUltimateHolopix.mp4，原始约6.58秒。当前使用RoviUltimateFast.mp4，完整镜头预处理为约1.99倍速、3.3秒，无旧音轨；保留Baseline H.264、无B帧、BT.709和faststart，原视频保持不变。
- 地形：Assets/Data/TransparentPaintedFloor.asset，无显示图、Grid 碰撞。旧地面图隐藏，悬空教学平台清除。
- 背景画中地面与世界 y=-1 对齐；相机移动、缩放和不同比例窗口时保留图片比例，并保持地面对齐。
- 编辑器内“素材替换工作台 → 场景分层 / Tile 地形”新增完整背景与地面高度比例入口。
- 小兵已接入小怪待机、移动、攻击、受击、死亡五个动画包，运行时会按战斗状态切换；素材生成要求见《小兵素材生成提示词.md》。

## 验证文件

- Logs/holopix-alpha-audit.json：217 帧透明与画布边界检查。
- Logs/holopix-delivery-import.txt：Unity 原生导入记录。
- Captures/HolopixDelivery/delivery-playtest.json：真实动画器、透明 Tile 碰撞与战斗验证。
- Captures/ultimate-playtest.json：大招视频解码、音画播放及冻结恢复验证。
- Captures/playtest.json：主角操作、BOSS阶段、胜败与重开验证。

- 实机世界画面预览：Captures/HolopixDelivery/Holopix素材实机预览.gif（引擎相机直接渲染，不含屏幕 UI）。

## 最终验证结果

- 素材接入 9 项、战斗回归 21 项、大招回归 23 项，共 53 项全部通过。
- 最终视频原生解码复验通过，未再出现时间戳或 Color primaries 警告；日志：Logs/holopix-ultimate-verified.log。
- 试玩版已用最终素材重新构建。测试采用后台窗口与静音参数，当前未留下播放中的试玩进程。

## 2026-11-14 白底夹缝复查

- 复查217帧，修复跑步、腾空、冲刺及近战复用姿势中的明确白底夹缝，并清理轮廓最外层中性白边。
- 补回一帧倒地姿势被误抠除的白袜，以及BOSS冰蓝核心的白色高光和半透明暗圈；保留实际白衣、发丝高光与冰晶亮面。
- 未改变画布、锚点、动画时长、场景或战斗参数。原始ZIP不变；修复前PNG备份位于Captures/WhiteGapReview/BeforeMatteRefinement.zip。
- 修复工具：Tools/refine_delivery_mattes.py；已接入原素材导入工具，重复处理以备份为基准，避免逐次侵蚀边缘。
- 对照图：Captures/WhiteGapReview/MatteFixComparison.png；透明通道和尺寸检查通过，重新构建成功，素材实机回归9项全部通过。
- BOSS专用施法序列尚待生成，Cast当前仍复用待机；提示词见《BOSS施法动画提示词.md》。

## 2026-11-14 上身夹缝与新动画增量接入

- 上轮将头发夹缝误判为高光。本轮逐姿势标记58份局部蒙版，移除发丝之间、头发与上身之间的残留白底，并对内部边缘去白色混合；相同姿势的待机、胜利、腾空等复用状态同步生效。
- 保留白袖、白衣襟、领口与白袜。对照图：Captures/NewAnimationReview/UpperGapComparison.png。
- BOSS攻击包筛为21帧单次Cast；移除明显转正面的过渡帧，发光峰值按各技能既有预警时长对齐，进入其他状态时恢复正常动画速度。
- 小怪五组素材筛为79帧，补齐Idle / Move / Attack / Hurt / Death动画器状态和运行时切换；开火保留实际弹体，死亡立即关闭碰撞，播完专用动作后移除对象。
- 攻击光晕按白底混合恢复透明度，并补回发光核心；小怪攻击额外扩充透明画布，避免枪口光被裁切，PPU与机体中心保持一致。
- 当前合计26个动作、304帧；PNG格式、透明通道与画布边缘检查通过。
- Unity以增量导入方法更新动画配置和角色实例，没有重新生成场景、背景、Tile地形或大招视频。原始ZIP和LuoWei工程保持不变。
- 最终构建通过；新动画专项16项、素材接入9项、整场战斗21项，共46项实机检查全部通过。报告分别位于Captures/NewAnimationReview/animation-update-playtest.json、Captures/HolopixDelivery/delivery-playtest.json、Captures/playtest.json；原生战斗GIF已刷新。

## 2026-11-14 输入、镜头及大招音画体验

- 增加默认无边框全屏、F11 / Alt+Enter及暂停菜单切换，支持小键盘回车确认，防止Alt+Enter同时推进对话。
- K按射击动作逐帧配置手心发射点，左右镜像保持一致；背景及画中地面固定于世界坐标，镜头加入玩家跟随缓冲区，取消BOSS换位引发的横移和动态缩放。
- 提供的《冰镜回响》以Streaming方式循环播放；《萝薇大招》仅去首尾静音、原速播放，演出期间压低BGM。
- 完整大招视频预先制作约1.99倍速副本，时长约3.3秒；提前Prepare并缓存开场图片，关闭原视频音轨。修复在frameReady回调内暂停预热导致随后播放卡到片尾的问题。
- Windows原生实测首个动态画面约13毫秒，演出3.297秒。大招27项及输入/镜头16项检查全部通过，构建成功，测试进程已退出。

## 2026-11-14 大招实际画面与战斗边界修复

- 补上此前缺少的最终Canvas画面验证，连续两次通过真实Q输入进入演出，对开头/中段/结尾的实际UI渲染截图比较像素，确认画面持续变化。
- 当前完整视频预先缓存为99张1344x768的GPU压缩帧，按独立时钟播放3.3秒；演出不再依赖暂停期间的Windows实时视频解码。原视频、原速配音及大招后的伤害释放保留。
- 战斗镜头按入口x=-3.4至右边界x=26限制，边缘预留0.65单位显示封锁线；震屏也受同一范围限制。现有碰撞体附上可见冰晶封锁表现，胜利后入口视觉与碰撞同时解除。
- Windows原生实测首帧约3毫秒，演出3.300秒；最终UI/场地16项和大招冻结恢复27项全部通过。报告：Captures/CinematicArena/cinematic-arena-playtest.json、Captures/ultimate-playtest.json。试玩版已重新构建，测试进程已退出。

## 2026-11-14 跳跃专用素材与落地衔接

- 查明Jump/Fall此前仍用跑步帧替代，未实际接入跳跃包；现增量接入Jump、Fall、Land共11张透明帧，包含空中保持与完整落地蹲伏恢复。原包中8至14号帧头顶被裁切，未纳入；源文件不改写。
- 固定缩放，按躯干/脚底对齐，移除原序列自带的画面位移，避免和物理跳跃叠加。实际素材仍为偏正面/三分之四视角；没有完整侧视跳跃素材时不声称解决美术视角差异。
- Grounded检测排除上升速度，防止离地初始阶段脚底仍重叠地面时误报。落地状态可被移动、再跳跃及战斗动作取消，不增加起跳前摇；维持原有攻击/受击/冲刺优先级。
- 只更新主角三项动画、动画器及运行逻辑；保留场景、BOSS、美术替换入口、逐帧手掌锚点、大招视频与Ctrl冲刺。
- 限制构建并行度后Windows构建成功。原生跳跃专项16项全部通过，覆盖左右朝向的完整腾空落地、空中重复按键不误二跳、输入缓冲连续跳及移动/近战/冲刺打断落地。报告：Captures/JumpPlaytest/jump-playtest.json；动图：Captures/JumpPlaytest/跳跃落地实机.gif。

## 2026-11-14 BGM循环与死亡重开修复

- 确认原BGM已设置loop=true，但通过RuntimeInitializeOnLoadMethod安装只会在程序启动时执行；死亡重载场景后音乐组件不再创建，造成重开无音乐。改为每次GameFlow.Awake创建场景所属的音乐组件及专用子音源。
- 《冰镜回响》继续使用原始Streaming音频，不改源文件。循环常开，提高音乐音源优先级避免密集战斗音效挤掉音乐；增加意外停播恢复，正常循环不中断、不逐帧重启。死亡界面保持播放，暂停/大招压低音量后恢复。
- Windows构建通过，原生专项23项通过。实际将143.569秒音频定位到曲尾并观察自然回绕，启动时和连续两次死亡重开后均正常；检查大招音量恢复、异常停止自恢复及无重复BGM实例。
- 通过测试专用OnAudioFilterRead探针采集真正解码的音乐样本并清零后再送设备，测得非零峰值0.215657；测试期间无外放，正常游戏不安装此探针。报告：Captures/MusicReview/music-playtest.json；日志：Logs/music-dsp-native-playtest.log。试玩版已重新构建。

## 2026-11-14 冲刺轻残影与主角受伤配音

- 主角与BOSS分开残影强度：主角使用0.22起始透明度、0.14秒淡出、0.045秒采样间隔的淡粉白残影；在LateUpdate截取实际动画姿势，留在原世界坐标，复制朝向、缩放、旋转与排序层，绘制在角色下方。BOSS原有残影强度和冲刺参数保留。
- 接入提供的《萝薇受伤.wav》，原文件不变。导入副本仅裁去首尾空白，其中开头去除约0.170秒；最终约0.880秒，保持44.1kHz立体声、原语速。PCM预加载，实际接受伤害后立即播放。
- 受伤配音使用独立音源，固定原音调，避免被战斗音效变调；新受伤只播放一段，不叠加叫声。无敌、闪避及大招保护拒绝的伤害不触发配音。素材替换工作台增加配音与音量入口。
- Windows构建成功，原生专项23项全部通过，覆盖左右冲刺、残影留位/消退、有效受击、无敌挡伤、重复接触、大招保护及配音自然结束。报告：Captures/DashHurtReview/dash-hurt-playtest.json；截图：Dash_Right.png、Dash_Left.png。试玩版已更新。

## 2026-11-14 跳跃朝向修正

- 用户截图暴露原跳跃包朝左、跑步/攻击包朝右却共用sourceFacesRight=true的问题。对Jump/Fall/Land共11张导入图片作一次水平镜像，统一源素材朝右；保留游戏移动、Facing和攻击/发射点逻辑。
- 处理写入Tools/prepare_jump_delivery.py，每次从未修改的原ZIP重新生成，避免重复导入后翻转累积。保持原PNG路径/GUID、中心脚底锚点、缩放及动画时长；修改前导入素材存入Captures/JumpFacingReview/BeforeFacingFix.zip。
- 扩充原生跳跃验证，新增真正左右移动时跑步/起跳/空中/下落/落地的截图对照，并检查空中反向移动、转向后射击与恢复跳跃状态。25项检查全部通过；左右实机图片人工核对，确认起跳与落地朝向和跑步一致，空中保持原素材的偏正面姿势。
- Windows构建通过，试玩版和跳跃实机GIF已刷新。方向对照图：Captures/JumpFacingReview/JumpFacingNativeComparison.jpg；报告：Captures/JumpPlaytest/jump-playtest.json。
