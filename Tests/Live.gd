extends SceneTree
# 使用实际三维渲染，需启动 bridge.py 并设置 K19_LIVE_PORT。按真实时钟记录。
var main
var view
var player
var levels
var story
var begin
var first_frame
var demo_clock=OS.get_environment("K19_DEMO_CLOCK")=="30"

# 演示模式逐帧记录引擎时间；普通录制仍然使用真实时钟。
func clock_ms():
    if demo_clock: return roundi((Engine.get_process_frames()-first_frame)*1000.0/30.0)
    return Time.get_ticks_msec()-begin

var ending=OS.get_environment("K19_ENDING")
var phase="start"
var key=""
var hits=[]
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

func look(yaw, pitch, seconds):
    var n = int(60 * seconds)
    var before = 0.0
    for i in n:
        var f = smoothstep(0.,1.,float(i+1)/n)
        player.Turn(Vector2(yaw,pitch)*(f-before))
        before = f
        await physics_frame

func advance_to(id, action=""):
    if action: Input.action_press(action)
    for i in 1250:
        if story.CurrentId == id: break
        await physics_frame
    if action: Input.action_release(action)
    await tick(4)
    mark(id)
    if story.CurrentId != id: fail("Expected "+id)

func approach(target, distance):
    var marker = levels.get_node("RuntimeRoot/"+target+"/Exit")
    if OS.get_environment("K19_PROBE")=="1" and story.CurrentId in ["K19-011","K19-013"]:
        await walk("move_forward",1.30)
        mark("hold")
        await tick(60)
        await walk("move_back",.56)
        mark("back")
        await tick(42)
        await walk("move_forward",.56)
        mark("repeat")
        await tick(42)
    await walk("move_forward",abs(marker.to_local(player.global_position).z)-distance)
    await tick(40)
    mark(target)
    var before = player.global_position
    await press()
    await tick(68)
    if story.CurrentId in ["K19-011","K19-013","K19-015","K19-016"]:
        if before.distance_to(player.global_position)>.005: return fail("Hatch displaced player")
        if view.DoorAngle<89.: return fail("Hatch did not open away")

func mark(n):
    phase=n
    print("K19 ", n," ", story.CurrentId," ",levels.Current.Id," ",player.global_position, " ",main.get_node("InteractionHud/Prompt").text," t=",clock_ms())

func run():

    if ending.is_empty(): ending="C"
    main = load("res://Scenes/Main.tscn").instantiate()
    player = main.get_node("Player")
    player.ScriptedInput = true
    var mouse_before = Input.mouse_mode

    root.add_child(main)
    if Input.mouse_mode != mouse_before or player.is_processing_unhandled_input():
        return fail("Input isolation")
    view = main.get_node_or_null("NeuralView")
    begin = Time.get_ticks_msec()
    first_frame=Engine.get_process_frames()
    story = main.get_node("StoryDirector")
    levels = main.get_node("LevelManager")
    var check = "--check-orders" in OS.get_cmdline_user_args()
    if view and not check: setup()
    story.LingBotEventRequested.connect(func(id): hits.append(id))
    player.get_node("InteractionController").Triggered.connect(func(a):
        if a.Id.begins_with("door."): hits.append(a.Id))
    levels.DoorCrossed.connect(func(id): hits.append("cross."+id))
    mark("start")
    # 仅在分支展示模式使用工程自带的场景重开接口，普通试玩与完整录像从病房开始。
    if OS.get_environment("K19_PREVIEW")=="1":
        if ending=="B":
            story.RestartAt("K19-010")
            await tick(120)
            await face_route()
        elif ending=="A":
            story.RestartAt("K19-017")
            await tick(90)
            await bridge_choice(ending)
        elif ending=="D":
            story.RestartAt("K19-010")
            await tick(120)
            await escape_route()
        else:
            return fail("Preview expects A, B or D")
        await finish_ending()
        return
    await tick(205)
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
    await tick(64)
    await press()
    if not player.Reading or not story.HasItem("hospital.medical_notice"): return fail("Notice")
    mark("read")
    await tick(300)
    await press()
    if not story.HasFlag("hospital.door_changed"): return fail("Hatch")
    mark("hatch")
    if true:
        await tick(35)
        await press()
        if not player.Reading or not story.HasItem("hospital.old_photo"): return fail("Photo")
        mark("photo")
        await tick(300)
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
    await tick(64)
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
    if next_door.HasStarted: return fail("Early exit interaction")
    mark("last_bunks")
    await walk("move_forward",1.31)
    await tick(16)
    if view:
        for i in 600:
            if view.Failed: return fail("Connection failed")
            if view.AisleLag<=.06: break
            await process_frame
        if view.AisleLag>.06: return fail("Late cabin")
    await tick(40)
    if player.global_position.z > -12.2: return fail("Missing exit prompt")
    if not main.get_node("InteractionHud/Prompt").visible: return fail("Exit prompt vanished")
    if hits!=["hospital.hatch_appeared","door.K19-001.K19-002","cross.K19-002"]: return fail(str(hits))
    await press()
    if not next_door.HasStarted: return fail("Cabin exit")
    await tick(65)
    await advance_to("K19-003","move_forward")
    await walk("move_forward",1.3)
    await walk("move_left",player.global_position.x)
    await walk("move_forward",3.18)
    await look(-51,26,1.7)
    mark("orders")
    await tick(75)
    await press()
    if not player.Reading: return fail("Orders")
    await tick(420)
    await press()
    if not story.HasRead("command.orders") or player.Reading: return fail("Orders not closed")
    await look(51,-26,1.8)
    await approach("CommandRoom",1.04)
    await advance_to("K19-004","move_forward")
    if check:
        if view.Failed or not story.HasRead("command.orders"): return fail("Missing state")
        print("PASS orders and crossing")
        quit()
        return
    await walk("move_forward",2.3)
    await look(25,3,1.4)
    await look(-25,-3,1.45)
    await advance_to("K19-005","move_forward")
    await advance_to("K19-006")
    if ending=="C":
        await radio_route()
    else:
        await look(18,4,1.1)
        await look(-18,-4,.9)
        await walk("move_forward",1.45)
        await tick(55)
        mark("repair")
        await press()
        await advance_to("K19-008")
        await advance_to("K19-010")
        await tick(100)
        if ending=="D":
            await escape_route()
        else:
            await face_route()
    await finish_ending()

