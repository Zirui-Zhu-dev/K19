using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class StoryDirector : Node
{
    [Export] public Godot.Collections.Array<StoryNode> Nodes { get; set; } = new();
    [Signal] public delegate void NodeEnteredEventHandler(string id);
    [Signal] public delegate void SequenceRequestedEventHandler(string id);
    [Signal] public delegate void LingBotEventRequestedEventHandler(string id);
    [Signal] public delegate void SubtitleEventHandler(string text);

    private StoryState _state = new();
    private LevelManager _levels;
    private StoryNode _current;
    private readonly Queue<string> _log = new();
    private bool _processing;
    private int _generation;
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
        _levels.LayoutLoaded += RestoreDoors;
        Enter(Nodes.First(n => n.EntryLevel == levels.Current.Id));
    }

    private void RestoreDoors()
    {
        foreach (var (key, prefab) in _state.Doors) _levels.ChangeDoor(key, prefab);
        foreach (var (key, locked) in _state.Locks) _levels.LockDoor(key, locked);
    }

    // Explicit debug jumps start a clean session. They never count as doorway events.
    public bool RestartAt(string id)
    {
        var target = Nodes.FirstOrDefault(n => n.Id == id);
        if (target == null || _processing) return false;

        _state = new();
        _levels.LoadLevel(target.EntryLevel);
        _log.Clear();
        Enter(target);
        return true;
    }

    private void Enter(StoryNode node)
    {
        _generation++;
        _current = node;
        _state.Visited.Add(node.Id);
        _state.Fired.Clear();
        Log($"→ {node.Id}");
        Run(node.OnEnter);
        EmitSignal(SignalName.NodeEntered, node.Id);
    }

    public void Report(StoryEvent kind, string source)
    {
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
                case StoryAction.Operation.StartTimer:
                    Schedule(StoryEvent.TimerElapsed, key, action.Seconds);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(action.Kind));
            }
        }
    }

    private void Schedule(StoryEvent kind, string key, float seconds)
    {
        int generation = _generation;
        GetTree().CreateTimer(seconds, false).Timeout += () =>
        {
            if (IsInstanceValid(this) && IsInsideTree() && generation == _generation) Report(kind, key);
        };
    }
}
