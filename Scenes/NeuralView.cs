using Godot;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using HttpClient = System.Net.Http.HttpClient;

/// <summary>以三维场景为几何基准。神经画面只在与当前机位一致的区域补充外观。</summary>
public partial class NeuralView : CanvasLayer
{
    const int Width = 576, Height = 320;
    const int FrameSize = Width * Height * 3;
    const string Door = "door.K19-001.K19-002";
    readonly HttpClient _http = new(new HttpClientHandler { UseProxy = false, MaxConnectionsPerServer = 2 }) { Timeout = TimeSpan.FromSeconds(90) };
    // 20 层显示合成结果，19 层只输出无界面的神经参考视图。
    readonly MeshInstance3D _screen = new() {
        Mesh = new QuadMesh { Size = new Vector2(2,2) }, Layers = 1u << 19,
        Position = Vector3.Forward, IgnoreOcclusionCulling = true,
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
    };
    readonly Label _status = new() { Position = new Vector2(14, 12), MouseFilter = Control.MouseFilterEnum.Ignore };
    readonly byte[] _pixels = new byte[FrameSize];
    readonly List<Sample> _samples = new();
    // Queue<T> 的底层为环形数组。只在主线程交接整块，生产任务不访问场景树。
    const int Capacity = 32;
    readonly Queue<Frame> _buffer = new(Capacity);
    readonly Queue<Request> _events = new();
    record Sample(ulong us, Transform3D pose, string keys);
    record Request(string epoch, int seq, string room, string node, string image, string @event,
                   ulong[] times, float[][] poses, float[] k, string[] inputs, byte[] anchor = null, int aisle = -1);
    record Reply(string epoch, int seq, int frames, int ms, int receiveMs, int decodeMs, bool cached);
    record Block(Reply meta, byte[] bytes, int offset, Request request);
    record Frame(Block block, int index, Transform3D pose);

    WardCache _ward;
    public string WardTrack { get; private set; } = "";
    public int WardIndex => _ward.Index;
    public float WardFraction => _ward.Fraction;
    public int WardHits => _ward.Hits;
    public int WardMisses => _ward.Misses;
    uint _worldLayers;
    Camera3D _camera;
    SubViewport _capture;
    Camera3D _anchorCamera;
    Transform3D _anchorPose;
    FirstPersonPlayer _player;
    SwingDoor _openDoor;
    float _normalSpeed;
    ShaderMaterial _warp, _guide;
    LevelManager _levels;
    StoryDirector _story;
    const int FlowSize = Width * Height / 2;
    readonly byte[] _motion = new byte[FlowSize];
    ImageTexture _texture, _flow;
    public float Subframe { get; private set; }
    public int Prepared => _aisle.Count;
    readonly Queue<Task<Block>> _pending = new(2);
    // 生活舱只走入口到前舱门的直过道。用纵向距离索引同一条生成轨迹。
    const float EntryZ = -4.06f, Step = .9f / 16;
    const int AisleBlocks = 10;
    readonly bool _replay = OS.GetEnvironment("K19_REPLAY") == "1";
    readonly List<Frame> _aisle = new();
    string _aisleEpoch;
    int _requestedBlocks;
    bool _inside, _waking;
    float _rise;
    string _epoch, _image;
    ulong _lastSample, _nextFrame, _lastRequest, _lastArrival;
    Transform3D _sent, _source, _tail;
    double _blockSeconds = 1.1;
    int _seq;
    bool _first, _compare, _raw;
    public int ShownSeq { get; private set; }
    public int ShownFrame { get; private set; }
    public int Buffered => _buffer.Count;
    public int Skipped { get; private set; }
    public bool Waiting => _inside ? AisleLag > Step : _image != null && Buffered == 0 && _pending.Count > 0 && Time.GetTicksUsec() >= _nextFrame;
    public bool Prefetched { get; private set; }
    public float AisleLag => _inside ? Mathf.Max(0, _source.Origin.Z - _camera.GlobalPosition.Z) : 0;
    public Transform3D SourcePose => _source;
    public int SentSeq => _seq;
    public string Epoch => _epoch;
    public bool Failed { get; private set; }
    public int ChunkMs { get; private set; }
    public int ReceiveMs { get; private set; }
    public bool Showing => _screen.Visible;
    public int TextureWidth => _texture?.GetWidth() ?? 0;

