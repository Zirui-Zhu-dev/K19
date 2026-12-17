extends SceneTree
# 使用实际三维渲染，需启动 bridge.py 并设置 K19_LIVE_PORT。按真实时钟记录。
var main
var view
var player
var levels
var story
var begin
var log_file
var phase = "start"
var key = ""
var hits = []
var record_dir = OS.get_environment("K19_RECORD")
var next_capture = 0
var exit_prompt_distance = -1.0
var save_task = -1

func finish_capture():
    if save_task >= 0:
        WorkerThreadPool.wait_for_task_completion(save_task)
        save_task = -1

func record():
    var ms = Time.get_ticks_msec()-begin
    if ms < next_capture: return
    if save_task >= 0 and not WorkerThreadPool.is_task_completed(save_task): return
    finish_capture()
    next_capture = ms + 18
    var image = root.get_texture().get_image()
    var path = record_dir.path_join("%07d.jpg" % ms)
    save_task = WorkerThreadPool.add_task(func(): image.save_jpg(path,0.94))

func _initialize():
    run.call_deferred()

func fail(reason):
    push_error(reason)
    quit(1)

func tick(count):
    for i in count:
        await physics_frame

func walk(action, metres, yaw=0.0, pitch=0.0):
    var count = roundi(metres * Engine.physics_ticks_per_second / player.WalkSpeed)
    key = action
    Input.action_press(action)
    for i in count:
        # 通过游戏自己的视角输入模拟边走边看，保持测试路径可复核。
        if yaw or pitch:
            player.Turn(Vector2(yaw,pitch) / count)
        await physics_frame
    Input.action_release(action)
    key = ""
    await tick(4)

func press():
    key = "E"
    var e = InputEventKey.new()
    e.keycode = KEY_E
    e.physical_keycode = KEY_E
    e.pressed = true
    root.push_input(e,true)
    e.pressed = false
    root.push_input(e,true)
    await tick(5)
    key = ""

func mark(name):
    phase = name
    print("K19 ", name, "  seq ", view.SentSeq, "  room ", levels.Current.Id, "  t ", Time.get_ticks_msec()-begin)

func trace():
    var ms = Time.get_ticks_msec()-begin
    if view.Failed or ms>160000:
        fail("Stream failed or timed out at "+phase)
        return
    if not log_file: return
    var p = player.get_node("Camera3D").global_position
    var src = view.SourcePose
    var basis = src.basis
    var hand = main.get_node("HandOverlay/RightHand")
    var left = main.get_node("HandOverlay/LeftHand")
    var h = main.get_node("InteractionHud")
    var prompt = h.get_node("Prompt")
    if levels.Current.Id=="K19-002" and prompt.visible and "开门" in prompt.text:
        var exit = levels.get_node("RuntimeRoot/RestCabin/Exit")
        var distance = absf(exit.to_local(player.global_position).z)
        if distance > 0.94: return fail("Early exit prompt at "+str(distance))
        if exit_prompt_distance < 0:
            exit_prompt_distance = distance
            print("K19 exit prompt at ", distance, " m, t ",ms)
    var leaf = levels.get_node("RuntimeRoot/Hospital/Exit").find_child("Leaf",true,false)
    var angle = rad_to_deg(leaf.rotation.y) if leaf else 0
    log_file.store_line(JSON.stringify({"t":ms,"phase":phase,"key":key,"room":levels.Current.Id,
        "node":story.CurrentId,"epoch":view.Epoch,"frame":view.ShownFrame,"seq":view.ShownSeq,
        "visible":view.Showing and view.ShownSeq>0,"p":[p.x,p.y,p.z],"door":angle,
        "buffer":view.Buffered,"wait":view.Waiting,"skips":view.Skipped,"yaw":player.rotation_degrees.y,
        "pitch":player.get_node("Camera3D").rotation_degrees.x,
        "track":view.WardTrack,"wi":view.WardIndex,"wf":view.WardFraction,
        "hits":view.WardHits,"miss":view.WardMisses,"sub":view.Subframe,"prepared":view.Prepared,"lag":view.AisleLag,"prefetched":view.Prefetched,"src":[src.origin.x,src.origin.y,src.origin.z],
        "basis":[basis.x.x,basis.y.x,basis.z.x,basis.x.y,basis.y.y,basis.z.y,basis.x.z,basis.y.z,basis.z.z],
        "prompt":h.get_node("Prompt").text if h.get_node("Prompt").visible else "",
        "read":player.Reading,"left":left.texture.resource_path if left.visible else "",
        "right":hand.sprite_frames.get_frame_texture(hand.animation,hand.frame).resource_path if hand.visible else ""}))

