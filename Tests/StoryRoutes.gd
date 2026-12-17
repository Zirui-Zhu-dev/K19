extends SceneTree
# godot --headless --fixed-fps 60 --script res://Tests/StoryRoutes.gd
# 只操作移动、E 和 Enter，验证真实碰撞与分支，不直接调用剧情推进接口。
var player
var story
var levels
var hud
var left
var right
var path = []

func _initialize():
    run.call_deferred()

func frames(n):
    for i in n: await physics_frame

func check(ok, label):
    if ok: return
    push_error("%s / %s / %s / %s / %s" % [label, path, levels.Current.Id, player.position, hud.get_node("Prompt").text])
    quit(1)

func press(code = KEY_E):
    var key = InputEventKey.new()
    key.keycode = code
    key.physical_keycode = code
    key.pressed = true
    root.push_input(key, true)
    key.pressed = false
    root.push_input(key, true)
    await frames(4)

func walk(action, count):
    Input.action_press(action)
    await frames(count)
    Input.action_release(action)
    await frames(4)

func until_node(number, action = ""):
    if action: Input.action_press(action)
    for i in 600:
        if story.CurrentId == "K19-%03d" % number: break
        await physics_frame
    if action: Input.action_release(action)
    check(story.CurrentId == "K19-%03d" % number, "Expected node %d" % number)
    await frames(4)

func check_left(texture):
    check(left.visible and left.texture.resource_path.ends_with(texture + ".png"), "Left hand " + texture)

func open_door(room, reverse = false):
    var marker = levels.get_node("RuntimeRoot/" + room + "/Exit")
    var move = "move_back" if reverse else "move_forward"
    var reach = 0.8 if story.CurrentId == "K19-002" else 1.58
    Input.action_press(move)
    for i in 250:
        if abs(marker.to_local(player.global_position).z) < reach: break
        await physics_frame
    Input.action_release(move)
    await frames(4)
    check(hud.get_node("Prompt").visible, "No prompt at " + room)
    var skin = "Army"
    match story.CurrentId:
        "K19-001": skin = "Hospital"
        "K19-013", "K19-016": skin = "ArmyBlue"
        "K19-015": skin = "HospitalBlue"
    await press()
    check(right.visible and right.animation == skin + "_Grab" and right.frame == 0, "Open hand " + skin)
    await frames(12)
    check(right.visible and right.frame == 1, "Closed hand")
    await frames(12)
    check(not right.visible, "Hide after grip")
    await frames(36)

func opening():
    await walk("move_right", 29)
    await walk("move_forward", 50)
    await press()
    check(player.Reading, "Hospital notice")
    await press()
    await walk("move_left", 29)
    await open_door("Hospital")
    await until_node(2, "move_forward")
    check_left("L_Army_N")
    await open_door("RestCabin")
    check(story.HasEvent("crew.greeting"), "Crew")
    await until_node(3, "move_forward")
    await walk("move_forward", 84)
    await press()
    check(player.Reading, "Orders")
    await press()
    await open_door("CommandRoom")
    await until_node(4, "move_forward")
    await until_node(5, "move_forward")
    check_left("L_Army_GG")
    await until_node(6)
    check(not left.visible, "Geiger counter should be stowed")
    check(story.HasRead("command.orders"), "Read state across cut")

func choose_rescue(rescue):
    await open_door("CommandRoom", true)
    await walk("move_back", 114)
    check(levels.Current.Id == "K19-006-Command", "Enter command")
    await walk("move_forward", 135)
    check(levels.Current.Id == "K19-005-Reactor", "Return to reactor")
    check(story.CurrentId == "K19-006" and story.Choice("K19-006") == "", "Walking must not choose")
    if rescue:
        await walk("move_back", 135)
        check(levels.Current.Id == "K19-006-Command", "Second visit")
    else:
        await walk("move_forward", 70)
    await press()
    check(story.CurrentId == ("K19-007" if rescue else "K19-008"), "Radio or repair")

