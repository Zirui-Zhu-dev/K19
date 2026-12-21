using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

/// <summary>
/// 在编辑器中预览单个房间，运行时拼接整条路线，并在玩家跨门时切换当前房间。
/// </summary>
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
	private StoryNode _story;
	private LevelDefinition _returnFrom;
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

	// C# 重载后，旧预览节点仍可能留在场景树中。直接清空容器，避免重复生成。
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
			// Inspector 里可能只填了一半。新房间创建失败时保留上一次有效预览。
			_warning = $"Preview {PreviewIndex}: {error.Message}";
		}
		UpdateConfigurationWarnings();
	}

	public override string[] _GetConfigurationWarnings() =>
		string.IsNullOrEmpty(_warning) ? Array.Empty<string>() : new[] { _warning };

	// 从指定房间沿前驱回到起点，再按 NextLevelId 排出整条路线。调试菜单的顺序不影响拼接。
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

	public void LoadLevel(string id, bool keepPose = false) => Load(Levels.First(level => level.Id == id), keepPose);

	public void LoadIndex(int index) => Load(Levels[index]);

	private void Load(LevelDefinition start, bool keepPose = false)
	{
		var pose = keepPose ? _rooms[Current].GlobalTransform.AffineInverse() * _player.GlobalTransform : default;
		var route = BuildRoute(start);
		var rooms = new Dictionary<LevelDefinition, Node3D>();
		var doors = new Dictionary<string, SwingDoor>();
		try
		{
			// 先对齐房间并移除入口封板，再加入场景树，避免碰撞体在模板原点挡住玩家。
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
		_returnFrom = null;
		_rooms = rooms;
		_doors = doors;
		foreach (var room in rooms.Values) runtime.AddChild(room, true);

		foreach (var from in route.SkipLast(1))
			_doors[from.Id].ConnectRooms(_player, $"door.{from.Id}.{from.NextLevelId}");

		var spawn = _rooms[start].GetNode<Marker3D>("Entrance");
		_player.GlobalTransform = keepPose ? _rooms[start].GlobalTransform * pose : spawn.GlobalTransform.Orthonormalized();
		_player.Velocity = Vector3.Zero;
		if (!keepPose) _player.GetNode<Camera3D>("Camera3D").Rotation = Vector3.Zero;
		_player.ResetPhysicsInterpolation();
		Current = start;
		EmitSignal(SignalName.LayoutLoaded);
		// 恢复剧情记录可能会重新解锁已通过的门，最后统一锁住身后的出口。
		foreach (var prior in route.TakeWhile(level => level != start))
			if (prior != _returnFrom) _doors[prior.Id].SetLocked(true);
		ActivateCurrentRoom();
	}

	/// <summary>将下一间的 EntrySocket 对齐当前房间的 Exit。右乘入口的逆变换，抵消入口相对房间原点的位移和旋转。</summary>
	private static SwingDoor Align(Node3D from, Node3D to)
	{
		var exit = from.GetNode<Marker3D>("Exit");
		var entry = to.GetNode<Marker3D>("EntrySocket");
		entry.GetNodeOrNull<Node3D>("Cap")?.Free();
		to.Transform = from.Transform * exit.Transform * entry.Transform.AffineInverse();
		return exit.FindChildren("*", "Node3D", true, false).OfType<SwingDoor>().Single();
	}

	public SwingDoor DoorFrom(string id) => _doors[id];

	public void LockDoor(string from, bool locked) => _doors[from].SetLocked(locked);

	/// <summary>原位替换尚未开启的门，保留交互 ID、锁定状态和当前房间的交互权限。</summary>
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

	/// <summary>只在当前剧情节点指定的连接上开放双向通行。离开节点立即收回权限。</summary>
	internal void SetStoryContext(StoryNode node)
	{
		_story = node;
		if (_returnFrom != null) _doors[_returnFrom.Id].ClosePassage();
		_returnFrom = string.IsNullOrEmpty(node.ReturnVia) ? null : _rooms.Keys.First(l => l.Id == node.ReturnVia);
		if (_returnFrom != null) _doors[_returnFrom.Id].SetLocked(false);
		RefreshAreas();
	}

	private void RefreshAreas()
	{
		foreach (var (definition, room) in _rooms)
			foreach (var area in room.FindChildren("*", "Area3D", true, false).OfType<Interactable>())
				area.RoomActive = definition == Current &&
					(string.IsNullOrEmpty(area.RequiredNode) || area.RequiredNode == _story?.Id);

		// 门的 Area 挂在指挥室一侧，从另一侧接近时也要能按 E。
		if (_returnFrom != null)
		{
			var trigger = _doors[_returnFrom.Id].GetNode<Interactable>("Interactable");
			trigger.RoomActive = true;
			var other = Current == _returnFrom ? _rooms.Keys.First(l => l.Id == Current.NextLevelId) : _returnFrom;
			trigger.Prompt = $"开门前往{other.DisplayName}";
		}
	}

	private void ActivateCurrentRoom()
	{
		RefreshAreas();
		EmitSignal(SignalName.LevelChanged, Current.Id);
	}

	public override void _PhysicsProcess(double delta)
	{
		if (Engine.IsEditorHint()) return;
		bool reverse = _returnFrom?.NextLevelId == Current.Id;
		var from = reverse ? _returnFrom : Current;
		if (!_doors.TryGetValue(from.Id, out var door) || !door.HasStarted) return;
		// 门的局部负 Z 指向下一间。玩家中心越过门槛至少 5 cm 且仍在门洞内，才算跨门。
		var local = door.ToLocal(_player.GlobalPosition);
		float depth = reverse ? local.Z : -local.Z;
		if (depth <= 0.05f || depth > 0.5f || Mathf.Abs(local.X) > 0.65f ||
			local.Y < -0.2f || local.Y > 2.2f) return;

		if (from != _returnFrom) door.SealBehindPlayer();
		Current = reverse ? from : Levels.First(level => level.Id == from.NextLevelId);
		ActivateCurrentRoom();
		EmitSignal(SignalName.DoorCrossed, Current.Id);
	}
}
