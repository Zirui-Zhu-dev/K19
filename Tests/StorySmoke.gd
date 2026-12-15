extends SceneTree
# Run after dotnet build: godot --headless --fixed-fps 60 --script res://Tests/StorySmoke.gd
var player
var levels
var story
var hud
var effects = []
var errors = 0
const HOSPITAL = "K19-001"
const CABIN = "K19-002"
const PHOTO = "hospital.old_photo"
const NOTICE = "hospital.medical_notice"

func _initialize():
    run.call_deferred()

func check(ok, label):
    if not ok:
        push_error(label)
        errors += 1

func frames(n):
    for i in n: await physics_frame

func press():
    var key = InputEventKey.new()
    key.keycode = KEY_E
    key.physical_keycode = KEY_E
    key.pressed = true
    root.push_input(key, true)
    key.pressed = false
    root.push_input(key, true)
    await frames(3)

func place(x, z):
    player.position = Vector3(x, 0.02, z)
    await frames(6)

func walk(action, n):
    Input.action_press(action)
    await frames(n)
    Input.action_release(action)
    await frames(2)

func door():
    return levels.get_node("RuntimeRoot/Hospital/Exit/Door")

func read_item(id):
    await place(2.36 if id == PHOTO else 1.54, -0.18)
    await press()
    check(player.Reading and hud.get_node("Reader").visible, "Reading UI")
    var hand = player.get_node("../HandOverlay/RightHand")
    check(hand.visible and hand.animation == "Hospital_Grab", "Hospital pickup")
    check(story.HasItem(id) and not story.HasRead(id), "Pickup before reading " + id)
    var pos = player.position
    await walk("move_forward", 8)
    check(player.position.distance_to(pos) < 0.01, "Reader should block walking")
    await press()
    check(story.HasRead(id) and not player.Reading, "Reading complete " + id)
    check(door().has_node("Leaf/Plate") and not door().Locked, "Replaced and unlocked door")

func run():
    var main = load("res://Scenes/Main.tscn").instantiate()
    story = main.get_node("StoryDirector")
    story.LingBotEventRequested.connect(func(id): effects.append(id))
    root.add_child(main)
    player = main.get_node("Player")
    levels = main.get_node("LevelManager")
    hud = main.get_node("InteractionHud")
    await frames(10)
    var area = load("res://Interaction/Interactable.tscn").instantiate()
    area.Id = "test.enter"
    area.Mode = 1 # Automatic
    levels.get_node("RuntimeRoot/Hospital").add_child(area)
    area.global_position = player.global_position
    await frames(5)
    check(story.HasEvent(area.Id) and not area.Enabled, "Automatic area reports once")
    await place(0, -2.4)
    await press()
    var hand = main.get_node("HandOverlay/RightHand")
    check(door().Locked and not door().HasStarted and not hand.visible, "Locked door must not animate")
    await read_item(NOTICE)
    var hatch = door()
    await read_item(PHOTO)
    check(effects.size() == 1 and hatch == door(), "Only one transformation")
    levels.LoadIndex(0)
    await frames(8)
    check(not door().Locked and door().has_node("Leaf/Plate"), "Reload restores appearance")
    check(story.RestartAt(HOSPITAL), "Restart")
    await frames(8)
    check(door().Locked and not story.HasItem(NOTICE), "Restart clears flags and items")
    await read_item(PHOTO)
    check(effects.size() == 2 and not story.HasItem(NOTICE), "Photo alone works")
    await place(0, -2.4)
    await press()
    check(hand.visible and hand.frame == 0 and door().HasStarted, "Door and open hand start together")
    check(story.HasEvent("door.K19-001.K19-002"), "Manual door reports interaction")
    await frames(65)
    check(door().IsOpen and story.CurrentId == HOSPITAL, "Opening is not crossing")
    Input.action_press("move_forward")
    for i in 90:
        await physics_frame
        if levels.CurrentIndex == 1: break
    Input.action_release("move_forward")
    check(story.CurrentId == CABIN and story.Choice(HOSPITAL) == CABIN, "Advance on crossing")
    await walk("move_back", 45)
    check(player.position.z < -4, "Immediate reversal blocked")
    await walk("move_forward", 55)
    await frames(60)
    check(door().Locked and not door().IsOpen, "Auto-close")
    await walk("move_back", 100)
    await press()
    check(player.position.z < -4.3 and levels.CurrentIndex == 1 and story.CurrentId == CABIN, "No return")
    levels.LoadIndex(1)
    await frames(5)
    check(door().Locked and door().has_node("Leaf/Plate"), "Reload keeps the previous hatch sealed")
    check(story.RestartAt(CABIN) and story.CurrentId == CABIN, "Debug jump")
    await frames(5)
    check(door().Locked or not door().get_node("Interactable").Available, "Debug entrance sealed")
    var left = main.get_node("HandOverlay/LeftHand")
    check(left.visible, "Show sleeve after jump to cabin")
    for n in range(15, 23):
        check(story.RestartAt("K19-%03d" % n) and story.HasFlag("blue_fire"), "Debug jump restores fire")
    check(not left.visible and not hand.visible, "Debug jump clears outstanding gestures")
    await check_rules()
    print("Story smoke failures: ", errors)
    quit(1 if errors else 0)


# Temporary resources exercise competing branches without adding extra rooms to Main.
func check_rules():
    var node = load("res://Story/StoryNode.cs")
    var rule = load("res://Story/StoryRule.cs")
    var action = load("res://Story/StoryAction.cs")
    var condition = load("res://Story/StoryCondition.cs")
    var first = node.new()
    first.Id = "test.first"
    first.EntryLevel = HOSPITAL
    var second = node.new()
    second.Id = "test.second"
    second.EntryLevel = HOSPITAL
    var last = node.new()
    last.Id = "test.last"
    last.EntryLevel = HOSPITAL
    last.Ending = true
    var timer = action.new()
    timer.Kind = 8 # StartTimer
    timer.Key = "expired"
    timer.Seconds = 0.2
    first.OnEnter.append(timer)
    var yes = condition.new()
    yes.Kind = 2 # Visited
    yes.Key = first.Id
    var no = condition.new()
    no.Key = "missing"
    for i in 3:
        var r = rule.new()
        r.Sources = PackedStringArray(["choose"])
        r.NextNode = second.Id if i == 1 else last.Id
        if i < 2:
            r.Conditions.append(yes)
            r.Conditions.append(no)
            r.Match = i # All fails, Any succeeds, final fallback must not run
        first.Transitions.append(r)
    var stale = rule.new()
    stale.Trigger = 6 # TimerElapsed
    stale.NextNode = last.Id
    second.Transitions.append(stale)
    var finish = rule.new()
    finish.Trigger = 5 # SequenceCompleted
    finish.Sources = PackedStringArray(["finished"])
    finish.NextNode = last.Id
    second.Transitions.append(finish)
    story.Nodes.append(first)
    story.Nodes.append(second)
    story.Nodes.append(last)
    check(story.RestartAt(first.Id), "Enter branch fixture")
    story.Report(0, "choose")
    story.Report(0, "choose")
    await frames(25)
    check(story.CurrentId == second.Id and levels.CurrentIndex == 0, "Branch lock, conditions and stale timer")
    story.Report(5, "finished")
    story.Report(0, "choose")
    check(story.CurrentId == last.Id and story.Choice(first.Id) == second.Id, "Completion and ending")
