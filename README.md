# K19 | 病房与生活舱

Godot 管理关卡、剧情、碰撞与交互。可选的 LingBot 画面接入覆盖 K19-001 和 K19-002 的初始布局。其余房间使用原生三维场景。目录中的 `ward.bank`、`cabin.bank` 是本项目的标定视频块，均不含模型权重。

## 先玩三维版本

安装 Godot 4.7.1 .NET 和 .NET 8 SDK。以下 PowerShell 命令在仓库根目录执行，`godot` 指向 .NET 版可执行文件。首次构建会还原 NuGet 依赖。

```powershell
dotnet build K19.csproj
godot --headless --import
godot
```

用 WASD 移动，鼠标调整视角。到右侧书桌按 E 阅读病危通知单，再按 E 合上。查看旧照片后退到中间过道。靠近水密门按 E，等门打开后走进生活舱。走过最后一排铺位，在手轮前开门。Esc 释放鼠标，点击画面重新进入。

## 离线复现两间房的写实路线

使用 Python 3.11 或 3.12。先在终端一启动本机服务。服务仅监听本机回环地址。退出服务按 Ctrl+C。

```powershell
python -m pip install -r requirements.txt
$env:K19_REPLAY = "1"
python -B -u LingBot/bridge.py
```

看到 `REPLAY ready` 后，在终端二运行以下命令。两个进程都需要设置回放标志。

```powershell
$env:K19_REPLAY = "1"
$env:K19_LIVE_PORT = "19619"
godot --resolution 832x464 --disable-vsync --max-fps 90
```

离线模式按相机位置读取同一路线的模型观测。它复用交互、光流和着色器，不能测量新帧推理速度，也不支持任意视角生成。F2 在三维视图和合成视图之间切换。F3 用于查看已经收到的实时源帧。进入生活舱后沿中间过道走，剧烈转身会偏离可用视角。

## 在线实验

在线模式依赖课程实验室已部署的四卡运行环境。两个终端均取消 `K19_REPLAY`，使用相同的服务端口。启动前先确认资源分配。使用本机已验证的 SSH 主机密钥和登录密钥，在服务终端设置 `K19_HOST`、`K19_USER`、`K19_REMOTE_ROOT`、`K19_CARDS`。最后一个变量是四张已获分配的空闲设备编号，用逗号分隔。也可以指定已有实验室连接器目录 `K19_DEV`。

远端根目录需要 `.venv/bin/python`、`weights/assets`、`player` 和 `experiments/a100_realtime_20261206`。实验目录包含 upstream、live_code、sage2_source、live_session 和定制的注意力分片实现。模型为 [LingBot-World 2.0 Small](https://github.com/robbyant/lingbot-world-v2) 的 1.3B causal-fast 版本。仅安装上游库无法替代课程四卡环境。不要向仓库提交权重、凭据或本地连接配置。

```powershell
python -B -u LingBot/bridge.py
```

等待 `MODEL ready`，在客户端终端设置 `K19_LIVE_PORT` 并运行 Godot。服务按会话加载模型，远端进程最长运行 30 分钟。

## 验证

在未设置联机环境变量的终端检查故事状态机。

```powershell
godot --headless --fixed-fps 60 --script res://Tests/StorySmoke.gd
godot --headless --fixed-fps 60 --script res://Tests/StoryRoutes.gd
```

[神经画面、相机矩阵和隔离走查](Docs/NeuralRoute.md) · [故事图](Docs/StoryGraph.md) · [工具使用记录](AI_Usage_Log.md)

运行范围仅包括病房到生活舱的写实路线。影像中的水兵与三维占位物位置存在偏差，交互仍由关卡触发区决定。实测中已有缓存的回放与首次推理应分开统计。
