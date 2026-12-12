using Godot;

public partial class FirstPersonPlayer : CharacterBody3D
{
    [Export(PropertyHint.Range, "0.5,8,0.1")]
    public float WalkSpeed { get; set; } = 3.2f;

    [Export(PropertyHint.Range, "0.01,0.5,0.01")]
    public float DegreesPerPixel { get; set; } = 0.12f;

    private Camera3D _camera = null!;
    private bool _walkingEnabled;

    public override void _Ready()
    {
        _camera = GetNode<Camera3D>("Camera3D");
        GetWindow().FocusExited += ReleaseMouse;
        CaptureMouse();
    }

    public override void _ExitTree()
    {
        GetWindow().FocusExited -= ReleaseMouse;
        ReleaseMouse();
    }

    private void CaptureMouse()
    {
        Input.MouseMode = Input.MouseModeEnum.Captured;
        _walkingEnabled = true;
    }

    private void ReleaseMouse()
    {
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _walkingEnabled = false;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Keycode: Key.Escape, Pressed: true })
            ReleaseMouse();
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            CaptureMouse();
        else if (_walkingEnabled && e is InputEventMouseMotion motion)
        {
            Vector2 look = motion.ScreenRelative * Mathf.DegToRad(DegreesPerPixel);
            RotateY(-look.X);
            float limit = Mathf.DegToRad(85f);
            float pitch = Mathf.Clamp(_camera.Rotation.X - look.Y, -limit, limit);
            _camera.Rotation = new Vector3(pitch, 0, 0);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        Vector2 move = _walkingEnabled
            ? Input.GetVector("move_left", "move_right", "move_forward", "move_back")
            : Vector2.Zero;
        Vector3 velocity = GlobalBasis * new Vector3(move.X, 0, move.Y) * WalkSpeed;
        if (!IsOnFloor())
            velocity.Y = Velocity.Y + GetGravity().Y * (float)delta;
        Velocity = velocity;
        MoveAndSlide();
    }
}
