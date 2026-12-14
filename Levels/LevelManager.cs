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
	public int CurrentIndex { get; private set; } = -1;
	public LevelDefinition Current => At(CurrentIndex);
	[Signal] public delegate void LayoutLoadedEventHandler();
	private readonly List<Passage> _passages = new();
	private readonly Dictionary<int, Node3D> _rooms = new();
	private CharacterBody3D _player;
	private record Passage(int From, int To, SwingDoor Door);
	private double _elapsed;
	private int? _previewKey;
	private string _warning = "";

	private LevelDefinition At(int index) => index >= 0 && index < Levels.Count ? Levels[index] : null;

	public override void _Ready()
	{
		SetProcess(Engine.IsEditorHint());
		SetPhysicsProcess(!Engine.IsEditorHint());
		if (Engine.IsEditorHint())
			RefreshPreview();
		else
		{
			ClearChildren(GetNode<Node3D>("PreviewRoot"));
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
		var hash = new HashCode();
		hash.Add(PreviewIndex);
		hash.Add(At(PreviewIndex)?.GeometryKey());
		foreach (var entry in Levels) hash.Add(entry?.Id);
		return hash.ToHashCode();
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

	private void ClearPreview()
	{
		if (!Engine.IsEditorHint() || !IsInsideTree()) return;
		_previewKey = PreviewKey();
		_warning = "";
		if (GetNodeOrNull<Node3D>("PreviewRoot") is { } root) ClearChildren(root);
		UpdateConfigurationWarnings();
	}

	private void RefreshPreview()
	{
		if (!Engine.IsEditorHint() || !IsInsideTree()) return;
		if (!EnablePreview)
		{
			ClearPreview();
			return;
		}

		_previewKey = PreviewKey();
		var root = GetNodeOrNull<Node3D>("PreviewRoot");
		if (root == null)
			Fail("Missing PreviewRoot. Reload Main.tscn.");
		else if (PrepareRoom(PreviewIndex, out var room))
		{
			ClearChildren(root);
			root.AddChild(room, true);
			_warning = "";
		}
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

	private bool PrepareRoom(int index, out Node3D room)
	{
		room = null;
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

		room = next;
		return true;
	}

	// Resolve a finite, linear test route. Debug ordering never determines adjacency.
	private bool BuildRoute(int start, List<int> route)
	{
		route.Add(start);
		while (true)
		{
			int previous = -1;
			for (int i = 0; i < Levels.Count; i++)
			{
				if (Levels[i]?.NextLevelId != Levels[route[0]].Id) continue;
				if (previous >= 0) return Fail("Multiple incoming rooms at " + Levels[route[0]].Id);
				previous = i;
			}
			if (previous < 0) break;
			if (route.Contains(previous)) return Fail("Loop in level connections.");
			route.Insert(0, previous);
		}
		while (!string.IsNullOrWhiteSpace(Levels[route[^1]].NextLevelId))
		{
			string id = Levels[route[^1]].NextLevelId;
			int next = -1;
			for (int i = 0; i < Levels.Count; i++)
				if (Levels[i]?.Id == id) next = i;
			if (next < 0 || route.Contains(next)) return Fail($"Missing or cyclic destination: {id}");
			if (Levels.Count(level => level?.NextLevelId == id) > 1)
				return Fail($"Multiple incoming rooms at {id}");
			route.Add(next);
		}
		return true;
	}

	public bool LoadIndex(int index)
	{
		if (Engine.IsEditorHint()) return false;
		if (string.IsNullOrWhiteSpace(At(index)?.Id)) return Fail($"Invalid level at {index}.");
		var route = new List<int>();
		if (!BuildRoute(index, route)) return false;

		var rooms = new Dictionary<int, Node3D>();
		var passages = new List<Passage>();
		bool Cancel()
		{
			foreach (var candidate in rooms.Values) candidate.Free();
			return false;
		}

		foreach (int i in route)
		{
			if (!PrepareRoom(i, out var room)) return Cancel();
			rooms.Add(i, room);
		}

		for (int n = 1; n < route.Count; n++)
		{
			int a = route[n - 1], b = route[n];
			var exit = rooms[a].GetNode<Marker3D>("Exit");
			var entry = rooms[b].GetNodeOrNull<Marker3D>("EntrySocket");
			var doors = exit.FindChildren("*", "Node3D", true, false).OfType<SwingDoor>().ToArray();
			if (entry == null || doors.Length != 1)
			{
				Fail($"{Levels[a].Id} -> {Levels[b].Id}: expected Exit door and EntrySocket.");
				return Cancel();
			}
			// Both sockets point down the route (-Z). Only the upstream door survives.
			entry.GetNodeOrNull<Node3D>("Cap")?.Free();
			rooms[b].Transform = Align(rooms[a].Transform * exit.Transform, entry.Transform);
			passages.Add(new Passage(a, b, doors[0]));
		}

		var runtime = GetNode<Node3D>("RuntimeRoot");
		ClearChildren(runtime);
		_rooms.Clear();
		_passages.Clear();
		_passages.AddRange(passages);
		CurrentIndex = index;
		_warning = "";
		foreach (var (i, room) in rooms)
		{
			_rooms.Add(i, room);
			runtime.AddChild(room, true);
		}

		_player = GetNode<CharacterBody3D>("../Player");
		foreach (var link in _passages)
			link.Door.ConnectRooms(_player, $"door.{Levels[link.From].Id}.{Levels[link.To].Id}");

		// Only launch and explicit debug jumps reset the player's transform.
		var spawn = rooms[index].GetNode<Marker3D>("Entrance");
		_player.GlobalTransform = spawn.GlobalTransform.Orthonormalized();
		_player.Velocity = Vector3.Zero;
		_player.GetNode<Camera3D>("Camera3D").Rotation = Vector3.Zero;
		_player.ResetPhysicsInterpolation();
		EmitSignal(SignalName.LayoutLoaded);
		Activate(index);
		return true;
	}

	internal static Transform3D Align(Transform3D exit, Transform3D entry) =>
		exit * entry.AffineInverse();

	private void Activate(int index)
	{
		CurrentIndex = index;
		foreach (var (i, room) in _rooms)
			foreach (var area in room.FindChildren("*", "Area3D", true, false).OfType<Interactable>())
				area.RoomActive = i == index || (area.GetParent() is SwingDoor door &&
					_passages.Any(link => link.Door == door && link.To == index));
		EmitSignal(SignalName.LevelChanged, Current.Id);
	}

	public override void _PhysicsProcess(double delta)
	{
		foreach (var link in _passages)
		{
			if (CurrentIndex != link.From && CurrentIndex != link.To) continue;
			var local = link.Door.ToLocal(_player.GlobalPosition);
			if (Mathf.Abs(local.Z) > 0.5f || Mathf.Abs(local.X) > 0.65f || local.Y < -0.2f || local.Y > 2.2f) continue;
			if (CurrentIndex == link.From && local.Z < -0.05f)
			{
				Activate(link.To);
				return;
			}
			if (CurrentIndex == link.To && local.Z > 0.05f)
			{
				Activate(link.From);
				return;
			}
		}
	}
}
