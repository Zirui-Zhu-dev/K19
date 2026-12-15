using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// 接收游戏事件，执行当前节点的响应，并根据剧情状态选择下一节点
/// </summary>
public partial class StoryDirector : Node
{
    [Export] public Godot.Collections.Array<StoryNode> Nodes { get; set; } = new();
    [Signal] public delegate void NodeEnteredEventHandler(string id);
    [Signal] public delegate void SequenceRequestedEventHandler(string id);
    [Signal] public delegate void LingBotEventRequestedEventHandler(string id);
    [Signal] public delegate void LeftHandRequestedEventHandler(Texture2D texture, float seconds);
    [Signal] public delegate void SubtitleEventHandler(string text);

    private StoryState _state = new();
    private LevelManager _levels;
    private StoryNode _current;
    private readonly Queue<string> _log = new();
    private bool _processing;
    private int _generation;
    internal StoryNode Current => _current;
    public string CurrentId => _current.Id;
    public bool HasFlag(string key) => _state.Flags.Contains(key);
    public bool HasItem(string key) => _state.Items.Contains(key);
    public bool HasEvent(string key) => _state.Events.Contains(key);
    public bool HasRead(string key) => _state.Read.Contains(key);
    public string Choice(string node) => _state.Choices.GetValueOrDefault(node, "");
    internal string Summary => $"{CurrentId}  {_current.Title}\nFlags  {string.Join(", ", _state.Flags)}\n" +
        string.Join("\n", _log);

    private void Log(string message)
    {
        if (_log.Count == 4) _log.Dequeue();
        _log.Enqueue(message);
    }

    internal void Start(LevelManager levels)
    {
        _levels = levels;
        _levels.DoorCrossed += id => Report(StoryEvent.DoorCrossed, id);
        _levels.LayoutLoaded += RestoreLayout;
        Enter(Nodes.First(n => n.EntryLevel == levels.Current.Id));
    }

    private void RestoreLayout()
    {
        _levels.SetStoryContext(_current);
        foreach (var (key, prefab) in _state.Doors) _levels.ChangeDoor(key, prefab);
        foreach (var (key, locked) in _state.Locks) _levels.LockDoor(key, locked);
    }

    // 调试跳转会清空本轮进度，直接进入目标节点，跳过正常跨门时的剧情事件。
    public bool RestartAt(string id)
    {
        var target = Nodes.FirstOrDefault(n => n.Id == id);
        if (target == null || _processing) return false;

        _state = new();
        _log.Clear();
        Enter(target, restart: true);
        return true;
    }

    /// <summary>普通跨门已由关卡系统完成定位。只有切到另一段空间或调试重开时才重建场景。</summary>
    private void Enter(StoryNode node, bool restart = false)
    {
        _generation++;
        _current = node;
        _state.Visited.Add(node.Id);
        _state.Fired.Clear();
        if (restart || _levels.Current.Id != node.EntryLevel)
        {
            // 门实例属于当前路线。切景保留剧情选择和物品，丢弃旧路线的门记录。
            _state.Locks.Clear();
            _state.Doors.Clear();
            _levels.LoadLevel(node.EntryLevel, node.KeepPose && !restart);
        }
        else
            _levels.SetStoryContext(node);

        Log($"→ {node.Id}");
        Run(node.OnEnter);
        EmitSignal(SignalName.NodeEntered, node.Id);
    }

    /// <summary>同一事件先执行所有匹配的响应，再用更新后的状态选择第一条匹配的分支。</summary>
    public void Report(StoryEvent kind, string source)
    {
        // 动作发出的信号可能同步回调 Report，避免在当前事件处理完之前再次跳转。
        if (_current.Ending || _processing) return;
        _processing = true;
        try
        {
            if (kind == StoryEvent.ItemCollected && !_state.Items.Add(source)) return;
            if (kind == StoryEvent.ItemRead && (!_state.Items.Contains(source) || !_state.Read.Add(source))) return;
            _state.Events.Add(source);
            Log($"{kind}  {source}");
            foreach (var rule in _current.Reactions)
            {
                if (!rule.Matches(_state, kind, source)) continue;
                if (rule.Once && _state.Fired.Contains(rule)) continue;
                Run(rule.Actions);
                if (rule.Once) _state.Fired.Add(rule);
            }
            var transition = _current.Transitions.FirstOrDefault(r => r.Matches(_state, kind, source));
            if (transition == null) return;

            var next = Nodes.First(n => n.Id == transition.NextNode);
            if (_state.Visited.Contains(next.Id))
                throw new InvalidOperationException($"Backward story transition: {CurrentId} → {next.Id}");

            Run(transition.Actions);
            _state.Choices.Add(CurrentId, next.Id);
            Enter(next);
        }
        finally { _processing = false; }
    }

    private void Run(IEnumerable<StoryAction> actions)
    {
        foreach (var action in actions)
        {
            string key = action.Key;
            switch (action.Kind)
            {
                case StoryAction.Operation.SetFlag: _state.Flags.Add(key); break;
                case StoryAction.Operation.ClearFlag: _state.Flags.Remove(key); break;
                case StoryAction.Operation.Notify: EmitSignal(SignalName.Subtitle, key); break;
                case StoryAction.Operation.ChangeDoor:
                    _levels.ChangeDoor(key, action.DoorScene);
                    _state.Doors[key] = action.DoorScene;
                    break;
                case StoryAction.Operation.LockDoor:
                case StoryAction.Operation.UnlockDoor:
                    bool locked = action.Kind == StoryAction.Operation.LockDoor;
                    _levels.LockDoor(key, locked);
                    _state.Locks[key] = locked;
                    break;
                case StoryAction.Operation.SendLingBotEvent:
                    EmitSignal(SignalName.LingBotEventRequested, key);
                    break;
                case StoryAction.Operation.PlaySequence:
                    Log($"Sequence  {key}");
                    EmitSignal(SignalName.SequenceRequested, key);
                    if (action.Seconds > 0) Schedule(StoryEvent.SequenceCompleted, key, action.Seconds);
                    break;
                case StoryAction.Operation.ShowLeftHand:
                    EmitSignal(SignalName.LeftHandRequested, action.HandTexture, action.Seconds);
                    break;
                case StoryAction.Operation.StartTimer:
                    Schedule(StoryEvent.TimerElapsed, key, action.Seconds);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(action.Kind));
            }
        }
    }

    private void Schedule(StoryEvent kind, string key, float seconds)
    {
        // 计时器可能在切换节点后才到期。用进场序号丢弃旧回调，即使重开后回到同一节点也能区分。
        int generation = _generation;
        GetTree().CreateTimer(seconds, false).Timeout += () =>
        {
            if (IsInstanceValid(this) && IsInsideTree() && generation == _generation) Report(kind, key);
        };
    }
}
