@tool
## 为剧情资源的 Inspector 字段添加中文悬浮说明，卸载时还原原有提示。
extends EditorPlugin

const TIPS = {
    "StoryNode": {
        "Id": "剧情节点的唯一编号，与剧本编号一致，例如 K19-001。",
        "Title": "剧情名称，显示在调试面板中。",
        "EntryLevel": "启动或调试跳转到此节点时使用的关卡 ID。",
        "Outfit": "交互时右手的服装。Army 为军装，Hospital 为病号服。蓝火由 blue_fire 标记决定。",
        "ReturnVia": "仅在当前剧情节点允许往返的门，填出口所属关卡 ID。留空保持单向通行。",
        "KeepPose": "切换同一房间的不同变体时保留玩家相对房间的位置和朝向。",
        "CardText": "显示期间暂停玩家操作。可配合定时演出或用作结局字幕。",
        "Background": "字幕卡的背景。Scene 保留场景，Black 或 White 用于切黑或切白。",
        "OnEnter": "进入这个剧情节点时，按列表顺序发起动作。",
        "Reactions": "收到事件后，依次执行所有符合条件的规则，保持在当前剧情节点。",
        "Transitions": "执行完 Reactions 后，按顺序检查跳转规则。只执行第一条符合条件的规则。",
        "Ending": "勾选后，此节点为结局，进入后停止处理后续剧情事件。",
    },
    "StoryRule": {
        "Trigger": "选择触发这条规则的事件。例如 ItemRead 表示读完并收起物品时触发。",
        "Sources": "触发事件的来源 ID。匹配任意一个即可，留空接受所有来源。跨门事件填写目标关卡 ID。",
        "Match": "只影响 Conditions。All 要求全部满足，Any 只需满足一项。不会改变 Sources 的匹配方式。",
        "Conditions": "触发规则需要满足的额外条件。留空表示没有额外限制。",
        "Once": "勾选后，这条响应规则在本次剧情节点内只执行一次。",
        "Actions": "规则触发后，按列表顺序发起这些动作。",
        "NextNode": "跳转到的剧情节点 ID。只用于 Transitions，普通响应留空。",
    },
    "StoryAction": {
        "Kind": "选择要执行的动作，例如显示字幕、设置标记或解锁舱门。",
        "Key": "字幕填正文，门操作填出口所在关卡 ID，其他动作填标记、演出、事件或计时器名称。",
        "DoorScene": "换门时使用的场景。拖入带 SwingDoor 脚本的门，例如 Hatch.tscn。",
        "HandTexture": "ShowLeftHand 使用的透明贴图，例如 L_Army_GG。动作结束后自动收起左手。",
        "Seconds": "计时器、模拟演出或左手动作的总秒数。PlaySequence 填 0 时由外部发送完成事件。",
    },
    "StoryCondition": {
        "Kind": "选择要检查的状态，例如剧情标记、持有物品、访问过的节点、事件或阅读记录。",
        "Key": "要检查的标记名或 ID。例如检查通知单是否已读时填 hospital.medical_notice。",
        "Expected": "勾选表示要求该状态成立，取消勾选表示要求它不成立。",
    },
    "StoryDirector": {
        "Nodes": "本次游戏可用的剧情节点。启动时选取入口关卡匹配的第一个节点。",
    },
}

func _enter_tree() -> void:
    get_tree().node_added.connect(_added)
    for row in EditorInterface.get_inspector().find_children("*", "EditorProperty", true, false):
        _added(row)

func _exit_tree() -> void:
    get_tree().node_added.disconnect(_added)
    for tip in get_tree().get_nodes_in_group(&"_k19_story_tip"):
        tip.tooltip_text = tip.get_meta(&"_k19_previous_tip", "")
        tip.remove_meta(&"_k19_previous_tip")
        tip.remove_from_group(&"_k19_story_tip")

func _added(node: Node) -> void:
    if node is EditorProperty:
        # 等待属性行完成初始化再查找字段。延迟期间该行可能被重建，所以只传实例 ID。
        _attach.call_deferred(node.get_instance_id())

func _attach(id: int) -> void:
    var row := instance_from_id(id) as EditorProperty
    if not is_instance_valid(row) or not row.is_inside_tree():
        return
    var obj := row.get_edited_object()
    if not is_instance_valid(obj):
        return
    var script: Script = obj.get_script()
    if not script or script.resource_path.get_base_dir() != "res://Story":
        return
    var tips: Dictionary = TIPS.get(script.resource_path.get_file().get_basename(), {})
    var text: String = tips.get(row.get_edited_property(), "")
    if text.is_empty():
        return
    # Godot 4.7 的第一个 HBox 包含字段名，将提示挂在这里，保留右侧控件的原有提示。
    var field := row.get_child(0, true) as HBoxContainer
    if field == null or field.has_meta(&"_k19_previous_tip"):
        return
    field.set_meta(&"_k19_previous_tip", field.tooltip_text)
    field.add_to_group(&"_k19_story_tip")
    field.tooltip_text = text
