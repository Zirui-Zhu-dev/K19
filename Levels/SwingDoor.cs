using Godot;

/// <summary>
/// 控制舱门方向、处理门扇避让、跨门后的临时阻挡和自动关门。
/// </summary>
public partial class SwingDoor : Node3D
{
    [Export(PropertyHint.Range, "0.25,2,0.05")] public float Duration { get; set; } = 0.85f;

    private AnimatableBody3D _leaf;
    private CharacterBody3D _player;
    private float _width, _margin, _playerRadius;
    private float _elapsed;
    private float _side = 1;
    private bool _closing, _opensAway;
    private const float OpenAngle = -Mathf.Pi / 2;
    private StaticBody3D _stop;
    public bool Locked { get; private set; }
    public bool HasStarted { get; private set; }
    public bool IsOpen { get; private set; }

    public override void _Ready()
    {
        _leaf = GetNode<AnimatableBody3D>("Leaf");
        GetNode<Interactable>("Interactable").Interacted += Open;
        SetPhysicsProcess(false);
    }

    public void ConnectRooms(CharacterBody3D player, string id)
    {
        _player = player;
        // 单向回忆段的门向下一舱开，避免手轮扫向镜头或把玩家推回去。
        _opensAway = id is "door.K19-010.K19-013" or "door.K19-013.K19-015"
            or "door.K19-015.K19-016" or "door.K19-016.K19-017" or "door.K19-012.K19-014";
        var box = (BoxShape3D)_leaf.GetNode<CollisionShape3D>("CollisionShape3D").Shape;
        _width = box.Size.X;
        _playerRadius = ((CapsuleShape3D)player.GetNode<CollisionShape3D>("CollisionShape3D").Shape).Radius;
        _margin = _playerRadius + box.Size.Z / 2 + 0.02f;
        var trigger = GetNode<Interactable>("Interactable");
        trigger.Id = id;
        // 生活舱出口需走到手轮前。球形交互区还会叠加玩家胶囊的 0.32 米半径。
        if (id == "door.K19-002.K19-003") trigger.Radius = 0.60f;
        trigger.Enabled = true;
    }

    public void SetLocked(bool locked)
    {
        Locked = locked;
        GetNode<Interactable>("Interactable").Enabled = !locked && !HasStarted;
    }

    public void ClosePassage()
    {
        SetLocked(true);
        _closing = true;
        SetPhysicsProcess(true);
    }

    public void SealBehindPlayer()
    {
        ClosePassage();
        // 跨门时胶囊体还横跨门槛，先在玩家身后放一块临时挡板，防止立即退回。
        _stop = new StaticBody3D { Position = new Vector3(0, 1.1f, _playerRadius - 0.02f) };
        _stop.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(_width, 2.2f, 0.04f) } });
        AddChild(_stop);
    }

    private void Open()
    {
        // 从门背面开门时，旋转方向和避让方向同时反转。
        _side = ToLocal(_player.GlobalPosition).Z < 0 ? -1 : 1;
        HasStarted = true;
        SetPhysicsProcess(true);
    }

    // 用门扇宽度加安全余量估算扫过的圆弧。玩家还在弧内时先推开玩家，再继续转门。
    private bool MakeRoom(float dt)
    {
        var local = ToLocal(_player.GlobalPosition);
        float x = local.X - _leaf.Position.X;
        if (x < -_margin || x > _width * Mathf.Cos(_leaf.Rotation.Y) + _margin) return true;

        float radius = _width + _margin;
        // 以铰链为圆心，按玩家的横向位置 x 求出沿门法线还需退让的距离。
        float gap = Mathf.Sqrt(Mathf.Max(0, radius * radius - x * x)) - local.Z * _side;
        if (gap <= 0) return true;

        Vector3 away = GlobalBasis.Z.Normalized() * _side;
        float step = (3.2f + Mathf.Max(0, -_player.Velocity.Dot(away))) * dt;
        _player.MoveAndCollide(away * Mathf.Min(step, gap));
        return gap <= step;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_closing && !_opensAway && !MakeRoom((float)delta)) return;
        if (_stop != null && _stop.Position.Z > 0)
        {
            // 等玩家完全离开门扇厚度范围，再把挡板移到门槛内侧并开始关门。
            if (ToLocal(_player.GlobalPosition).Z > -_margin - (_opensAway ? _width : 0.04f)) return;
            _stop.Position = new Vector3(0, 1.1f, -0.05f);
        }

        float target = _closing ? 0 : Duration;
        _elapsed = Mathf.MoveToward(_elapsed, target, (float)delta);
        float yaw = (_opensAway ? -_side : _side) * OpenAngle * Mathf.SmoothStep(0, 1, _elapsed / Duration);
        _leaf.Rotation = new Vector3(0, yaw, 0);
        IsOpen = _elapsed == Duration;
        if (_elapsed != target) return;

        SetPhysicsProcess(false);
        if (_stop != null)
        {
            _stop.QueueFree();
            _stop = null;
        }
    }
}