var socket = StreamPeerTCP.new()
var out_task = -1
var last = -100
var status
var keys = {}
var last_e = -500
var timer = -200
var telemetry
var count_frames = 0
func setup():
    var overlay=CanvasLayer.new()
    overlay.layer=120
    main.add_child(overlay)
    overlay.visible=false
    var band=ColorRect.new()
    band.color=Color("06151de8")
    band.size=Vector2(root.size.x,42)
    overlay.add_child(band)
    status=Label.new()
    status.position=Vector2(16,8)
    status.add_theme_font_size_override("font_size",17)
    status.add_theme_color_override("font_color",Color("ddf5ee"))
    overlay.add_child(status)
    var x=root.size.x-230
    for k in ["W","A","S","D","E"]:
        var box=ColorRect.new()
        box.size=Vector2(37,28)
        box.position=Vector2(x,7)
        overlay.add_child(box)
        var lab=Label.new()
        lab.size=box.size
        lab.horizontal_alignment=HORIZONTAL_ALIGNMENT_CENTER
        lab.vertical_alignment=VERTICAL_ALIGNMENT_CENTER
        lab.text=k
        lab.add_theme_font_size_override("font_size",17)
        box.add_child(lab)
        keys[k]=box
        x+=43
    var notice=main.get_node("InteractionHud/Notice")
    notice.position.y=55
    telemetry=FileAccess.open(OS.get_environment("K19_TRACE"),FileAccess.WRITE)
    telemetry.store_line("ms,node,level,fps,seq,chunk_ms,last_live_ms,poses,key,yaw,view,pitch,door_z,real_ms,incoming,walk_m,model_m,leaf_deg,player_z")
    if socket.connect_to_host("127.0.0.1",int(OS.get_environment("K19_VIDEO_PORT"))) != OK: return fail("Encoder")
    process_frame.connect(metrics)
    RenderingServer.frame_post_draw.connect(send_frame)

# 仅在线固定步长录制使用这一组提前量。记录真实墙钟，慢链路只减慢采集，
# 不向试玩进程注入延时。每个标记表示该时刻前应收到的最后一个序号。
var online=OS.get_environment("K19_ONLINE_B")=="1"
var milestones=[[22000,11],[35000,19],[60000,25],[75000,29],[85000,35],
    [95000,39],[102000,42],[109000,49],[122000,55],[134000,60],
    [149000,64],[157000,67],[169000,70]]
