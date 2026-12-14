using Godot;
using Godot.Collections;
using System;

[Tool]
public partial class LevelManager : Node3D
{
    [Export] public Array<LevelDefinition> Levels { get; set; } = new();
    [Export] public int StartIndex { get; set; }
    [Export] public int PreviewIndex { get; set; }
    [ExportToolButton("Refresh preview")] public Callable Refresh => Callable.From(RefreshPreview);

    [Signal] public delegate void LevelChangedEventHandler(string id);
    public int CurrentIndex { get; private set; } = -1;
    public LevelDefinition Current => At(CurrentIndex);
    private Node3D _room;
    private double _elapsed;
    private int? _previewKey;
    private string _warning = "";

    private LevelDefinition At(int index) => index >= 0 && index < Levels.Count ? Levels[index] : null;

    public override void _Ready()
    {
        SetProcess(Engine.IsEditorHint());
        if (Engine.IsEditorHint())
            RefreshPreview();
        else
            LoadIndex(StartIndex);
    }

    public override void _Process(double delta)
    {
        if (!Engine.IsEditorHint()) return;
        _elapsed += delta;
        if (_elapsed < 0.2) return;
        _elapsed = 0;
        if (_previewKey != PreviewKey()) RefreshPreview();
    }

    private int PreviewKey()
    {
        var hash = new HashCode();
        hash.Add(PreviewIndex);
        hash.Add(At(PreviewIndex)?.GeometryKey());
        foreach (var entry in Levels) hash.Add(entry?.Id);
        return hash.ToHashCode();
    }

    private void RefreshPreview()
    {
        if (!Engine.IsEditorHint() || !IsInsideTree()) return;
        _previewKey = PreviewKey();
        LoadIndex(PreviewIndex);
        UpdateConfigurationWarnings();
    }

    public override string[] _GetConfigurationWarnings() =>
        string.IsNullOrEmpty(_warning) ? System.Array.Empty<string>() : new[] { _warning };

    public bool LoadLevel(string id)
    {
        for (int i = 0; i < Levels.Count; i++)
            if (Levels[i]?.Id == id) return LoadIndex(i);
        return Fail($"Unknown level: {id}");
    }

    private bool Fail(string message)
    {
        _warning = message;
        if (!Engine.IsEditorHint()) GD.PushError(message);
        return false;
    }

    private static Node3D Instantiate3D(PackedScene scene)
    {
        if (scene == null || !scene.CanInstantiate()) return null;
        var node = scene.Instantiate();
        if (node is Node3D spatial) return spatial;
        node?.Free();
        return null;
    }

    public bool LoadIndex(int index)
    {
        var level = At(index);
        if (level == null || string.IsNullOrWhiteSpace(level.Id))
            return Fail($"Missing level or Id at index {index}.");
        for (int i = 0; i < Levels.Count; i++)
            if (i != index && Levels[i]?.Id == level.Id) return Fail($"Duplicate Id: {level.Id}");

        // Prepare the entire candidate off-tree. Invalid content leaves the current room intact.
        var next = Instantiate3D(level.LevelScene);
        if (next == null) return Fail($"{level.Id}: expected a Node3D level scene.");
        bool Reject(string reason)
        {
            next.Free();
            return Fail($"{level.Id}: {reason}");
        }

        var entrance = next.GetNodeOrNull<Marker3D>("Entrance");
        var anchors = next.GetNodeOrNull<Node3D>("SpawnPoints");
        if (entrance == null || next.GetNodeOrNull<Marker3D>("Exit") == null || anchors == null)
            return Reject("Expected Entrance, Exit and SpawnPoints.");
        for (int i = 0; i < level.Spawns.Count; i++)
        {
            var spawn = level.Spawns[i];
            string name = spawn?.Anchor;
            if (string.IsNullOrWhiteSpace(name) || name.Contains('/') ||
                anchors.GetNodeOrNull<Marker3D>(name) is not { } anchor)
                return Reject($"Spawns[{i}]: missing anchor '{name}'.");
            var prop = Instantiate3D(spawn.Prefab);
            if (prop == null) return Reject($"Spawns[{i}]: expected a Node3D prefab.");
            prop.Position = spawn.Offset;
            prop.RotateY(Mathf.DegToRad(spawn.YawDegrees));
            anchor.AddChild(prop, true);
        }

        if (level.Emergency)
        {
            foreach (var child in next.FindChildren("*", "OmniLight3D", true, false))
                if (child is OmniLight3D light && light.IsInGroup("cabin_lights"))
                    light.LightColor = new Color("ff5035");
        }

        if (IsInstanceValid(_room))
        {
            RemoveChild(_room);
            _room.QueueFree();
        }
        _room = next;
        CurrentIndex = index;
        _warning = "";
        // No Owner assignment: the preview never gets serialized into Main.tscn.
        AddChild(next);
        if (!Engine.IsEditorHint())
        {
            var player = GetNode<CharacterBody3D>("../Player");
            player.GlobalTransform = entrance.GlobalTransform.Orthonormalized();
            player.Velocity = Vector3.Zero;
            player.GetNode<Camera3D>("Camera3D").Rotation = Vector3.Zero;
            player.ResetPhysicsInterpolation();
            EmitSignal(SignalName.LevelChanged, level.Id);
        }
        return true;
    }
}