func face_crew(red):
    await walk("move_forward", 100)
    await press()
    await until_node(11)
    await frames(215)
    await open_door("ReactorRoom")
    await until_node(13, "move_forward")
    var crew_door = levels.get_node("RuntimeRoot/RestCabin/Exit/Forward/Hatch")
    check(crew_door.Locked, "013 door starts locked")
    await walk("move_forward", 89)
    await press()
    check(story.HasFlag("blue_fire") and right.animation == "Army_Reach", "Fire acquired on touch")
    await frames(40)
    check_left("L_Army_Blue")
    check(not right.visible, "Right hand withdrawn")
    await frames(120)
    check(not left.visible, "Palm hidden before door unlock")
    check(not crew_door.Locked, "013 door unlocks after embers")
    await open_door("RestCabin")
    await until_node(15, "move_forward")
    check(crew_door.Locked, "013 door locks behind")
    var ward_door = levels.get_node("RuntimeRoot/Hospital/Exit/Door")
    check(ward_door.Locked, "015 door starts locked")
    await frames(320)
    check(not ward_door.Locked, "015 door unlocks after window")
    await open_door("Hospital")
    await until_node(16, "move_forward")
    check(ward_door.Locked, "015 door locks behind")
    var funeral_door = levels.get_node("RuntimeRoot/MemorialVault/Exit/Hatch")
    check(funeral_door.Locked, "016 door starts locked")
    await frames(500)
    check(not funeral_door.Locked, "016 door unlocks after burial")
    await open_door("MemorialVault")
    await until_node(17, "move_forward")
    check(funeral_door.Locked, "016 door locks behind")
    await until_node(18, "move_forward")
    await walk("move_right" if red else "move_left", 10)
    await walk("move_forward", 47)
    await press()
    check(story.CurrentId == ("K19-020" if red else "K19-019"), "Button")
    check(hud.get_node("Card").color == (Color.WHITE if red else Color.BLACK), "Cut color")

func run():
    var main = load("res://Scenes/Main.tscn").instantiate()
    story = main.get_node("StoryDirector")
    player = main.get_node("Player")
    levels = main.get_node("LevelManager")
    hud = main.get_node("InteractionHud")
    left = main.get_node("HandOverlay/LeftHand")
    right = main.get_node("HandOverlay/RightHand")
    story.NodeEntered.connect(func(id): path.append(int(id.right(3))))
    root.add_child(main)
    for ending in [9, 14, 21, 22]:
        await frames(10)
        await opening()
        await choose_rescue(ending == 9)
        if ending != 9:
            await until_node(10)
            await walk("move_back", 6)
            check(story.CurrentId == "K19-010", "Small backstep")
            if ending == 14:
                await until_node(12, "move_back")
                check_left("L_Army_GG")
                await open_door("RestCabin")
                await until_node(14, "move_forward")
            else:
                await face_crew(ending == 22)
        await until_node(ending)
        if ending == 21: check_left("L_Hospital_Blue")
        var expected = [1,2,3,4,5,6]
        match ending:
            9: expected += [7,9]
            14: expected += [8,10,12,14]
            21: expected += [8,10,11,13,15,16,17,18,19,21]
            22: expected += [8,10,11,13,15,16,17,18,20,22]
        check(path == expected and hud.get_node("Card/Restart").is_visible_in_tree(), "Ending")
        await frames(175)
        check(hud.get_node("Card").modulate.a == 1 and story.CurrentId == "K19-%03d" % ending, "Stable ending")
        print("PASS ", path)
        path.clear()
        await press(KEY_ENTER)
        check(not left.visible and not right.visible and not story.HasFlag("blue_fire"), "Reset hands")
        check(story.CurrentId == "K19-001" and not story.HasItem("hospital.medical_notice"), "Restart")
    await check_reload()
    quit()

# 两侧各重载一次，确认反向过门仍可用，且重载不会写入选择记录。
func check_reload():
    await frames(10)
    await opening()
    await press(KEY_F1)
    await press(KEY_R)
    await frames(8)
    await open_door("CommandRoom", true)
    await walk("move_back", 90)
    check(levels.Current.Id == "K19-006-Command", "Reverse after reload")
    await press(KEY_R)
    await frames(8)
    await open_door("CommandRoom")
    await walk("move_forward", 80)
    check(levels.Current.Id == "K19-005-Reactor", "Forward after reload")
    check(story.CurrentId == "K19-006" and story.Choice("K19-006") == "", "Reload cannot branch")
    print("PASS 006 reload on both sides")
