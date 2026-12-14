using Godot;

public partial class SwingDoor : Node3D
{
    [Export(PropertyHint.Range, "0.25,2,0.05")] public float Duration { get; set; } = 0.85f;

    private AnimatableBody3D _leaf;
    private CharacterBody3D _player;
    private float _width, _margin;
    private float _elapsed;
    private float _angle;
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
        _margin = ((CapsuleShape3D)player.GetNode<CollisionShape3D>("CollisionShape3D").Shape).Radius
            + box.Size.Z / 2 + 0.02f;
        var trigger = GetNode<Interactable>("Interactable");
        trigger.Id = id;
        trigger.Enabled = true;
    }

    private void Open()
    {
        if (_player == null || _angle != 0) return;
        // The leaf extends along +X from the left jamb. Negative yaw swings toward +Z.
        _angle = ToLocal(_player.GlobalPosition).Z >= 0 ? -Mathf.Pi / 2 : Mathf.Pi / 2;
        SetPhysicsProcess(true);
    }

    // Keep the capsule clear of the remaining swing arc, even with forward input held.
    private bool MakeRoom(float dt)
    {
        var local = ToLocal(_player.GlobalPosition);
        float x = local.X - _leaf.Position.X;
        if (x < -_margin || x > _width * Mathf.Cos(_leaf.Rotation.Y) + _margin) return true;

        float side = _angle < 0 ? 1 : -1;
        float radius = _width + _margin;
        float gap = Mathf.Sqrt(Mathf.Max(0, radius * radius - x * x)) - side * local.Z;
        if (gap <= 0) return true;

        Vector3 away = GlobalBasis.Z.Normalized() * side;
        float step = (3.2f + Mathf.Max(0, -_player.Velocity.Dot(away))) * dt;
        _player.MoveAndCollide(away * Mathf.Min(step, gap));
        return gap <= step;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!MakeRoom((float)delta)) return;
        _elapsed += (float)delta;
        float t = Mathf.Clamp(_elapsed / Duration, 0, 1);
        _leaf.Rotation = new Vector3(0, _angle * Mathf.SmoothStep(0, 1, t), 0);
        if (t < 1) return;
        IsOpen = true;
        SetPhysicsProcess(false);
    }
}
