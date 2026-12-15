using Godot;

public partial class SwingDoor : Node3D
{
    [Export(PropertyHint.Range, "0.25,2,0.05")] public float Duration { get; set; } = 0.85f;

    private AnimatableBody3D _leaf;
    private CharacterBody3D _player;
    private float _width, _margin, _playerRadius;
    private float _elapsed;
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
        var box = (BoxShape3D)_leaf.GetNode<CollisionShape3D>("CollisionShape3D").Shape;
        _width = box.Size.X;
        _playerRadius = ((CapsuleShape3D)player.GetNode<CollisionShape3D>("CollisionShape3D").Shape).Radius;
        _margin = _playerRadius + box.Size.Z / 2 + 0.02f;
        var trigger = GetNode<Interactable>("Interactable");
        trigger.Id = id;
        trigger.Enabled = true;
    }

    public void SetLocked(bool locked)
    {
        Locked = locked;
        GetNode<Interactable>("Interactable").Enabled = !locked && !HasStarted;
    }

    public void SealBehindPlayer()
    {
        SetLocked(true);
        // Block reversal immediately while the capsule is still straddling the threshold.
        _stop = new StaticBody3D { Position = new Vector3(0, 1.1f, _playerRadius - 0.02f) };
        _stop.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(_width, 2.2f, 0.04f) } });
        AddChild(_stop);
        SetPhysicsProcess(true);
    }

    private void Open()
    {
        HasStarted = true;
        SetPhysicsProcess(true);
    }

    // Keep the capsule clear of the remaining swing arc, even with forward input held.
    private bool MakeRoom(float dt)
    {
        var local = ToLocal(_player.GlobalPosition);
        float x = local.X - _leaf.Position.X;
        if (x < -_margin || x > _width * Mathf.Cos(_leaf.Rotation.Y) + _margin) return true;

        float radius = _width + _margin;
        float gap = Mathf.Sqrt(Mathf.Max(0, radius * radius - x * x)) - local.Z;
        if (gap <= 0) return true;

        Vector3 away = GlobalBasis.Z.Normalized();
        float step = (3.2f + Mathf.Max(0, -_player.Velocity.Dot(away))) * dt;
        _player.MoveAndCollide(away * Mathf.Min(step, gap));
        return gap <= step;
    }

    public override void _PhysicsProcess(double delta)
    {
        bool closing = _stop != null;
        if (!closing && !MakeRoom((float)delta)) return;
        if (closing && _stop.Position.Z > 0)
        {
            // Wait for the capsule to clear the door before moving the stop.
            if (ToLocal(_player.GlobalPosition).Z > -_margin - 0.04f) return;
            _stop.Position = new Vector3(0, 1.1f, -0.05f);
        }

        float target = closing ? 0 : Duration;
        _elapsed = Mathf.MoveToward(_elapsed, target, (float)delta);
        float yaw = OpenAngle * Mathf.SmoothStep(0, 1, _elapsed / Duration);
        _leaf.Rotation = new Vector3(0, yaw, 0);
        IsOpen = _elapsed == Duration;
        if (_elapsed != target) return;

        SetPhysicsProcess(false);
        if (closing)
        {
            _stop.QueueFree();
            _stop = null;
        }
    }
}
