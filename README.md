# K19 · 临终回溯

Godot 4.7.1 .NET 负责碰撞、物品、门锁和 22 个剧情节点。LingBot 画面按相机位置与剧情状态读取。四个结局均有离线画面，正常试玩无需实验室账号或显卡。

[操作与四条路线](Docs/Play.md) · [定稿剧情图](Docs/StoryGraph.md) · [剧本](Docs/Story.md) · [AI 使用记录](AI_Usage_Log.md)

## 从源码试玩

以下命令在仓库根目录运行。Windows 下若 Godot 导入时把 SDK 路径显示成问号，建议使用安装在纯英文路径下的 .NET 8 SDK。使用 .NET 8 SDK、Godot 4.7.1 .NET 和 Python 3.11 或 3.12。将 Godot 可执行文件加入 PATH 并命名为 godot，或在 PowerShell 中把 $env:GODOT 设为它的绝对路径并用 & $env:GODOT 代替 godot。

```powershell
dotnet build K19.csproj
godot --headless --import
python -m pip install -r requirements.txt
python -B -X utf8 LingBot/make_cache.py
```

首次运行及视频更新后执行缓存构建。它读取仓库内的四个 .bank 文件，生成 LingBot/ward 下的 13 块病房画面和 LingBot/warm.bank 中的反向光流及预解码帧。生成文件约占 470 MB，可从源视频重建。跳过此步时由服务按需解码，首次取帧较慢。

在第一个终端启动本地回放服务。

```powershell
$env:K19_REPLAY = "1"
$env:K19_LIVE_PORT = "19619"
python -B -X utf8 -u LingBot/bridge.py
```

看到 REPLAY ready 后，在另一个终端运行游戏。

```powershell
$env:K19_REPLAY = "1"
$env:K19_LIVE_PORT = "19619"
godot --resolution 1152x640 --disable-vsync --max-fps 60
```

在没有设置 K19_LIVE_PORT 的终端运行 godot 可单独查看三维版本。写实模式下按 F2 对照三维场景。侧向和背向的视角受源图覆盖范围限制。缓存回放的速度不代表在线推理吞吐量。

## 空间同步与回归测试

四结局沿用同一剧情图。房间按可达路线预取，接近水兵时依据行走距离索引模型序列，补偿模型和玩家之间的位移差。反应堆、居住舱、病房、停棺区的门扇朝下一舱打开。舱壁与门使用同一相机投影。

在未设置 K19_LIVE_PORT 的终端检查剧情。Windows 可用下列录制脚本启动独立的本地回放服务和隔离渲染桌面。测试名首字母为结局，每次使用新名称。带 preview 的 B 线从反应堆舱开始，B01 从病房开始。

```powershell
godot --headless --fixed-fps 60 --script res://Tests/StorySmoke.gd
godot --headless --fixed-fps 60 --script res://Tests/StoryRoutes.gd
$env:K19_DEMO_CLOCK = "30"
$env:K19_PROBE = "1"
python -B -X utf8 Tests/record_route.py Bpreview01
```

K19_PROBE 在前两道舱门前加入停步、后退与返回。K19_DEMO_CLOCK=30 采用固定时间步长，取消设置后按真实时间记录。录像无音轨。验证/blocks 下的日志分别记录相机到门平面的距离 door_z、铰链角度 leaf_deg、角色坐标 player_z 和真实时间 real_ms。

## 版本与实验环境

[首段预提交源码](https://github.com/Zirui-Zhu-dev/K19/tree/314ec86e8908de9f1d6b2a68f63fc2d18fba0eee) 对应病房至生活舱的解说视频和报告。[首段接入记录](Docs/Opening.md) 与 [机位协议](Docs/NeuralRoute.md) 保留了该阶段的实现细节。

在线实验使用课程实验室的模型权重、四卡适配器和本地连接器 door_remote_check。只有分配到物理卡 1、2、3、4 且确认空闲时才运行。在实验室环境设置 K19_DEV 指向连接器目录。K19_ONLINE_B=1 仅用于整条 B 线的在线采集。将完整的 70 块采集目录作为 make_cache.py 的参数会更新仓库内的对应视频，普通试玩无需传入参数。
