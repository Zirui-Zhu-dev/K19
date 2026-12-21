using Godot;

/// <summary>
/// 处理第一人称视角、行走和碰撞。阅读时或鼠标释放后暂停移动输入和视角控制。
/// </summary>
public partial class FirstPersonPlayer : CharacterBody3D
{
	[Export(PropertyHint.Range, "0.5,8,0.1")]
	public float WalkSpeed { get; set; } = 3.2f;

	[Export(PropertyHint.Range, "0.01,0.5,0.01")]
	public float DegreesPerPixel { get; set; } = 0.12f;

	private Camera3D _camera = null!;
	private bool _walkingEnabled;
	internal float BufferedMinZ = float.NegativeInfinity;
	public bool ScriptedInput { get; set; }
	public bool Reading { get; set; }
	internal bool WatchingCard { get; set; }
	public bool GameplayInputEnabled => _walkingEnabled && !Reading && !WatchingCard;

	public override void _Ready()
	{
		_camera = GetNode<Camera3D>("Camera3D");
		// 自动走查只读进程内的动作，整个生命周期都不更改系统鼠标状态。
		if (ScriptedInput || DisplayServer.GetName() == "headless")
		{
			ScriptedInput = true;
			_walkingEnabled = true;
			SetProcessUnhandledInput(false);
			return;
		}
		GetWindow().FocusExited += ReleaseMouse;
		CaptureMouse();
	}

	public override void _ExitTree()
	{
		if (ScriptedInput) return;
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
		else if (GameplayInputEnabled && e is InputEventMouseMotion motion)
			Turn(motion.ScreenRelative * DegreesPerPixel);
	}

	public void Turn(Vector2 degrees)
	{
		// 水平转向只影响角色，俯仰只影响相机。
		RotateY(-Mathf.DegToRad(degrees.X));
		float limit = Mathf.DegToRad(85f);
		float pitch = Mathf.Clamp(_camera.Rotation.X - Mathf.DegToRad(degrees.Y), -limit, limit);
		_camera.Rotation = new Vector3(pitch, 0, 0);
	}

	public override void _PhysicsProcess(double delta)
	{
		Vector2 move = GameplayInputEnabled
			? Input.GetVector("move_left", "move_right", "move_forward", "move_back")
			: Vector2.Zero;
		Vector3 velocity = GlobalBasis * new Vector3(move.X, 0, move.Y) * WalkSpeed;
		// 只约束向未到达的画面前进，停步、横移和后退不受网络影响。
		if (velocity.Z < 0)
			velocity.Z = Mathf.Max(velocity.Z, Mathf.Min(0, BufferedMinZ - GlobalPosition.Z) / (float)delta);
		if (!IsOnFloor())
			velocity.Y = Velocity.Y + GetGravity().Y * (float)delta;
		Velocity = velocity;
		MoveAndSlide();
	}
}
