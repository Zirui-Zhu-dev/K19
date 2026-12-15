# K19 游戏技术设计

更新于 2026-12-15 · CSC5055 Computer Graphics · AI Option

[剧情节点](Story.md) · [剧情路线](StoryGraph.md) · [节点字段约定](NodeSchema.md) · [Figma 剧情板](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=79-39)

**Godot 决定玩家在哪里、能做什么、发生了什么。LingBot 生成玩家看到的主要环境。Godot 再叠加手部动画和 UI。** 同一套游戏逻辑应能在白盒中独立运行，让关卡设计和模型接入可以并行推进。

## 1. 当前边界

| 状态 | 内容 |
|---|---|
| 已实现 | Godot 4.7.1 .NET、C#、Forward+。第一人称玩家、七个空间模板、14 个空间配置、锚点生成、分段预载、单向过门和 006 双向通行、22 个剧情节点与四个结局、文档阅读与分支条件、编辑器预览、运行时调试、距离交互、物品拾取和自动剧情事件。 |
| 已确定的方向 | 通过门连接剧情空间。剧情可以换用不同房间，也可以复用同一模板并修改参数。保留三维白盒，使用节点图片作为初始帧或视觉参考，手部用二维序列帧。 |
| 待实现的提案 | 后续剧情节点、完整演出、实时帧传输、合成和多视图对照。组件名表示职责，可随原型调整。 |
| 待决定或实测 | LingBot 门后画面连续性、演出时的控制权、模型支持的控制输入与重置方式。 |

工程入口为 [Main.tscn](../Scenes/Main.tscn)。[玩家场景](../Scenes/FirstPersonPlayer.tscn)常驻，[旧测试舱](../Scenes/WalkTest.tscn)作为独立参考保留。[当前控制器](../Scenes/FirstPersonPlayer.cs)默认速度 3.2 m/s，眼高 1.65 m，垂直视角限制为 ±85°。Esc 释放鼠标并暂停行走，左键重新捕获。

## 2. 关卡如何运行

```mermaid
flowchart TD
	Story[剧情状态与已确认的选择] --> Config[节点配置]
	Config --> Level[白盒模板、参数、生成点]
	Config --> Visual[初始帧与参考图]
	Input[玩家输入] --> Physics[Godot 移动与碰撞]
	Level --> Physics
	Physics --> Events[交互与演出]
	Events --> Story
	Physics -->|实际相机运动| Adapter[模型输入适配]
	Visual --> Adapter
	Adapter --> Model[LingBot 推理]
	Model --> Buffer[异步帧缓冲]
	Physics --> Whitebox[白盒视图]
	Whitebox --> Output[背景选择与合成]
	Buffer --> Output
	Events --> FG[手部、前景道具、UI]
	FG --> Output
```

### 已实现的关卡工作流 · 2026-12-15