    internal void Bind(int port, FirstPersonPlayer player, StoryDirector story, LevelManager levels)
    {
        _http.BaseAddress = new Uri($"http://127.0.0.1:{port}/");

        _ward = new WardCache(_http);
        _http.DefaultRequestHeaders.ConnectionClose = true;
        _camera = player.GetNode<Camera3D>("Camera3D");
        // 共享同一物理世界。独立视口只在取参考帧时渲染，避免手、HUD 和上一轮输出进入模型。
        _capture = new SubViewport {
            Size = new Vector2I(Width, Height), World3D = _camera.GetWorld3D(),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled
        };
        AddChild(_capture);
        _anchorCamera = new Camera3D { Fov = _camera.Fov, Near = _camera.Near, Far = _camera.Far };
        _anchorCamera.CullMask = _camera.CullMask & ~_screen.Layers;
        _capture.AddChild(_anchorCamera);
        _player = player;
        _normalSpeed = player.WalkSpeed;
        _warp = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scenes/NeuralView.gdshader") };
        float halfHeight = Mathf.Tan(Mathf.DegToRad(_camera.Fov) / 2);
        _warp.SetShaderParameter("half_view", new Vector2(halfHeight * Width / Height, -halfHeight));
        _screen.MaterialOverride = _warp;
        foreach (var (name, file) in new[] { ("ward","door4"), ("hatch","gateA4"), ("desk","deskD4"), ("start","deskA1") })
        {
            using var image = Image.LoadFromFile($"res://LingBot/{file}.png");
            _warp.SetShaderParameter(name, ImageTexture.CreateFromImage(image));
        }
        _warp.SetShaderParameter("wake_view", GD.Load<Texture2D>("res://img/K19-001_01.jpeg"));
        _warp.SetShaderParameter("bedding", GD.Load<Texture2D>("res://img/K19-001_02.jpeg"));
        _warp.SetShaderParameter("cabin", GD.Load<Texture2D>("res://img/K19-002_01.jpeg"));
        _guide = (ShaderMaterial)_warp.Duplicate();
        _guide.SetShaderParameter("guide_only", true);
        _camera.CullMask &= ~(1u << 18);
        _worldLayers = _camera.CullMask;
        _anchorCamera.AddChild(new MeshInstance3D {
            Mesh = _screen.Mesh, Layers = 1u << 18, MaterialOverride = _guide,
            Position = Vector3.Forward, IgnoreOcclusionCulling = true,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        _levels = levels;
        _story = story;
        Layer = 1;
        _camera.AddChild(_screen);
        AddChild(_status);
        SetupRooms();
        _status.Visible = OS.GetEnvironment("K19_HUD") != "1";
        _status.AddThemeColorOverride("font_outline_color", Colors.Black);
        _status.AddThemeConstantOverride("outline_size", 5);
        levels.LayoutLoaded += () => Reset("reload");
        story.LingBotEventRequested += id => {
            if (id == "hospital.hatch_appeared") Reset(id);
        };
        player.GetNode<InteractionController>("InteractionController").Triggered += area => {
            if (area.Id != Door) return;
            _openDoor = area.GetParent<SwingDoor>();
            // 门由真实铰链驱动，停止继续提交将过期的病房请求。
            if (_aisleEpoch==null) BeginAisle();
        };
    }

    internal void Reset(string reason)
    {
        _epoch = Guid.NewGuid().ToString("N");
        _buffer.Clear();
        _openDoor = null;
        _nextFrame = _lastArrival = 0;
        Prefetched = false;
        ChunkMs = ReceiveMs = 0;
        ShownSeq = 0;
        ShownFrame = -1;
        _samples.Clear();
        _first = true;
        var level = _levels.Current;
        BindPassage(level.Id);
        var reference = level.Id switch {
            "K19-001" when _story.HasFlag("hospital.door_changed") => level.ReferenceImages[0],
            "K19-001" or "K19-002" => level.InitialImage,
            _ => null
        };
        _image = reference?.ResourcePath.GetFile();
        _inside = level.Id == "K19-002";
        _player.WalkSpeed = .70f;
        _player.BufferedMinZ=float.NegativeInfinity;
        _waking = (reason is "start" or "reload") && level.Id == "K19-001" && !_story.HasItem("hospital.medical_notice");
        _rise = 0;
        _camera.Position = Vector3.Up * 1.65f;
        UpdateBed(0);
        _source = _camera.GlobalTransform;
        _camera.CullMask = _worldLayers;
        _screen.Visible = !_compare && _image != null;
        _warp.SetShaderParameter("ready", false);
        if (_image != null) { BindObjects(_guide); BindObjects(_warp); }
        _status.Text = _image == null ? "" : "LingBot · 关键帧";
        if (reason == "reload") _events.Clear();
        if (_image == null)
        {
            _aisle.Clear();
            _aisleEpoch = null;
            return;
        }
        if (_recordB && !_inside)
        {
            if (reason=="start") BeginAisle();
            return;
        }
        if (!_inside)
        {
            _aisle.Clear();
            _aisleEpoch = null;
            // 仅在机位缓存之外建立实时模型会话。不要在同一位置重复推理。
            _events.Clear();
            return;
        }
        _ward.Clear();
        if (_aisleEpoch == null) BeginAisle();
        _epoch = _aisleEpoch;
    }

    // 门开始转动就提交预测机位，不等越过门槛。预热静止块只用最后一帧。
    void BeginAisle()
    {
        _aisleEpoch = Guid.NewGuid().ToString("N");
        _requestedBlocks = 0;
        _aisle.Clear();
        RequestAisle();
    }

    void RequestAisle()
    {
        int first = _requestedBlocks++ * 16;
        var poses = new float[4][];
        for (int j = 0; j < 4; ++j)
        {
            float z = EntryZ - Math.Max(0, first - 12 + 4*j) * Step;
            poses[j] = Matrix(new Transform3D(Basis.Identity,new Vector3(0,1.65f,z)));
        }
        float f = Height / (2 * Mathf.Tan(Mathf.DegToRad(75) / 2));
        _events.Enqueue(new Request(_aisleEpoch, ++_seq, "K19-002", "K19-002", "K19-002_01.jpeg",
            first == 0 ? "cross.K19-002" : "", Array.Empty<ulong>(), poses,
            new[] { f,f,Width/2f,Height/2f }, Array.Empty<string>(), aisle: first / 16));
    }

    // 睁眼时相机在病床上，第一次移动才起身到原控制器的位置。
    void UpdateBed(double delta)
    {
        if (_waking)
        {
            if (_rise > 0 || _player.Velocity.LengthSquared() > .01f && _player.IsOnFloor())
                _rise = Mathf.Min(1, _rise + (float)delta / 1.45f);
            var offset = new Vector3(-1.75f, -.40f, -.12f) * (1 - Mathf.SmoothStep(0,1,_rise));
            _camera.Position = Vector3.Up * 1.65f + _player.GlobalBasis.Inverse() * offset;
            if (_rise >= 1) _waking = false;
        }
        _warp.SetShaderParameter("rise", _waking ? _rise : 1f);
    }

    // 标定只覆盖床头、桌面、门的可达视角。其它方向仍走实时相机路径。
    void UpdateWard()
    {
        WardTrack = "";
        _warp.SetShaderParameter("ward_mode",0);
        if (_inside || _openDoor != null || _raw) return;
        var p = _camera.GlobalPosition;
        var v = _player.Velocity;
        float pitch = -_camera.RotationDegrees.X;
        float yaw = -_player.RotationDegrees.Y;
        if (yaw < -23 || yaw > 90 || pitch < -18 || pitch > 55) return;
        bool gate = _story.HasFlag("hospital.door_changed");
        float reach = new Vector2(p.X-1.88f,p.Z+1.2f).Length();
        bool look = pitch > 15 && reach < 2 && (p.X>1 || yaw>30);
        if (!look && (yaw>35 || p.X<-.65f && !_waking || !gate && p.Z< -1.3f)) return;
        string track = look ? "desk" : gate ? "gate" : "bed";
        float Progress(Vector3 at)
        {
            if (look)
                return Mathf.Clamp((2-new Vector2(at.X-1.88f,at.Z+1.2f).Length())*16,1,20);
            if (gate)
                return Mathf.Clamp(38-10.6f*at.Z-6f*at.X,19,64);
            if (_waking) return 45 * Mathf.SmoothStep(0,1,_rise);
            return Mathf.Clamp(45+10*at.X+7*(1.48f-at.Z),44,64);
        }
        float position = Progress(p);
        float future = _waking ? 54 : Progress(p+v*2.2f);
        if (!_ward.Update(_warp,track,position,future,reach<3.25f))
        {
            if (_ward.Track != track) return;
        }
        WardTrack = track;
        _status.Text = "";
        _warp.SetShaderParameter("ward_mode",look ? 2 : gate ? 3 : 1);
        _warp.SetShaderParameter("ward_pose", new Vector4(p.X,p.Z,yaw,pitch));
        _warp.SetShaderParameter("ward_index",position);
    }

    // 两台相机使用同一份场景状态，保持模型输入与交互位置一致。
    void BindObjects(ShaderMaterial mat)
    {
        bool cabin = _levels.Current.Id == "K19-002";
        mat.SetShaderParameter("inside", cabin);
        if (cabin)
        {
            var exit = _levels.GetNode<Node3D>("RuntimeRoot/RestCabin/Exit");
            mat.SetShaderParameter("exit_origin", exit.GlobalPosition);
            return;
        }
        var room = _levels.GetNode("RuntimeRoot/Hospital");
        var leaf = (Node3D)room.GetNode("Exit").FindChild("Leaf",true,false);
        mat.SetShaderParameter("leaf_inverse", leaf.GlobalTransform.AffineInverse());
        mat.SetShaderParameter("changed", leaf.HasNode("Wheel"));
        foreach (var (name,node) in new[] { ("paper_inverse","Document"), ("photo_inverse","OldPhoto") })
            mat.SetShaderParameter(name, room.GetNode<Node3D>("SpawnPoints/Desk/"+node).GlobalTransform.AffineInverse());
        mat.SetShaderParameter("collected", _story.HasItem("hospital.medical_notice"));
        mat.SetShaderParameter("photo_taken", _story.HasItem("hospital.old_photo"));
    }

    Sample ReadCamera()
    {
        string keys = "";
        if (Input.IsActionPressed("move_forward")) keys += "W";
        if (Input.IsActionPressed("move_back")) keys += "S";
        if (Input.IsActionPressed("move_left")) keys += "A";
        if (Input.IsActionPressed("move_right")) keys += "D";
        return new Sample(Time.GetTicksUsec(), _camera.GlobalTransform, keys);
    }

    static float[] Matrix(Transform3D t)
    {
        var x = t.Basis.X;
        var y = t.Basis.Y;
        var z = t.Basis.Z;
        var p = t.Origin;
        return new[] {
            x.X,y.X,z.X,p.X, x.Y,y.Y,z.Y,p.Y, x.Z,y.Z,z.Z,p.Z, 0,0,0,1
        };
    }

    Request CaptureEvent(string id)
    {
        _samples.Add(ReadCamera());
        var request = Pack(id);
        _events.Enqueue(request);
        return request;
    }

    Request Pack(string id)
    {
        // 每个潜帧使用一次真实采样。首块包含锚点，后续块跨过上一块的末帧。
        int n = _samples.Count;
        var times = new ulong[4];
        var poses = new float[4][];
        var inputs = new string[4];
        for (int i = 0; i < 4; i++)
        {
            var s = _samples[_first ? (n - 1) * i / 3 : (n * (i + 1) - 1) / 4];
            (times[i], poses[i], inputs[i]) = (s.us, Matrix(s.pose), s.keys);
        }
        // 预测只影响取景，不改变角色。碰到墙、停步、转向或剧情事件时沿用实测轨迹。
        var last = _samples[^1];
        var velocity = _player.Velocity;
        velocity.Y = 0;
        if (id == "" && last.keys != "" && _samples[0].keys == last.keys &&
            velocity.LengthSquared() > .04f && !_player.TestMove(_player.GlobalTransform, velocity))
        {
            var target = last.pose;
            target.Origin += velocity * (float)Math.Min(1, _blockSeconds);
            for (int i = 0; i < 4; ++i)
                poses[i] = Matrix(last.pose.InterpolateWith(target, (i+1)/4f));
        }
        _sent = last.pose;
        _samples.Clear();
        _first = false;
        // K19 保持垂直视场角，模型纹理等比居中，不把黑边计入内参。
        float f = Height / (2 * Mathf.Tan(Mathf.DegToRad(_camera.Fov) / 2));
        return new Request(_epoch, ++_seq, _levels.Current.Id, _story.CurrentId, _image, id,
            times, poses, new[] { f, f, Width / 2f, Height / 2f }, inputs);
    }

    async Task<Block> Fetch(Request request)
    {
        var start = Pose(request.poses[0]);
        bool reset = request.@event != "" && request.@event != Door;
        bool drift = start.Origin.DistanceTo(_anchorPose.Origin) > 1.6f ||
            start.Basis.GetRotationQuaternion().AngleTo(_anchorPose.Basis.GetRotationQuaternion()) > Mathf.DegToRad(18);
        if (request.@event!="room.track" && request.room == "K19-001" && (reset || (drift && _openDoor == null)))
        {
            _anchorPose = start;
            BindObjects(_guide);
            _guide.SetShaderParameter("rise", start.Origin.Y < 1.4f ? 0f : 1f);
            _anchorCamera.GlobalTransform = start;
            _capture.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var frame = _capture.GetTexture().GetImage();
            request = request with { anchor = frame.SaveJpgToBuffer(0.95f) };
        }
        try { return await SendBlock(request).ConfigureAwait(false); }
        catch (HttpRequestException e) when (request.aisle >= 0 && e.StatusCode == null)
        {
            // 过道按固定编号寻址，同一块可安全再读。
            await Task.Delay(150).ConfigureAwait(false);
            return await SendBlock(request).ConfigureAwait(false);
        }
    }

    async Task<Block> SendBlock(Request request)
    {
        using var body = new StringContent(JsonSerializer.Serialize(request), Encoding.UTF8, "application/json");
        body.Headers.ContentType.CharSet = null;
        using var message = new HttpRequestMessage(HttpMethod.Post, "block") { Content = body };
        using var response = await _http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        byte[] bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
        int header = BitConverter.ToInt32(bytes);
        var meta = JsonSerializer.Deserialize<Reply>(bytes.AsSpan(4,header));
        if (meta.seq != request.seq || meta.epoch != request.epoch || meta.frames is not (13 or 16)
            || bytes.Length != 4 + header + meta.frames * (FrameSize + (request.aisle >= 0 ? FlowSize : 0)))
            throw new System.IO.InvalidDataException("模型回执或视频长度不匹配");
        return new Block(meta, bytes, 4 + header, request);
    }

    static Transform3D Pose(float[] m) => new(
        new Vector3(m[0],m[4],m[8]), new Vector3(m[1],m[5],m[9]),
        new Vector3(m[2],m[6],m[10]), new Vector3(m[3],m[7],m[11]));

    void Enqueue(Block block)
    {
        var h = block.meta;
        if (!h.cached) { LiveSeq=h.seq; LiveMs=h.ms; Arrival=Time.GetTicksUsec(); }
        if (block.request.@event == "room.track")
        {
            var track = Array.Find(_tracks, t=>t.Epoch==h.epoch);
            if (track.Frames.Count==0)
            {
                Buffer.BlockCopy(block.bytes,block.offset+(h.frames-1)*FrameSize,_pixels,0,FrameSize);
                using var first=Image.CreateFromData(Width,Height,false,Image.Format.Rgb8,_pixels);
                track.Entry=ImageTexture.CreateFromImage(first);
                if (_destination == track) _roomMat.SetShaderParameter("beyond",track.Entry);
            }
            for (int i = h.frames==13 ? 12 : 0; i<h.frames; i++)
                track.Frames.Add(new Frame(block,i,Transform3D.Identity));
            return;
        }
        if (h.epoch == _aisleEpoch)
        {
            int count = h.frames == 13 ? 1 : h.frames;
            for (int i = h.frames - count; i < h.frames; ++i)
            {
                var pos = new Vector3(0,1.65f,EntryZ - _aisle.Count * Step);
                _aisle.Add(new Frame(block, i, new Transform3D(Basis.Identity,pos)));
            }
            GD.Print($"K19 aisle {h.seq} poses={_aisle.Count} receive={h.receiveMs}");
            return;
        }
        if (h.epoch != _epoch) { GD.Print($"K19 drop {h.seq}"); return; }
        ulong now = Time.GetTicksUsec();
        if (!h.cached)
        {
            double interval = _lastArrival == 0 ? (h.receiveMs+h.decodeMs)/1000.0 : (now-_lastArrival)/1000000.0;
            _blockSeconds = Math.Clamp(0.5 * (_blockSeconds + interval), .7, 1.65);
        }
        _lastArrival = now;
        // 每四帧对应一个相机样本。只保存原始块引用，避免复制整段视频。
        var from = _buffer.Count > 0 ? _tail : _source;
        for (int i = 0; i < h.frames; i++)
        {
            int tick = i + 16 - h.frames;
            var to = Pose(block.request.poses[tick / 4]);
            _tail = from.InterpolateWith(to, (tick % 4 + 1) / 4f);
            if (tick % 4 == 3) from = to;
            if (_buffer.Count == Capacity) { _buffer.Dequeue(); Skipped++; }
            _buffer.Enqueue(new Frame(block, i, _tail));
        }
        GD.Print($"K19 buffer {h.seq} frames={Buffered} cached={h.cached} receive={h.receiveMs} decode={h.decodeMs}");
    }

    public override void _Process(double delta)
    {
        ulong now = Time.GetTicksUsec();
        if (_waking)
        {
            UpdateBed(delta);
            if (!_waking)
            {
                // 起身后重新取景，丢弃躺卧阶段的生成历史。
                Reset("bedside");
            }
        }
        try
        {
            if (_image != null) UpdateWard();
            while (_pending.Count > 0 && _pending.Peek().IsCompleted)
                Enqueue(_pending.Dequeue().GetAwaiter().GetResult());
        }
        catch (Exception ex)
        {
            _camera.CullMask = _worldLayers;
            _screen.Hide();
            _player.WalkSpeed = _normalSpeed;
            _player.BufferedMinZ=float.NegativeInfinity;
            _status.Text = "LingBot 连接失败，显示本地场景";
            GD.PushError(ex.ToString());
            Failed = true;
            SetProcess(false);
            return;
        }
        // 全屏机位缓存覆盖时只渲染神经画面。交互、碰撞和独立取景相机保持工作。
        _camera.CullMask = (WardTrack != "" || _inside) && !_compare ? _screen.Layers : _worldLayers;
        if (!_recordB && !_replay && _image != null && WardTrack == "" && !_waking && !_inside && _openDoor == null && now - _lastSample >= 16000)
        {
            if (_first) CaptureEvent("view");
            var sample = ReadCamera();
            if (_samples.Count > 0 || !sample.pose.IsEqualApprox(_sent))
            {
                if (_samples.Count == 240) _samples.RemoveAt(0);
                _samples.Add(sample);
            }
            _lastSample = now;
        }
        float progress = Mathf.Clamp((EntryZ - _camera.GlobalPosition.Z) / Step, 0, AisleBlocks * 16);
        // 预测 6 秒后的纵向位置。停步不继续扩展，后退直接用已走过的轨迹。
        float lead = Mathf.Max(0, -_player.Velocity.Z) * 6f / Step;
        float goal = _recordB ? AisleBlocks*16 : !_inside ? 80 : Math.Max(112, progress + lead);
        if (_aisleEpoch != null && _requestedBlocks <= AisleBlocks &&
            (_requestedBlocks - 1) * 16 < goal && _events.Count == 0)
            RequestAisle();
        // 最多一块在生成、一块在回传。请求按序消费，慢链路不会累积无限历史。
        if (_pending.Count < (_recordB ? 1 : 2) && (_events.Count > 0 ||
            (!_inside && _openDoor == null && _samples.Count >= 12 && now - _lastRequest >= 720000 && Buffered <= 16)))
        {
            var request = _events.Count > 0 ? _events.Dequeue() : Pack("");
            _pending.Enqueue(Fetch(request));
            _lastRequest = now;
        }
        UpdateRooms(delta);
        if (_image == null) return;
        if (_inside && _aisle.Count > 0)
        {
            int index = Math.Min(Mathf.CeilToInt(progress), _aisle.Count - 1);
            var frame = _aisle[index];
            Subframe = Mathf.Max(0, index - progress);
            _warp.SetShaderParameter("subframe", Subframe);
            if (frame.block.meta.seq != ShownSeq || frame.index != ShownFrame) ShowFrame(frame);
        }
        else if (now >= _nextFrame && _buffer.Count > 0)
        {
            // 积压时按原速消化，缺帧风险高时按实测供给放慢，不阻塞物理帧。
            double seconds = Buffered > 16 || _pending.Count == 0 ? .8 : _blockSeconds;
            ulong duration = (ulong)(seconds * 1000000 / 16);
            _nextFrame = (_nextFrame + duration < now ? now : _nextFrame) + duration;
            ShowFrame(_buffer.Dequeue());
            if (WardTrack != "") _status.Text = "";
        }
        var deltaPose = _source.Inverse() * _camera.GlobalTransform;
        _warp.SetShaderParameter("rotation_delta", deltaPose.Basis);
        _warp.SetShaderParameter("translation", deltaPose.Origin);
        _warp.SetShaderParameter("opening", _openDoor != null);
        if (_openDoor != null)
            _warp.SetShaderParameter("leaf_inverse", _openDoor.GetNode<Node3D>("Leaf").GlobalTransform.AffineInverse());
        if (_levels.Current.Id == "K19-001")
        {
            _warp.SetShaderParameter("collected", _story.HasItem("hospital.medical_notice"));
            _warp.SetShaderParameter("photo_taken", _story.HasItem("hospital.old_photo"));
        }
    }

    void ShowFrame(Frame frame)
    {
        var block = frame.block;
        _source = frame.pose;
        Buffer.BlockCopy(block.bytes, block.offset + frame.index*FrameSize, _pixels, 0, FrameSize);
        using var image = Image.CreateFromData(Width,Height,false,Image.Format.Rgb8,_pixels);
        if (_texture == null)
        {
            _texture = ImageTexture.CreateFromImage(image);
            _warp.SetShaderParameter("model_frame", _texture);
        }
        else _texture.Update(image);
        _screen.Visible = !_compare;
        // 起身前的模型帧包含手和被褥，不能再投到床边的地板上。
        _warp.SetShaderParameter("ready", _inside || frame.pose.Origin.Y > 1.55f);
        ChunkMs = block.meta.ms;
        ReceiveMs = block.meta.receiveMs;
        ShownSeq = block.meta.seq;
        ShownFrame = frame.index;
        string source = block.meta.cached ? "预热" : $"生成 {block.meta.ms} ms";
        if (_inside)
        {
            Prefetched = block.meta.cached;
            int offset = block.offset + block.meta.frames * FrameSize + frame.index * FlowSize;
            Buffer.BlockCopy(block.bytes, offset, _motion, 0, FlowSize);
            using var field = Image.CreateFromData(Width/2,Height/2,false,Image.Format.Rg8,_motion);
            if (_flow == null)
            {
                _flow = ImageTexture.CreateFromImage(field);
                _warp.SetShaderParameter("backward_flow", _flow);
            }
            else _flow.Update(field);
            _status.Text = (_replay ? "缓存  " : "") + $"LingBot   过道  {EntryZ - _source.Origin.Z:F2} m";
            return;
        }
        _status.Text = $"LingBot   #{ShownSeq}    {source}    缓冲 {Buffered}/{Capacity}";
    }

    public override void _Input(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode == Key.F2) { _compare = !_compare; _raw = false; }
        else if (key.Keycode == Key.F3) { _raw = !_raw; _compare = false; }
        else return;
        _warp.SetShaderParameter("raw_frame", _raw);
        _screen.Visible = !_compare && _image != null && !Failed;
    }

    public override void _ExitTree() => _http.Dispose();
}
