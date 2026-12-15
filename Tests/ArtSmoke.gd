extends SceneTree
var failed=false
func _initialize(): run.call_deferred()
func frames(n):
    for i in n: await physics_frame
func check(ok, desc):
    if not ok:
        failed=true
        push_error(desc)
func press():
    var key=InputEventKey.new()
    key.keycode=KEY_E
    key.physical_keycode=KEY_E
    key.pressed=true
    root.push_input(key,true)
    key.pressed=false
    root.push_input(key,true)
func run():
    var main=load("res://Scenes/Main.tscn").instantiate()
    root.add_child(main)
    var m=main.get_node("LevelManager")
    var player=main.get_node("Player")
    var story=main.get_node("StoryDirector")
    var rt=m.get_node("RuntimeRoot")
    await frames(12)
    check(rt.get_child_count()==4,"Expected four linked rooms")
    for i in 3:
        check(rt.get_child(i).get_node("Exit").global_transform.is_equal_approx(rt.get_child(i+1).get_node("EntrySocket").global_transform),"Misaligned threshold")
    for i in [2,3]:
        check(rt.get_child(i).has_node("EntrySocket/Surround/SideSealBody") and not rt.get_child(i).has_node("EntrySocket/Cap"), "Missing entry surrounds or duplicate hatch")
    for id in ["003","004","005","009","016","017"]:
        check(story.RestartAt("K19-"+id),"Cannot load "+id)
        await frames(25)
        print(id, " ", m.Current.Id, " ", player.position)
        check(player.is_on_floor(),"Spawn misses floor "+id)
        if id=="005":
            check(rt.get_node("ReactorRoom/SpawnPoints/Breach").get_child_count()==1,"Missing glow")
            check(rt.get_node("ReactorRoom/SpawnPoints/Leak").get_child_count()==1,"Missing steam")
        if DisplayServer.get_name()!="headless":
            for j in 5:await RenderingServer.frame_post_draw
            var img=root.get_texture().get_image()
            img.save_png("res://.godot/art_"+id+".png")
    if DisplayServer.get_name()=="headless":
        story.RestartAt("K19-002")
        await frames(10)
        for i in [1,2]:
            var exit_node=rt.get_child(i).get_node("Exit")
            Input.action_press("move_forward")
            for step in 240:
                await physics_frame
                if exit_node.to_local(player.global_position).z < 1.53:break
            Input.action_release("move_forward")
            await frames(4)
            press()
            await frames(60)
            Input.action_press("move_forward")
            await frames(56)
            Input.action_release("move_forward")
            await frames(3)
            print("walk ",player.position," ",story.CurrentId)
            check(m.CurrentIndex==i+1 and story.CurrentId==m.Current.Id,"Crossing failed from room "+str(i))
    print("Art smoke ", "FAIL" if failed else "PASS")
    quit(1 if failed else 0)