在 [Main.tscn](../Scenes/Main.tscn) 中，Player、WorldEnvironment、LevelManager 和 LevelDebug 常驻。[LevelManager](../Levels/LevelManager.cs) 在启动时沿 `NextLevelId` 向前、向后查找相连的房间，同步实例化整条测试路线。按[剧情节点](Story.md#k19-001)配置的默认路线为医院 K19-001 → 生活舱 K19-002 → 指挥室 K19-003 → 反应堆舱 K19-004。四个房间同时加载并保留碰撞，普通交互只在当前房间生效。默认从上游开门。当前支持单链，目标缺失、环路或多个前驱均视作配置错误。

启动和调试跳转会重建路线。房间先在场景树外对齐并移除相接处的封板，再加入 RuntimeRoot，让碰撞体直接在最终位置生效。玩家在目标房间的 Entrance 出生，重置速度和相机俯仰。`LayoutLoaded` 用于恢复门、物品与一次性区域的状态，`LevelChanged(id)` 用于更新当前房间。正常走过已连接的门时，玩家中心在门洞内越过门槛 5 cm 后才触发后者。判断使用门的局部坐标，保留世界位置、速度、视角与房间状态。只有实际跨门会发送 DoorCrossed，调试加载不会触发。

#### 场景编辑与预览

**固定布局在场景树里编辑，剧情差异由配置控制。** 直接打开下表的模板即可查看和移动几何、碰撞、灯具及固定物件。所有模板均为普通 Godot 场景，不依赖代码生成房间。

| 索引与配置 | 直接编辑的场景 | 内容 |
|---|---|---|
| 0 · [K19-001](../Levels/Definitions/K19-001.tres) | [Hospital](../Levels/Templates/Hospital.tscn) | 医院病房。独立木门、床与书桌。运行配置在 Desk 生成文档。 |
| 1 · [K19-002](../Levels/Definitions/K19-002.tres) | [RestCabin](../Levels/Templates/RestCabin.tscn) | 9 m 休息舱，剧情中称生活舱。两侧共六组双层床，LeftFar 生成箱子。 |
| 2 · [K19-003](../Levels/Definitions/K19-003.tres) | [CommandRoom](../Levels/Templates/CommandRoom.tscn) | 指挥室，海图、无线电、弧形舱壁及仪表。 |
| 3 · [K19-004](../Levels/Definitions/K19-004.tres) | [ReactorRoom](../Levels/Templates/ReactorRoom.tscn) | 反应堆舱，绿色舱灯、金属格栅、两侧机组及护栏。 |
| 4 · [K19-005-Reactor](../Levels/Definitions/K19-005-Reactor.tres) | [ReactorRoom](../Levels/Templates/ReactorRoom.tscn) | 对应剧情 005 第二张图。灯光变红，Breach 与 Leak 分别生成幽蓝光环与蒸汽。 |
| 5 · [K19-009](../Levels/Definitions/K19-009.tres) | [Courtroom](../Levels/Templates/Courtroom.tscn) | 军事法庭，木栏、被告席、审判台和三盏吊灯。 |
| 6 · [K19-016](../Levels/Definitions/K19-016.tres) | [MemorialVault](../Levels/Templates/MemorialVault.tscn) | 以 016 配图的室内停棺区为准。文字版的雨中墓园未制作。入口接 K19-015，出口舱门连接 K19-017。 |
| 7 · [K19-017](../Levels/Definitions/K19-017.tres) | [B59Command](../Levels/Templates/B59Command.tscn) | B-59 指挥室，暖色应急照明、中央会议桌。 |
| 8 · [K19-006-Command](../Levels/Definitions/K19-006-Command.tres) | CommandRoom | 警报时的指挥室，连接索引 4。海图桌旁可操作电台。 |
| 9 · [K19-010](../Levels/Definitions/K19-010.tres) | ReactorRoom | 抢修队归来，前方为阿廖沙，身后为撤离触发区。 |
| 10 · [K19-012](../Levels/Definitions/K19-012.tres) | RestCabin | 撤离路线的生活舱，通向索引 12。 |
| 11 · [K19-013](../Levels/Definitions/K19-013.tres) | RestCabin | 直面路线的生活舱，左侧铺位有另一名水兵。出口舱门连接 K19-015。 |
| 12 · [K19-014](../Levels/Definitions/K19-014.tres) | CommandRoom | 蓝光蔓延的指挥室，进入结局 D。 |
| 13 · [K19-015](../Levels/Definitions/K19-015.tres) | Hospital | 窗边有阿廖沙，供 015 与 021 复用。入口接 K19-013，出口接 K19-016。 |

**场景验收 · 2026-12-15**　F1 → Esc → 剧情下拉框可选择任一节点。调试 006 请选剧情节点，直接跳到空间索引 8 会进入该空间对应的求救演出 007。门后空间拼接时只移除 EntrySocket/Cap，保留 Surround 补墙。

两间指挥室复用 [CommandHull](../Levels/Props/CommandHull.tscn)、[PlottingConsole](../Levels/Props/PlottingConsole.tscn) 和 [RadioBank](../Levels/Props/RadioBank.tscn)。新增表面材质使用 [Patina](../Levels/Materials/Ship/Patina.gdshader) 进行三平面噪声采样，可在 Ship 目录的材质资源上调节颜色、磨损、粗糙度与金属度。场景由 Godot 节点和嵌套 Prefab 组成。运行 `--headless --fixed-fps 60 --script res://Tests/ArtSmoke.gd` 验证出生点、拼接、警报变体与跨门。

1. 编辑布局时双击模板。生活舱中的 Shell 是墙、顶和地面，EntrySocket/Cap 与 Exit/Forward 是两端舱壁，Structure、Deck、Utilities、Furniture 分别放肋架、地板、灯和管线、固定陈设。将 [Props](../Levels/Props) 里的场景拖入对应分组即可复用。修改源 Prefab 会影响所有实例，调整单个实例的位置只影响当前布局。
2. 检查整关时用 Godot 4.7.1 .NET 编译 C#，打开 [Main.tscn](../Scenes/Main.tscn)，选中 LevelManager。Preview Index 控制编辑器预览，Start Index 控制 F5 出生关卡。索引从 0 开始。运行时 F1 打开调试面板。
3. 在 LevelManager 的 Editor Preview 分组中，关闭 Enable Preview 会清空并停用预览。Clear preview 仅清空本次预览，点击 Refresh preview 或修改预览配置可重新生成。工具脚本每 0.2 秒检查变体与生成点配置。修改模板或道具后先保存，再点 Refresh preview。配置无效时保留上一段有效预览并显示警告。
   - Main 保存两个空容器。PreviewRoot 仅容纳临时预览，刷新时从场景树移除所有旧实例，再挂载一个新实例，避免 C# 脚本重载后出现重叠。预览实例不随 Main 保存。
   - 启动游戏时清空 PreviewRoot，整条测试路线加载到 RuntimeRoot。两个容器均由 LevelManager 管理，请在模板中编辑模型。
4. [K19-005](../Levels/Definitions/K19-005.tres) 作为可选变体保留，不加入默认路线。在编辑器把它临时加入 Levels 数组并切换 Preview Index，可查看生活舱的警报灯光和 RightNear 箱子。Emergency 只修改当前实例中属于 `cabin_lights` 组的 OmniLight3D 颜色。

#### 模块与关卡约定

- [医院门](../Levels/Props/HospitalDoor.tscn)和[潜艇舱门](../Levels/Props/Hatch.tscn)以门槛中心为原点，Leaf 独立包含门扇和碰撞，旋转轴在左侧。舱门由[舱壁](../Levels/Props/Bulkhead.tscn)实例化。门洞净宽 1.3 m、高 2.2 m。靠近按 E，[SwingDoor](../Levels/SwingDoor.cs) 按玩家所在侧选择旋转方向。Leaf 是 AnimatableBody3D，绕左侧门轴在 0.85 秒内转动 90°，碰撞同步旋转。玩家挡住门扇时会沿门法线短暂后退让位。单向跨门后立即在身后增加临时碰撞，待玩家胶囊离开旋转范围，门扇自动回转，完全关上后由门扇继续阻挡。没有后继的门保持关闭且无交互提示。
- [双层床](../Levels/Props/Bunk.tscn)、[柜子](../Levels/Props/Locker.tscn)、[管组](../Levels/Props/PipeRack.tscn)、[灯](../Levels/Props/CabinLight.tscn)、[肋架](../Levels/Props/Frame.tscn)与[地板](../Levels/Props/DeckPanel.tscn)均可单独编辑。管组和地板按 3 m 间距摆放。共用材质放在 [Materials](../Levels/Materials)。
- 新模板保留 Node3D 根节点和直属 Entrance、Exit、SpawnPoints。Entrance 是调试出生点，局部 −Z 为初始视线。Exit 放在出口门槛中心，其下挂一扇门或含门的舱壁。作为后继的模板还要提供直属 EntrySocket，位于入口门槛中心。两个接口均为 Marker3D，局部 −Z 沿路线前进方向，Y 向上，保持单位缩放。
- 拼接时，B 在 LevelManager 下的变换为 `A.Transform * Exit.Transform * EntrySocket.Transform.AffineInverse()`。入口封板及附带碰撞放在 EntrySocket/Cap 下，单关预览时保留，连接后移除，两侧共用 A 的门。布置转角时需自行避免房间重叠。
- 复制配置，设置唯一 Id，把模板拖入 Level Scene，再将配置加入 Main 的 Levels 数组。前一段的 Next Level Id 填目标 Id，末段留空。数组顺序只用于调试。`LoadLevel("K19-002")` 可直接跳到休息舱。
- [LevelSpawn](../Levels/LevelSpawn.cs) 的 Prefab 接受以 Node3D 为根的 PackedScene。Anchor 填 SpawnPoints 下直属 Marker3D 的名称，区分大小写。Offset 是相对锚点的局部位置，Yaw Degrees 以度为单位。布置后检查碰撞是否侵入出生点或走道。
- [LevelDefinition](../Levels/LevelDefinition.cs) 的 Initial Image 和 Reference Images 保存纹理引用。调试面板只显示初始帧缩略图。目前没有启动推理服务，门和箱子保留白盒碰撞，医院文档支持拾取。

#### 运行时调试与验收

| 操作 | 结果 |
|---|---|
| F1 | 开关[调试面板](../Levels/LevelDebug.tscn)，查看 ID、模板、坐标、朝向与初始帧。 |
| Page Up / Page Down | F1 面板打开时，清空进度并跳到目标房间的首个剧情节点。 |
| R | 面板打开时重载当前空间，保留剧情、拾取记录和门的外观与锁定配置。 |
| Esc → 下拉列表 → 点击面板外 | 释放鼠标、选择关卡、重新捕获鼠标。 |

F1 面板显示空间、当前剧情、标记和最近四条事件。Esc 释放鼠标后可选择剧情，点击“重置并跳至选中剧情”或“从头开始”开始新会话。调试跳转只初始化目标节点，不模拟前置剧情。

### 距离交互 · 已实现

[Interactable.tscn](../Interaction/Interactable.tscn) 是可拖入任意场景的 Area3D。它只检测玩家胶囊与球形区域是否重叠，不产生物理阻挡，不检查朝向、射线或遮挡。隔墙也可能命中，布置时不要让球体伸入相邻通道。玩家位于物理层 2，仍与第 1 层环境碰撞。交互区域位于第 3 层，只监听第 2 层。

#### 配置一个交互点

1. 把 Interactable 拖到物件下或直接放进关卡。调整节点位置和 Radius。每个实例独立设置半径，单位为米。实际触发距离还包含玩家胶囊的半径。不要缩放父节点来改变交互范围。
2. 填写全局唯一且稳定的 Id。留空会忽略此区域。Enabled 控制当前是否可用。One Shot 默认开启，触发后禁用当前实例。
3. 设置 Mode 和 Prompt。Manual 模式在靠近时显示 E 键提示，按 E 触发。多个手动目标重叠时，[控制器](../Interaction/InteractionController.cs)选择距离玩家原点最近的区域中心。Esc 释放鼠标后暂停手动交互。Automatic 模式自动触发，关闭 One Shot 时需离开再进入才能重复触发。自动剧情区的 Prompt 用作反馈字幕，可留空。
4. 在 Godot 的信号面板连接区域的 `Interacted()`，或在 C# 里订阅 `area.Interacted += HandleInteraction`。玩家节点下的 InteractionController 还会发送 `Triggered(Interactable area)` 和 `PromptChanged(text)`。交互检测不负责切换关卡。

#### 物品与事件

| 示例 | 使用方式 | 状态查询 |
|---|---|---|
| [医院文档](../Levels/Props/Document.tscn) | 根节点挂 [Pickup.cs](../Interaction/Pickup.cs)，设置 Item Name，直接子节点放一个手动交互区域。按 E 后隐藏物件，向剧情系统报告 `ItemCollected`。 | `StoryDirector.HasItem("hospital.medical_notice")` |

[Main.cs](../Scenes/Main.cs) 只订阅一次控制器的 `Triggered`，根据触发区域区分拾取、自动进入和手动交互。运行时换门或新增交互点也走这条路径。物品和事件记录可通过 StoryDirector 实例的 `HasItem`、`HasRead` 和 `HasEvent` 查询。[HUD](../Interaction/InteractionHud.tscn) 显示提示与 4.5 秒反馈。拾取记录与一次性剧情事件保存在本次游戏内，切关与 R 重载都保留，重启游戏清空。普通手动交互的 One Shot 只对当前实例有效。带 Body 正文的物品弹出阅读面板，阅读期间暂停移动与视角。E 或 Esc 收起并发出 ItemRead。尚无背包界面或磁盘存档。

### 剧情系统第一版 · 2026-12-15

**剧情始终向前。只有 006 允许跨舱往返。** 006 的 Return Via 填入出口所属空间 `K19-006-Command`。从反应堆舱按 E 打开身后的舱门后，门保持开启。两边的 DoorCrossed 只触发对白，按 E 操作电台或反应堆才会记录分支并关闭舱门。其余节点不允许跨门返回。

#### 在 Inspector 配置

1. [Main 的 StoryDirector](../Story/StoryDirector.cs) 持有 Nodes 数组。按 [Story.md](Story.md) 编号维护 [Story/Nodes](../Story/Nodes) 下的 StoryNode 资源。Levels/Definitions 保存空间，Story/Nodes 保存事件与状态变化。两者的 ID 可以不同。启动按 Start Index 所在空间匹配第一个 Entry Level 相符的剧情节点。Entry Level 也供调试跳转使用。
2. On Enter 按序执行。Reactions 与 Transitions 均为 [StoryRule](../Story/StoryRule.cs) 数组。Trigger 选事件，Sources 可填写多个备选来源，留空匹配任意来源。Interacted、AreaEntered 和物品事件使用交互 ID，DoorCrossed 使用目标空间 ID，SequenceCompleted 与 TimerElapsed 使用任务名。
3. Conditions 按 All 或 Any 组合，空数组直接通过。每条 [条件](../Story/StoryCondition.cs) 选择 Flag、Item、Visited、Event 或 Read，Expected 关闭表示取反。Event 检查本轮已发生的来源 ID，建议使用带场景前缀的唯一名称。
4. 同一事件先依序执行所有满足条件的 Reaction，Once 默认开启。然后只选第一条满足条件的 Transition，执行动作，记录分支，进入 Next Node。Ending 会停止接受剧情事件。目标 Entry Level 与当前房间相同时就地推进，否则重建目标路线。Keep Pose 用于 004 → 005，保留房间局部位置和朝向。
5. [动作](../Story/StoryAction.cs)支持增删标记、字幕、门锁、换门、定时器、演出与 LingBot 请求。门动作的 Key 填出口所属的空间 ID，ChangeDoor 另填 SwingDoor 场景。动作列表按序发起，不阻塞。PlaySequence 发出 SequenceRequested，Seconds 大于零时模拟延时完成，零时由外部回报 SequenceCompleted。等待演出可另配完成事件的规则。切换节点会作废旧计时器。SendLingBotEvent 只发信号，尚未连接推理服务。

剧情节点 ID 由配置者保证唯一。启动时只查找当前空间的入口，触发跳转时才查找目标节点。找不到节点或门时，当前调用会报错并中断。例如换门失败后，后续解锁和写入标记的动作不会执行，之前已经执行的动作也不会回滚。

6. Interactable 的 Required Node 限定该交互点在哪个剧情节点可用，留空则只看房间和交互自身状态。Card Text 用于显示暂停操作的字幕卡，Background 控制背景。Ending 显示结局标题和重新开始提示。

#### 白盒流程验收

[剧情表](../Story/Nodes)由 22 个可在 Inspector 编辑的 StoryNode 组成。各场景通过 LevelSpawn 引用[黄色方块](../Levels/Props/YellowSoldier.tscn)或包含它的交互预制体。剧情演出使用对白、计时器、灯光、手部贴图及字幕卡。完整音频和人物动画待接入。

| 节点 | 操作与结果 |
|---|---|
| 001 → 002 → 003 | 读任一医院物品，穿门进入生活舱。经过阿廖沙听取对白，进入指挥室后可选读红色密令。 |
| 004 → 005 → 006 | 走近舱内巡检区，警报 4 秒后进入决策。 |
| 006 → 007 → 009 | 回身开门进入指挥室，靠近无线电台按 E。求救后进入结局 C。 |
| 006 → 008 → 010 | 在反应堆舱靠近抢修组按 E。等待 5.5 秒，阿廖沙出现在前方。 |
| 010 → 012 → 014 | 退至身后舱门中央触发撤离，进入独立的生活舱，开门走进指挥室，进入结局 D。 |
| 010 → 011 → 013 | 靠近黄色方块按 E，等 3.5 秒解锁前门。进入生活舱，按 E 触碰左侧水兵；2.5 秒演出后出口舱门解锁，开门进入医院。 |
| 015 → 016 → 017 → 018 | 窗边 5 秒演出后解锁出口门，跨门进入葬礼；葬礼 8 秒演出后解锁出口舱门，跨门进入 B-59，再走近中央桌。 |
| 018 → 019 → 021 | 靠左侧绿色按钮按 E，黑屏后回到病房，进入结局 B。 |
| 018 → 020 → 022 | 靠右侧红色按钮按 E，白屏转黑后进入结局 A。 |

各结局按 Enter 重新开始。编译后运行 `--headless --fixed-fps 60 --script res://Tests/StoryRoutes.gd`，从 001 逐条走完四个结局，并测试 006 在两舱分别重载后仍可往返。测试使用真实输入和物理帧，不直接调用剧情跳转。

#### 001 → 002 验收

医院木门初始上锁。靠近书桌按 E 阅读病危通知单或旧照片，收起任意一件会显示对应独白、请求声呐演出、换成水密门并解锁。再读另一件只显示对应独白。门打开时仍为 001，跨过门槛切到 002 并锁住退路。旧照片采用白盒占位模型。

编译后用 Godot .NET 运行 `--headless --fixed-fps 60 --script res://Tests/StorySmoke.gd`。测试涵盖自动区域、手动交互、双阅读路径、换门、单向通行、重载、重新开始、条件组合、分支互斥和过期计时器。

### 剧情、空间与演出

剧情节点描述一段叙事，空间模板描述可行走的几何，演出描述在什么条件下发生什么。三者分别配置。一个节点可以留在原地改变状态，也可以经历多个空间。多个节点可以共用一个空间模板。

| 职责 | 建议实现 | 需要保证的行为 |
|---|---|---|
| 剧情推进 | Story Director | 持有当前节点、已完成交互与分支选择。按条件选择后继，结局停止推进。 |
| 关卡管理 | Level Manager | 实例化白盒，应用环境参数，准备出口，切换后回收旧实例。玩家与相机常驻。 |
| 物件生成 | PackedScene + Marker3D | 按命名锚点和局部偏移放置物品、NPC 代理、触发区与特效。缺少锚点时报出节点 ID 和锚点名。 |
| 演出控制 | 事件与动作序列 | 接收进入、靠近、交互、动画结束等事件，驱动手部、音效、字幕和门锁。明确能否重复、何时完成、退出时如何取消。 |

当前样例用 Godot 自定义 Resource 保存每个节点的运行配置，以 `K19-XXX` 关联 [Story.md](Story.md)。剧情文档维护叙事与候选路线，运行配置维护具体场景、锚点和动作。沿用 [NodeSchema.md](NodeSchema.md) 的约定，编号不决定顺序，`inferred` 路线待确认，`condition: null` 不能触发自动跳转。

### 用生活舱验证场景复用

| 节点 | 白盒与交互提案 | 视觉输入提案 |
|---|---|---|
| [001 医院醒来](Story.md#k19-001) | 床边出生，桌面放置可阅读道具。门外观变化与开门分为两个事件。 | [病房](../img/K19-001_01.jpeg)作为初始帧，[舱门出现](../img/K19-001_02.jpeg)作为变化参考。 |
| [002 生活舱](Story.md#k19-002) | 休息舱使用双层床阻挡，保留中间通道。 | [正常生活舱](../img/K19-002_01.jpeg) |
| [005 主冷却系统破裂](Story.md#k19-005) | 生活舱段复用 002 的几何，增加士兵代理和警报。后续换舱时机待定。 | [事故生活舱](../img/K19-005_01.jpeg)和[反应堆舱](../img/K19-005_02.jpeg)分别对应不同环境。 |

配图顺序只记录画板排布。初始帧需明确绑定到某次生成的起点，参考图可用于人工对照。模型能否在生成中途接受另一张参考图，需要单独验证。没有独立配图的节点可延续当前画面，具体按演出决定。

### 剧情分支与动态回收（待实现）

1. 进入当前段时，加载必要的碰撞、交互代理与演出，按候选路线预载资源。
2. 玩家触发出口时，先检查门锁和剧情条件。只有明确约定的事件才能锁定选择。一次交互只启动一次切换。
3. 延用白盒的门槛拼接和单向通行。在开门前准备好两侧碰撞与目标画面，跨门时同步剧情状态与模型输入。
4. 离开后取消旧段事件与未完成的演出。在关门遮挡后回收旧段，保留剧情记录。

**2026-12-15 例外约定**　[006](Story.md#k19-006) 中两舱往返只改变玩家所在的空间，剧情节点保持不变。[010](Story.md#k19-010) 在身后舱门处设置独立撤离区域，触发后切入新路线。

## 3. 画面合成

建议按以下顺序绘制。白盒模式和神经渲染模式共用玩家、碰撞、交互与 UI。

| 从底到顶 | Godot 表现方式 | 内容 |
|---|---|---|
| 白盒 | 3D 世界与 Camera3D | 地面、墙、门、代理物体、基础光照。保留可独立游玩的调试画面。 |
| 神经背景 | CanvasLayer + 全屏 TextureRect | 显示最近有效的 LingBot 帧。白盒模式隐藏此层。 |
| 前景 | CanvasLayer + AnimatedSprite2D / Sprite2D | 右手跟随交互，左手由剧情动作短暂抬起。平时双手隐藏。 |
| UI 与调试 | 独立 CanvasLayer | 准星、交互提示、字幕、文档、转场和性能信息。 |

二维手部以透明贴图直接叠加。若后续需要把前景作为独立 RGBA 纹理交给合成器，再使用透明背景的 SubViewport。保持 UI 与模型输入分离，避免字幕或手部被模型重复生成。

### 手部动画配置

[HandOverlay](../Scenes/HandOverlay.tscn) 常驻 Main 的第 5 层，位于 3D 画面与第 10 层 HUD 之间。[脚本](../Scenes/HandOverlay.cs) 按视口高度等比缩放，Height Ratio 默认 0.74。两手分别贴住左右底角。对白放在顶部，阅读面板及转场保留在手部上方。

- 在交互点的 **Right Hand** 中选动作。None 不播放，Grab 用于开门、拾取，Reach 用于触碰水兵、操作电台和下达抢修命令。只有触发交互时才播放。按 E 时门和手同时开始，关门、路过和按锁住的门均不触发。B-59 的按钮沿用立即切黑或切白的演出。
- 在剧情节点的 **Outfit** 中选 Army 或 Hospital。013 触碰水兵时先按原外观伸手，再用 [BlueFire](../Story/BlueFire.tres) 写入本轮的 `blue_fire` 标记。此后换装保留蓝火。015–022 进场时也设置同一标记，方便 F1 直接跳转。重新开始清除标记。
- 在 RightHand 的 **Sprite Frames** 中编辑右手动画。四套外观各有 Grab 与 Reach。Grab 为 5 FPS，Open 和 Close 各 0.2 秒。Reach 只显示 Open 0.4 秒。均不循环，播放完自动隐藏。
- 在 On Enter 或 Reactions 的 Actions 添加 **ShowLeftHand**，将透明贴图拖入 **Hand Texture**，**Seconds** 填含抬手和收手的总时长。动作独立于右手，重载和跳转会收起旧手势。

| 节点 | 左手演出 | 总时长 |
|---|---|---|
| 002 | 进入生活舱，查看年轻时的手掌与军装袖口 | 1.2 秒 |
| 005、012 | 冷却事故和撤离时查看盖革计数器，使用原始 L_Army_GG | 2.4 秒、1.7 秒 |
| 013 | 触碰水兵 0.4 秒后，抬起带蓝火的左掌 | 2 秒 |
| 021 | 回到病房，抬起带蓝火的病号服左掌 | 1.8 秒 |

**遮挡限制**　全屏背景会覆盖白盒中所有普通 3D 物体。一个可交互的白盒道具在最终画面里可能完全不可见。每个交互物都要明确由模型表现、由 Godot 另行绘制，还是仅用作碰撞代理。二维前景默认始终在最前面，手指与门把手交错等遮挡需要额外遮罩或拆分动画。

## 4. LingBot 接入与空间校准

课程目标模型为 `robbyant/lingbot-world-v2-1.3b-causal-fast`。以下是 Godot 侧拟保留的数据，模型实际接受的输入以推理端验证为准。

- **运动**　记录碰撞求解后的相机位姿、帧时间、视场角与宽高比，同时保留输入动作。验证模型接受相对位姿还是离散动作。顶墙时即使 W 仍按下，实际前移量也应为零。
- **时序**　为每次生成分配会话 ID，记录输入序号、采样时间和返回帧序号。推理与游戏循环异步运行。显示端使用有界缓冲，优先显示当前会话最新的完整帧，丢弃过期画面。切换节点后拒绝旧会话的迟到帧。
- **延迟**　短暂断帧时保留最后有效画面，保持本地输入与 UI 更新。长时间停滞时提示等待，限制依赖视觉定位的交互。记录首块延迟、稳态生成 FPS、画面滞后和峰值显存。
- **对齐**　从同一出生点测试直走、侧移、原地转头、回头和撞墙。对比门中心、门框宽度与交互提示出现时机。先检查初始构图、视场角和移动尺度，再判断是否存在模型漂移。

### 调试视图

| 模式 | 检查目的 |
|---|---|
| Whitebox | 关闭推理服务后，仍能验证碰撞、生成点、演出和剧情推进。 |
| Neural | 查看最终背景、手部和 UI 的合成效果。 |
| Overlay | 半透明叠加模型画面与白盒，检查门框、墙角和交互点偏差。 |
| Split View | 并排查看两路画面。尽量使用与返回帧对应时刻的白盒相机，避免把延迟误判为空间漂移。 |

## 5. 开门与场景切换

**优先验证方案 A。** 2026-12-13 记录的前期实测中，团队用单张提示图和提示词控制 LingBot，注册开门事件后门能正常打开，但门后延续了原提示图的环境。此次结果只确认了开门动作可触发。能否指定门后的目的地仍待验证。具体模型版本、调用参数和录屏待补。

| 方案 | 当前取舍 |
|---|---|
| A · LingBot 生成开门和门后空间 | 首选实验。测试第二张图能否在同一段连续生成中约束门后区域。 |
| B · Godot 单独渲染实体门 | 暂时搁置。透视匹配、遮挡和背景原有门体的处理成本过高。 |
| C · Godot 用前景演出和遮挡切换生成会话 | 保留为降级方案。若 A 无法稳定控制目的地，再评估遮挡时长和操作限制。 |

### 第二张提示图实验（待做）

1. 先核对现有推理接口能否在生成过程中追加图像条件，或在开始时提供多张有时序约束的图。记录第二张图何时进入模型、是否重置上下文。若只能重启并替换整帧，归入 C 的测试。
2. 固定[病房舱门](../img/K19-001_02.jpeg)、提示词、开门事件和相机轨迹。先复现单图结果，再分别用[生活舱](../img/K19-002_01.jpeg)和[指挥室](../img/K19-003_01.png)作第二张图。指挥室只作对照，不改变剧情路线。若能控制随机种子，各组使用相同的一组种子。
3. 开门后先停在原地。检查门框外侧的病房是否稳定、门洞内是否随第二张图出现相应的床铺或控制台。记录整幅画面提前变换、门后仍是病房、两组目的地相同等失败情形。
4. 通过静止测试后再侧移、跨过门槛、回头。分别记录门框遮挡、目的地连续性、跨门时的画面跳变和延迟。回头观察时检查已关闭的舱门。

建议第一轮只做医院和生活舱、一扇门、一个可交互物。先用静态图检查图层与切换，再接实时推理重走同一路线。验收时检查分支只触发一次、旧帧不串入新段、切换时不穿墙、前景与 UI 不随推理卡住。按课程要求连续交互至少两分钟，并分别记录游戏帧率和模型出帧率。

后续确认方案时，将结论移到对应章节，写明影响的节点和验证结果，更新页首日期。剧情路线变动同步维护 [剧情节点](Story.md)与[路线图](StoryGraph.md)。
