using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

[Tool]
public partial class LevelManager : Node3D
{
	[Export] public Godot.Collections.Array<LevelDefinition> Levels { get; set; } = new();
	[Export] public int StartIndex { get; set; }

	[ExportGroup("Editor Preview")]
	[Export] public bool EnablePreview { get; set; } = true;
	[Export] public int PreviewIndex { get; set; }
	[ExportToolButton("Refresh preview")] public Callable Refresh => Callable.From(RefreshPreview);
	[ExportToolButton("Clear preview")] public Callable Clear => Callable.From(ClearPreview);

	[Signal] public delegate void LevelChangedEventHandler(string id);
	[Signal] public delegate void LayoutLoadedEventHandler();
	[Signal] public delegate void DoorCrossedEventHandler(string id);

	public LevelDefinition Current { get; private set; }
	public int CurrentIndex => Levels.IndexOf(Current);

	private Dictionary<string, SwingDoor> _doors;
	private Dictionary<LevelDefinition, Node3D> _rooms;
	private FirstPersonPlayer _player;
	private double _elapsed;
	private int? _previewKey;
	private string _warning = "";

	public override void _Ready()
	{
		SetProcess(Engine.IsEditorHint());
		if (Engine.IsEditorHint())
			RefreshPreview();
		else
		{
			ClearChildren(GetNode<Node3D>("PreviewRoot"));
			_player = GetNode<FirstPersonPlayer>("../Player");
			LoadIndex(StartIndex);
		}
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
		if (!EnablePreview) return 0;
		var preview = Levels.ElementAtOrDefault(PreviewIndex);
		return HashCode.Combine(PreviewIndex, preview?.GeometryKey());
	}

	// The scene tree survives C# reloads even when managed references are lost.
	private static void ClearChildren(Node root)
	{
		foreach (var child in root.GetChildren())
		{
			root.RemoveChild(child);
			child.QueueFree();
		}
	}

	private void ClearPreview() => RefreshPreview(true);

	private void RefreshPreview() => RefreshPreview(!EnablePreview);

	private void RefreshPreview(bool clear)
	{
		if (!Engine.IsEditorHint() || !IsInsideTree()) return;
		_previewKey = PreviewKey();
		try
		{
			var root = GetNode<Node3D>("PreviewRoot");
			var room = clear ? null : Levels[PreviewIndex].CreateRoom();
			ClearChildren(root);
			if (room != null) root.AddChild(room, true);
			_warning = "";
		}
		catch (Exception error)
		{
			// An unfinished Inspector edit should leave the last valid preview visible.
			_warning = $"Preview {PreviewIndex}: {error.Message}";
		}
		UpdateConfigurationWarnings();
	}

	public override string[] _GetConfigurationWarnings() =>
		string.IsNullOrEmpty(_warning) ? Array.Empty<string>() : new[] { _warning };

	// Links are independent of the debug menu order. Include earlier rooms on reload.
	private List<LevelDefinition> BuildRoute(LevelDefinition start)
	{
		var byId = Levels.ToDictionary(level => level.Id);
		var previous = Levels.Where(level => !string.IsNullOrEmpty(level.NextLevelId))
							 .ToDictionary(level => level.NextLevelId);
		var first = start;
		while (previous.TryGetValue(first.Id, out var parent))
		{
			if (parent == start) throw new InvalidOperationException($"Level cycle at {start.Id}");
			first = parent;
		}

		var route = new List<LevelDefinition> { first };
		while (!string.IsNullOrEmpty(route[^1].NextLevelId))
			route.Add(byId[route[^1].NextLevelId]);
		return route;
	}

	public void LoadLevel(string id) => Load(Levels.First(level => level.Id == id));

	public void LoadIndex(int index) => Load(Levels[index]);

	private void Load(LevelDefinition start)
	{
		var route = BuildRoute(start);
		var rooms = new Dictionary<LevelDefinition, Node3D>();
		var doors = new Dictionary<string, SwingDoor>();
		try
		{
			// Physics bodies must enter the scene tree in their final positions.
			foreach (var level in route) rooms.Add(level, level.CreateRoom());
			for (int i = 1; i < route.Count; i++)
			{
				var from = route[i - 1];
				doors.Add(from.Id, Align(rooms[from], rooms[route[i]]));
			}
		}
		catch
		{
			foreach (var room in rooms.Values) room.Free();
			throw;
		}

		var runtime = GetNode<Node3D>("RuntimeRoot");
		ClearChildren(runtime);
		_rooms = rooms;
		_doors = doors;
		foreach (var room in rooms.Values) runtime.AddChild(room, true);

		foreach (var from in route.SkipLast(1))
			_doors[from.Id].ConnectRooms(_player, $"door.{from.Id}.{from.NextLevelId}");

		var spawn = _rooms[start].GetNode<Marker3D>("Entrance");
		_player.GlobalTransform = spawn.GlobalTransform.Orthonormalized();
		_player.Velocity = Vector3.Zero;
		_player.GetNode<Camera3D>("Camera3D").Rotation = Vector3.Zero;
		_player.ResetPhysicsInterpolation();
		Current = start;
		EmitSignal(SignalName.LayoutLoaded);
		// Restoring story locks must never reopen the way back.
		foreach (var prior in route.TakeWhile(level => level != start))
			_doors[prior.Id].SetLocked(true);
		ActivateCurrentRoom();
	}

	private static SwingDoor Align(Node3D from, Node3D to)
	{
		var exit = from.GetNode<Marker3D>("Exit");
		var entry = to.GetNode<Marker3D>("EntrySocket");
		entry.GetNodeOrNull<Node3D>("Cap")?.Free();
		to.Transform = from.Transform * exit.Transform * entry.Transform.AffineInverse();
		return exit.FindChildren("*", "Node3D", true, false).OfType<SwingDoor>().Single();
	}

	public void LockDoor(string from, bool locked) => _doors[from].SetLocked(locked);

	public void ChangeDoor(string from, PackedScene scene)
	{
		var old = _doors[from];
		if (old.HasStarted) throw new InvalidOperationException($"Cannot replace a moving or used door in {from}.");

		var door = scene.Instantiate<SwingDoor>();
		var trigger = old.GetNode<Interactable>("Interactable");
		door.Transform = old.Transform;
		door.Name = old.Name;
		var parent = old.GetParent();
		parent.RemoveChild(old);
		parent.AddChild(door);
		door.ConnectRooms(_player, trigger.Id);
		door.SetLocked(old.Locked);
		door.GetNode<Interactable>("Interactable").RoomActive = trigger.RoomActive;
		_doors[from] = door;
		old.QueueFree();
	}

	private void ActivateCurrentRoom()
	{
		foreach (var (definition, room) in _rooms)
			foreach (var area in room.FindChildren("*", "Area3D", true, false).OfType<Interactable>())
				area.RoomActive = definition == Current;
		EmitSignal(SignalName.LevelChanged, Current.Id);
	}

	public override void _PhysicsProcess(double delta)
	{
		if (Engine.IsEditorHint() || !_doors.TryGetValue(Current.Id, out var door) || !door.HasStarted) return;
		var local = door.ToLocal(_player.GlobalPosition);
		if (local.Z >= -0.05f || local.Z < -0.5f || Mathf.Abs(local.X) > 0.65f ||
			local.Y < -0.2f || local.Y > 2.2f) return;

		door.SealBehindPlayer();
		Current = Levels.First(level => level.Id == Current.NextLevelId);
		ActivateCurrentRoom();
		EmitSignal(SignalName.DoorCrossed, Current.Id);
	}
}
