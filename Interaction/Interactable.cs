using Godot;

[Tool, GlobalClass]
public partial class Interactable : Area3D
{
    public enum InteractionMode { Manual, Automatic }

    [Signal] public delegate void InteractedEventHandler();

    [Export] public string Id { get; set; } = "";
    [Export] public InteractionMode Mode { get; set; }
    [Export] public string Prompt { get; set; } = "交互";
    [Export] public bool Enabled { get; set; } = true;
    [Export] public bool OneShot { get; set; } = true;

    private float _radius = 1.25f;
    [Export(PropertyHint.Range, "0.1,10,0.05,or_greater,suffix:m")]
    public float Radius
    {
        get => _radius;
        set
        {
            _radius = Mathf.Max(0.1f, value);
            if (IsNodeReady()) UpdateShape();
        }
    }

    private InteractionController _inside;
    internal bool RoomActive { get; set; } = true;
    public bool Available => RoomActive && Enabled && !string.IsNullOrWhiteSpace(Id) &&
        IsInsideTree() && !IsQueuedForDeletion();

    public override void _Ready()
    {
        UpdateShape();
        if (Engine.IsEditorHint()) return;
        BodyEntered += Enter;
        BodyExited += Leave;
    }

    private void UpdateShape()
    {
        // Each instance owns its sphere, including in the editor.
        GetNode<CollisionShape3D>("Range").Shape = new SphereShape3D { Radius = Radius };
    }

    private void Enter(Node3D body)
    {
        if (body is not FirstPersonPlayer) return;
        _inside = body.GetNodeOrNull<InteractionController>("InteractionController");
        _inside?.Register(this);
    }

    private void Leave(Node3D body)
    {
        if (body is FirstPersonPlayer) Unregister();
    }

    public override void _ExitTree() => Unregister();

    private void Unregister()
    {
        if (IsInstanceValid(_inside)) _inside.Unregister(this);
        _inside = null;
    }

    internal void Activate()
    {
        if (OneShot) Enabled = false;
        EmitSignal(SignalName.Interacted);
    }
}