func metrics():
    var t=clock_ms()
    if view.Failed or t>340000: return fail("Timeout or connection failure")
    if online and demo_clock and not milestones.is_empty() and t>=milestones[0][0]:
        if view.LiveSeq<milestones[0][1]:
            OS.delay_msec(650)
        else:
            milestones.pop_front()
    if key=="E": last_e=t
    var action=""
    for pair in [["W","move_forward"],["A","move_left"],["S","move_back"],["D","move_right"],["E","interact"]]:
        var held=t-last_e<220 if pair[0]=="E" else Input.is_action_pressed(pair[1])
        keys[pair[0]].color=Color("007d73") if held else Color("273842")
        if held: action+=pair[0]
    if t-timer<0: return
    timer=t
    var mode="GODOT"
    var n=0
    if view.RoomVisible:
        mode="BANK" if OS.get_environment("K19_REPLAY")=="1" else "LINGBOT"
        n=view.TrackSize
    elif view.Showing:
        if levels.Current.Id=="K19-001" and view.WardTrack!="": mode="WARD BANK"
        elif levels.Current.Id=="K19-002":
            mode="PREFETCH" if view.Prefetched else "LINGBOT"
            n=view.Prepared
        else: mode="HYBRID"
    var fps=Engine.get_frames_per_second()
    var gen="--" if view.ChunkMs<=0 or mode in ["WARD BANK","GODOT"] else str(view.ChunkMs)
    var newest="--" if view.LiveMs==0 else str(view.LiveMs)
    status.text="%02d:%02d    %s    %s    %d FPS    CHUNK %s ms    LATEST GEN %s ms    BUF %d    SCRIPT" % [int(t/60000),int(t/1000)%60,story.CurrentId,mode,fps,gen,newest,n]
    telemetry.store_line("%d,%s,%s,%d,%d,%d,%d,%d,%s,%.3f,%s"%[t,story.CurrentId,levels.Current.Id,fps,view.ShownSeq,view.ChunkMs,view.LiveMs,n,action,player.rotation_degrees.y,mode]+",%.3f,%.4f,%d,%d"%[view.ViewPitch,view.DoorZ,Time.get_ticks_msec()-begin,view.LiveSeq]+",%.4f,%.4f,%.3f,%.5f"%[view.WalkZ,view.SampleZ,view.DoorAngle,player.global_position.z])

func finish_send():
    if out_task>=0:
        WorkerThreadPool.wait_for_task_completion(out_task)
        out_task=-1

func send_frame():
    var ms=clock_ms()
    if ms-last<27: return
    if not demo_clock and out_task>=0 and not WorkerThreadPool.is_task_completed(out_task): return
    finish_send()
    socket.poll()
    if socket.get_status()==StreamPeerTCP.STATUS_CONNECTING: return
    if socket.get_status()!=StreamPeerTCP.STATUS_CONNECTED: return fail("Encoder connection lost")
    var img=root.get_texture().get_image()
    last=ms
    count_frames+=1
    out_task=WorkerThreadPool.add_task(func():
        var data=img.get_data()
        socket.put_32(ms)
        socket.put_32(data.size())
        socket.put_data(data))


func radio_route():
    await look(-48,5,1.8)
    await tick(95)
    await look(-132,-5,3)
    await approach("CommandRoom",1.02)
    await walk("move_forward",5.04)
    await look(61,15,1.9)
    await tick(130)
    mark("radio")
    await press()
    await advance_to("K19-007")
    await advance_to("K19-009")

func escape_route():
    await advance_to("K19-012","move_back")
    await tick(95)
    await approach("RestCabin",1.35)
    await advance_to("K19-014","move_forward")

func bridge_choice(choice):
    await advance_to("K19-018","move_forward")
    await tick(160)
    await walk("move_right" if choice=="A" else "move_left",.54)
    await walk("move_forward",2.51)
    mark("button")
    await tick(110)
    await press()
    await advance_to("K19-020" if choice=="A" else "K19-019")
    await advance_to("K19-022" if choice=="A" else "K19-021")

func finish_ending():
    await tick(530)
    if not main.get_node("InteractionHud/Card/Restart").is_visible_in_tree(): return fail("No ending")
    print("PASS ending ",ending," ",clock_ms())
    if view:
        RenderingServer.frame_post_draw.disconnect(send_frame)
        process_frame.disconnect(metrics)
        finish_send()
        socket.disconnect_from_host()
        telemetry.close()
        print("CAPTURED ",count_frames," ",last)
    quit()


func face_route():
    await walk("move_forward",5.35)
    mark("reach")
    await tick(78)
    await press()
    await advance_to("K19-011")
    await tick(227)
    await approach("ReactorRoom",1.90)
    await advance_to("K19-013","move_forward")
    await walk("move_forward",4.78)
    await look(-8,6,.8)
    mark("touch")
    await tick(60)
    await press()
    if not story.HasFlag("blue_fire"): return fail("No blue fire")
    await tick(165)
    await look(8,-6,.9)
    await approach("RestCabin",1.90)
    await advance_to("K19-015","move_forward")
    await look(-15,1,1.5)
    await tick(120)
    await look(15,-1,1.6)
    await approach("Hospital",1.90)
    await advance_to("K19-016","move_forward")
    await walk("move_forward",3.8)
    await look(15,4,1.4)
    await tick(120)
    await look(-15,-4,1.5)
    await approach("MemorialVault",1.90)
    await advance_to("K19-017","move_forward")
    await bridge_choice(ending)