func run():
    if DisplayServer.get_name()=="headless": return fail("Requires a rendering driver")
    main = load("res://Scenes/Main.tscn").instantiate()
    player = main.get_node("Player")
    player.ScriptedInput = true
    var mouse_before = Input.mouse_mode
    root.add_child(main)
    if Input.mouse_mode != mouse_before or player.is_processing_unhandled_input():
        return fail("Input isolation")
    view = main.get_node_or_null("NeuralView")
    if view == null:
        fail("Set K19_LIVE_PORT")
        return
    begin = Time.get_ticks_msec()
    if "--timing" in OS.get_cmdline_user_args(): record_dir = ""
    if record_dir: RenderingServer.frame_post_draw.connect(record)
    story = main.get_node("StoryDirector")
    levels = main.get_node("LevelManager")
    var path = OS.get_environment("K19_TRACE")
    if path: log_file = FileAccess.open(path,FileAccess.WRITE)
    process_frame.connect(trace)
    story.LingBotEventRequested.connect(func(id): hits.append(id))
    player.get_node("InteractionController").Triggered.connect(func(a):
        if a.Id.begins_with("door."): hits.append(a.Id))
    levels.DoorCrossed.connect(func(id): hits.append("cross."+id))
    mark("start")
    await tick(165)
    mark("desk")
    var side = "--side" in OS.get_cmdline_user_args()
    await walk("move_forward",1.15)
    await walk("move_right",0.42 if side else 1.40,12,6)
    await walk("move_forward",2.47 if side else 1.74,-12 if side else -4,22)
    # 桌侧已在交互半径内，但正前方是门。先转向纸张，避免对着空地读物件。
    if side:
        for i in 60:
            player.Turn(Vector2(1.2,0.1))
            await physics_frame
    await tick(28)
    await press()
    if not player.Reading or not story.HasItem("hospital.medical_notice"): return fail("Notice")
    mark("read")
    await tick(90)
    await press()
    if not story.HasFlag("hospital.door_changed"): return fail("Hatch")
    mark("hatch")
    if "--photo" in OS.get_cmdline_user_args():
        await tick(35)
        await press()
        if not player.Reading or not story.HasItem("hospital.old_photo"): return fail("Photo")
        mark("photo")
        await tick(90)
        await press()
        await tick(25)
    mark("approach")
    if side:
        for i in 60:
            player.Turn(Vector2(-1.2,-0.1))
            await physics_frame
    await walk("move_back",1.55,0 if side else -8,-28)
    await walk("move_left",player.global_position.x)
    var exit_marker = levels.get_node("RuntimeRoot/Hospital/Exit")
    await walk("move_forward",abs(exit_marker.to_local(player.global_position).z)-1.55)
    await tick(28)
    await press()
    mark("open")
    if story.CurrentId!="K19-001" or not hits.has("door.K19-001.K19-002"): return fail("Door")
    await tick(56)
    mark("cross")
    key = "move_forward"
    Input.action_press(key)
    for i in 240:
        if levels.Current.Id=="K19-002": break
        await physics_frame
    Input.action_release(key)
    key = ""
    await tick(3)
    if story.CurrentId!="K19-002" or levels.Current.Id!="K19-002": return fail("Crossing")
    mark("cabin")
    await walk("move_forward",2.6)
    if "--reverse" in OS.get_cmdline_user_args():
        await tick(22)
        var held = view.SourcePose.origin.z
        await tick(55)
        if abs(view.SourcePose.origin.z-held) > .01: return fail("Stationary drift")
        await walk("move_back",.8)
        if view.SourcePose.origin.z-held < .65: return fail("Reverse")
        await walk("move_forward",.8)
        if abs(view.SourcePose.origin.z-held) > .1: return fail("Resume")
        print("PASS hold, reverse, resume")
    await walk("move_forward",1.5,12,0)
    await walk("move_forward",1.5,-12,0)
    await walk("move_forward",1.35)
    # 旧版到这里已能隔着两米开门。验证按键本身也被限制。
    var next_door = levels.get_node("RuntimeRoot/RestCabin/Exit/Forward/Hatch")
    await press()
    if next_door.HasStarted: return fail("Early exit interaction")
    mark("last_bunks")
    await walk("move_forward",1.31)
    await tick(16)
    while view.AisleLag > .06: await process_frame
    await tick(40)
    if player.global_position.z > -12.2 or exit_prompt_distance < 0: return fail("Missing exit prompt")
    if not main.get_node("InteractionHud/Prompt").visible: return fail("Exit prompt vanished")
    if hits!=["hospital.hatch_appeared","door.K19-001.K19-002","cross.K19-002"]: return fail(str(hits))
    process_frame.disconnect(trace)
    if record_dir: RenderingServer.frame_post_draw.disconnect(record)
    finish_capture()
    if log_file: log_file.close()
    await press()
    if not next_door.HasStarted or story.CurrentId!="K19-002": return fail("Exit interaction")
    print("PASS K19 001 -> 002 ",hits," last ",view.ShownSeq)
    quit()
