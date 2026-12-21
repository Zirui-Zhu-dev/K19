using Godot;
using System;
using System.Collections.Generic;


public partial class NeuralView
{
    // 每个房间有自己的世界原点。前进距离只控制取样，剧情仍由碰撞、道具和按键决定。
    sealed class Track(string image, int count, float startZ, float travel, float yaw = 0)
    {
        public readonly string Image = image, Epoch = Guid.NewGuid().ToString("N");
        public readonly float StartZ = startZ, Travel = travel, Yaw = yaw;
        public readonly int Count = count;
        public readonly List<Frame> Frames = new();
        public int Sent;
        public Texture2D Entry;
    }

    readonly Track[] _tracks = {
        new("K19-003_01.png",8,-13.06f, 8.1f),
        new("K19-004_01.jpeg",6,-22.06f, 5.6f),
        new("K19-005_02.jpeg",4,-9.97f, 0),
        new("K19-007_01.png",4,-4.44f,-3.65f,180),
        new("K19-009_01.jpeg",2,4.33f,0),
        new("K19-008_01.jpeg",2,0,0f),
        new("K19-008_02.jpeg",2,0,0f),
        new("K19-008_03.jpeg",2,0,0f),
        new("K19-008_04.png",4,0,1.5f),
        new("K19-011_02.png",3,0,0f),
        new("K19-012_02.jpeg",4,0,2.4f),
        new("K19-014-D.jpeg",3,0,0f),
        new("K19-013_01.jpeg",4,0,2.7f),
        new("K19-013_02.jpeg",3,0,0f),
        new("K19-015_02.jpeg",3,0,0f),
        new("K19-015_01.jpeg",3,0,1.3f),
        new("K19-016_01.jpeg",5,0,2.3f),
        new("K19-017_01.png",4,0,2.1f),
        new("K19-018_01.jpeg",3,0,0f),
        new("K19-021_01.jpeg",3,0,0f)
    };
    readonly ColorRect _panel = new() { Visible=false, MouseFilter=Control.MouseFilterEnum.Ignore };
    readonly ShaderMaterial _roomMat = new();
    int _lastRoom = -1, _lastIndex = -1;
    bool _warmPanel=true;
    double _roomTime, _nodeTime;
    float _nod;
    // 只有 B 线录制已知路线。普通试玩保持按交互与可达区域预取。
    readonly bool _recordB=OS.GetEnvironment("K19_ONLINE_B")=="1";
    static readonly int[] RouteB={0,1,2,5,6,7,8,9,12,13,14,15,16,17,18,19};
    bool _aisleReady;
    public float WalkZ {get;private set;}
    public float SampleZ {get;private set;}
    public float DoorAngle => _hinge?.RotationDegrees.Y ?? 0;
    public float DoorZ => _hatch == null ? 0 : _hatch.ToLocal(_camera.GlobalPosition).Z;
    public float ViewPitch => _camera.RotationDegrees.X;
    string _visualNode;
    float _entryZ;
    InteractionController _controller;
    SwingDoor _hatch;
    Node3D _hinge;
    Track _destination;
    public int TrackSize {get;private set;}
    public bool RoomVisible => _panel.Visible;
    public int LiveMs {get;private set;}
    public int LiveSeq {get;private set;}
    public ulong Arrival {get;private set;}
    void SetupRooms()
    {
        _roomMat.Shader = GD.Load<Shader>("res://Scenes/RoomView.gdshader");
        _controller=_player.GetNode<InteractionController>("InteractionController");
        _roomMat.SetShaderParameter("wood",GD.Load<Texture2D>("res://img/K19-015_01.jpeg"));
        _panel.Material = _roomMat;
        AddChild(_panel);
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        foreach (var t in _tracks) t.Entry=GD.Load<Texture2D>("res://img/"+t.Image);
        _roomMat.SetShaderParameter("steel",GD.Load<Texture2D>("res://img/K19-002_01.jpeg"));
        _roomMat.SetShaderParameter("controls",_tracks[0].Entry);
        _roomMat.SetShaderParameter("reactor",GD.Load<Texture2D>("res://img/K19-006_01.jpeg"));
        using var empty=Image.LoadFromFile("res://LingBot/empty.png");
        _roomMat.SetShaderParameter("empty_cabin",ImageTexture.CreateFromImage(empty));
        _roomMat.SetShaderParameter("apparition",_tracks[14].Entry);
        using var pipes=Image.LoadFromFile("res://LingBot/turn5.png");
        using var cabinet=Image.LoadFromFile("res://LingBot/turn9.png");
        _roomMat.SetShaderParameter("pipes",ImageTexture.CreateFromImage(pipes));
        _roomMat.SetShaderParameter("cabinet",ImageTexture.CreateFromImage(cabinet));
        _roomMat.SetShaderParameter("beyond",_tracks[0].Entry);
    }

