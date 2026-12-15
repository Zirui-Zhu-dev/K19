using Godot;
using Godot.Collections;

/// <summary>
/// 用场景模板、道具布置和灯光配置生成房间，供编辑器预览和运行时加载共用。
/// </summary>
[Tool, GlobalClass]
public partial class LevelDefinition : Resource
{
    [Export] public string Id { get; set; } = "";
    [Export] public string DisplayName { get; set; } = "";
    [Export] public string NextLevelId { get; set; } = "";
    [Export] public PackedScene LevelScene { get; set; }
    [Export] public Array<LevelSpawn> Spawns { get; set; } = new();

    [Export] public bool Emergency { get; set; }

    [ExportGroup("LingBot")]
    [Export] public Texture2D InitialImage { get; set; }
    [Export] public Array<Texture2D> ReferenceImages { get; set; } = new();

    /// <summary>先在场景树外组装房间，交给调用方定位并挂载。组装中途失败时由这里释放实例。</summary>
    internal Node3D CreateRoom()
    {
        var room = LevelScene.Instantiate<Node3D>();
        try
        {
            if (Engine.IsEditorHint())
            {
                foreach (var marker in new[] { "Entrance", "Exit" })
                    if (room.GetNodeOrNull<Marker3D>(marker) == null)
                        throw new System.InvalidOperationException($"{Id}: missing marker {marker}");
            }
            var anchors = room.GetNode<Node3D>("SpawnPoints");
            foreach (var spawn in Spawns)
            {
                var anchor = anchors.GetNodeOrNull<Marker3D>(spawn.Anchor)
                    ?? throw new System.InvalidOperationException($"{Id}: unknown spawn point '{spawn.Anchor}'");
                var prop = spawn.Prefab.Instantiate<Node3D>();
                prop.Position = spawn.Offset;
                prop.RotateY(Mathf.DegToRad(spawn.YawDegrees));
                anchor.AddChild(prop, true);
            }
            if (Emergency)
                foreach (var node in room.FindChildren("*", "OmniLight3D", true, false))
                    if (node.IsInGroup("cabin_lights")) ((OmniLight3D)node).LightColor = new Color("ff5035");
            return room;
        }
        catch
        {
            room.Free();
            throw;
        }
    }

    // 嵌套资源和数组的改动有时不会触发 Changed，预览按影响场景外观的字段判断是否刷新。
    internal int GeometryKey()
    {
        var hash = new System.HashCode();
        hash.Add(Id);
        hash.Add(LevelScene);
        hash.Add(Emergency);
        foreach (var spawn in Spawns)
        {
            hash.Add(spawn?.Prefab);
            hash.Add(spawn?.Anchor);
            hash.Add(spawn?.Offset);
            hash.Add(spawn?.YawDegrees);
        }
        return hash.ToHashCode();
    }
}