    // 取关卡中实际的出口和运动门板。事故切换会重建三维节点，必须重新绑定。
    void BindPassage(string id)
    {
        int next = id switch { "K19-002"=>0, "K19-003"=>1, "K19-005-Reactor"=>3,
            "K19-010"=>12, "K19-012"=>11, "K19-013"=>14, "K19-015"=>16, "K19-016"=>17, _=>-1 };
        _hatch=null;
        _destination=null;
        if (next<0) return;
        _hatch=_levels.DoorFrom(next==3 ? "K19-006-Command" : id);
        _hinge=_hatch.GetNode<Node3D>("Leaf");
        _destination=_tracks[next];
        _roomMat.SetShaderParameter("beyond",_destination.Entry);
    }

    void PredictRoom(int i)
    {
        var t = _tracks[i];
        if (t.Sent == t.Count || _pending.Count != 0 || _events.Count != 0) return;
        int b = t.Sent++;
        var poses = new float[4][];
        for (int k=0; k<4; k++)
        {
            float distance = t.Travel * Math.Max(0,4*b+k-3) / (4*(t.Count-1));
            poses[k] = Matrix(new Transform3D(new Basis(Vector3.Up,Mathf.DegToRad(t.Yaw)),new Vector3(0,1.65f,t.StartZ-distance)));
        }
        float f = Height / (2 * Mathf.Tan(Mathf.DegToRad(37.5f)));
        var q = new Request(t.Epoch,++_seq,_levels.Current.Id,_story.CurrentId,t.Image,
            "room.track",Array.Empty<ulong>(),poses,new[]{f,f,288f,160f},Array.Empty<string>(),aisle:b);
        _pending.Enqueue(Fetch(q));
    }

    void UpdateRooms(double delta)
    {
        if (_visualNode != _story.CurrentId)
        {
            _visualNode=_story.CurrentId;
            _nodeTime=0;
        }
        _nodeTime+=delta;
        // 同一关卡允许多个剧情镜头。跨门前仍由原房间的铰链控制遮挡。
        int room = _visualNode switch {
            "K19-008"=>_nodeTime<1.8 ? 5 : _nodeTime<3.55 ? 6 : 7,
            "K19-010"=>8, "K19-011"=>9, "K19-012"=>10,
            "K19-013"=>_story.HasFlag("blue_fire") ? 13 : 12,
            "K19-014"=>11, "K19-015"=>_nodeTime<5 ? 14 : 15,
            "K19-016"=>16, "K19-017"=>17,
            "K19-018" or "K19-019" or "K19-020" or "K19-022"=>18,
            "K19-021"=>19,
            _=>_levels.Current.Id switch {
            "K19-003"=>0, "K19-004"=>1, "K19-005-Reactor"=>2,
            "K19-006-Command"=>3, "K19-009"=>4, _=>-1 }
        };
        if (_recordB)
        {
            if (_aisle.Count==161) _aisleReady=true;
            if (_aisleReady)
                foreach (var i in RouteB)
                    if (_tracks[i].Sent<_tracks[i].Count) { PredictRoom(i); break; }
        }
        else if (_inside && _aisle.Count==161) PredictRoom(0);
        if (room!=_lastRoom)
        {
            _lastRoom=room;
            if (room>=5) _roomMat.SetShaderParameter("detail",GD.Load<Texture2D>("res://img/"+_tracks[room].Image));
            _entryZ=_camera.GlobalPosition.Z;
            _roomTime=0;
            _lastIndex=-1;
        }
        _roomTime+=delta;
        if (!_recordB && room>=0)
        {
            int target=room;
            // 006 在选择之前预取电台和抢修，010 预取直面、后退两侧。
            int last=room switch { 2=>7, 3 or 4=>4, 8=>10, 9=>13, 10 or 11=>11,
                _=>Math.Min(room+2,_tracks.Length-1) };
            while (target<=last && _tracks[target].Sent==_tracks[target].Count) target++;
            if (target<=last) PredictRoom(target);
        }
        // 扶人或查看手掌时短暂低头，再抬眼对准出口，叠加玩家输入，不强制重置朝向。
        float nod=0;
        if (room is 9 or 13)
        {
            float u=Mathf.Clamp((float)_roomTime/(room==9 ? 3.85f : 2.95f),0,1);
            nod=-Mathf.DegToRad(8)*Mathf.Sin(Mathf.Pi*u);
        }
        if (_nod!=nod)
        {
            _camera.RotateX(nod-_nod);
            _nod=nod;
        }
        var pos=_camera.GlobalPosition;
        WalkZ=_entryZ-pos.Z;
        SampleZ=0;
        _player.BufferedMinZ=float.NegativeInfinity;
        var eye=_hatch==null ? Vector3.Zero : _hatch.ToLocal(pos);
        // 第一次进病房时透明绘制一帧，提前建立渲染管线，避免在舱门前首次编译。
        if (_warmPanel)
        {
            _warmPanel=false;
            _roomMat.SetShaderParameter("room_id",-2);
            _panel.Visible=true;
            return;
        }
        bool atExit=_inside && eye.Z<1.86f;
        _panel.Visible=(room>=0 || atExit) && !_compare && !_raw;
        if (!_panel.Visible) return;
        // 仅在带透明边缘的过渡带保留原过道层。手、文件和字幕由更高层绘制。
        if (!atExit || eye.Z<1.14f) _camera.CullMask=0;
        _roomMat.SetShaderParameter("room_id",room);
        _roomMat.SetShaderParameter("eye",eye);
        _roomMat.SetShaderParameter("cam",_camera.GlobalBasis);
        float half=Mathf.Tan(Mathf.DegToRad(_camera.Fov)*.5f);
        _roomMat.SetShaderParameter("lens",new Vector2(half*GetViewport().GetVisibleRect().Size.Aspect(),half));
        if (_hatch!=null)
        {
            _roomMat.SetShaderParameter("swing",_hinge.Rotation.Y);
            _roomMat.SetShaderParameter("hinge",_hinge.Position);
        }
        if (room<0) return;
        var t=_tracks[room];
        float yaw=Mathf.Wrap(-_player.RotationDegrees.Y-t.Yaw,-180,180);
        float pitch=-_camera.RotationDegrees.X;
        if (room>=5)
        {
            // 只使用与 E 键完全相同的目标判定，不能靠视角或时间替玩家选择。
            int button=room==18 ? _controller.Nearest()?.Id switch {
                "bridge.green"=>-1, "bridge.red"=>1, _=>0 } : 0;
            _roomMat.SetShaderParameter("button",button);
            _roomMat.SetShaderParameter("elapsed",(float)_roomTime);
            _roomMat.SetShaderParameter("offset_x",pos.X);
        }
        TrackSize=t.Frames.Count;
        if (room is 8 or 12 or 17 && TrackSize < 1+(t.Count-1)*16)
            _player.BufferedMinZ=_entryZ-WorldSpan(room,t)*Math.Max(0,TrackSize-1)/((t.Count-1)*16);
        // 机位未到时保留参考图，避免把当前视野切回白盒。
        if (TrackSize==0)
        {
            _roomMat.SetShaderParameter("picture",t.Entry);
            _roomMat.SetShaderParameter("fraction",0f);
        }
        else PresentRoom(t,pos);
        _roomMat.SetShaderParameter("residual",WalkZ-SampleZ);
        _roomMat.SetShaderParameter("look",new Vector2((room==3 ? -yaw : yaw)/80,pitch/50));
    }

    static float WorldSpan(int room, Track t) => room switch
    {
        8=>5.4f, 10=>5f, 12=>4.7f, 15=>4f, 16=>9f, _=>t.Travel
    };

    void PresentRoom(Track t,Vector3 pos)
    {
        float s=t.Travel==0 ? (float)_roomTime*9f :
            (t.StartZ-pos.Z)/t.Travel * (t.Count-1)*16;
        if (_lastRoom>=5 && t.Travel>0)
        {
            // 模型只推进标定路程，按关卡内到交互点的实际距离取帧，停下或倒退时跟随玩家。
            float progress=Mathf.Clamp(WalkZ/WorldSpan(_lastRoom,t),0,1);
            s=progress*(t.Count-1)*16;
            SampleZ=Mathf.Min(s,TrackSize-1)*t.Travel/((t.Count-1)*16);
        }
        int j=Mathf.Clamp(Mathf.CeilToInt(s),0,TrackSize-1);
        var frame=t.Frames[j];
        if (j!=_lastIndex)
        {
            _lastIndex=j;
            var b=frame.block;
            Buffer.BlockCopy(b.bytes,b.offset+frame.index*FrameSize,_pixels,0,FrameSize);
            Buffer.BlockCopy(b.bytes,b.offset+b.meta.frames*FrameSize+frame.index*FlowSize,_motion,0,FlowSize);
            using var color=Image.CreateFromData(Width,Height,false,Image.Format.Rgb8,_pixels);
            using var flow=Image.CreateFromData(288,160,false,Image.Format.Rg8,_motion);
            if (_texture == null) _texture = ImageTexture.CreateFromImage(color);
            else _texture.Update(color);
            if (_flow == null) _flow = ImageTexture.CreateFromImage(flow);
            else _flow.Update(flow);
            _roomMat.SetShaderParameter("picture",_texture);
            _roomMat.SetShaderParameter("motion",_flow);
            ChunkMs=b.meta.ms;
            ReceiveMs=b.meta.receiveMs;
            ShownSeq=b.meta.seq;
            ShownFrame=frame.index;
        }
        _roomMat.SetShaderParameter("fraction",Mathf.Clamp(j-s,0,1));
    }
}
