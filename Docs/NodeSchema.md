# K19 节点字段与维护约定

[剧情节点](Story.md) · [路线图](StoryGraph.md) · [Figma 来源](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=79-39)

## 如何读取

1. 在 `Story.md` 中按正则 `^## (K19-[0-9]{3})$` 划分节点。ID 永久保留，标题可修改。
2. 每节有一个 `text` 代码块，保存 Figma 文本层的原文，包括换行、错别字、台词和未完成的备注。需要引用时读这一块。
3. 每节的折叠区内有一个 `yaml` 代码块。使用 YAML 1.2 安全加载器逐块读取。也可将每行在第一个冒号处分开，右侧按 JSON 解析。勿直接按逗号切分。
4. 按 `id` 建索引，沿 `transitions[].target` 查找后继。不要按编号递增或根据文件排列自动跳转。

## 字段表

| 字段 | 值 | 解释 |
|---|---|---|
| `id` / `title` | 字符串 | Frame 名称中的节点编号和标题 |
| `figma_node_id` / `figma_text_id` | 字符串 | Figma Frame 与内部文本层的 ID，保留冒号 |
| `type` | 字符串 | 整理者归类，见下表 |
| `status` | 字符串 | 本次统一为 `draft`，表示结构化记录待团队核对 |
| `character` | 字符串或 null | 文本框明确写出的角色，不跨节点补全 |
| `environments` | 字符串数组或 null | 原文提到的场所，按出现顺序排列。多个场所不代表多个关卡 |
| `items` | 字符串数组或 null | 原文列出的物品 |
| `interaction` / `performance` | 字符串或 null | 交互与演出提示。未定稿备注也保留 |
| `door` | 字符串或 null | 关于门通向何处的文字。空间连接与剧情分支分别记录 |
| `ending` | A、B、C、D 或 null | 原文结局字母 |
| `images` | 路径数组 | 相对 Story.md 所在目录的路径，按 Frame 右侧从上到下排列 |
| `figma_image_ids` | 字符串数组 | 与 images 同序的 Figma 图片图层 ID |
| `transitions` | 对象数组 | 后继节点列表。结局用空数组 |

| type | 用途 |
|---|---|
| `introduction` | 介绍人物和环境 |
| `conflict` | 事故或冲突 |
| `choice` | 可能产生分支的节点 |
| `action` | 选择后的行为或交互 |
| `narrative` | 叙事过渡 |
| `ending` | 结局 |

## 分支如何解释

每个后继包含 `target`（目标 ID）、`choice`（选择标签，普通顺接为 null）、`condition`（实际触发条件）和 `basis`（依据）。

- `inferred` 表示从排版与上下文推断。团队明确认可某条连接后，可将该条改为 `confirmed`。
- `condition: null` 表示触发条件未知，不能当作自动跳转。其他字段的 null 同样表示来源未写明。
- `images: []` 表示画板没有对应配图，不限制游戏中该节点的画面。配图顺序不规定演出时序。

## 维护与核对

本次快照包含 22 个节点、21 条推测连接、4 个结局和 27 个配图位置。节点 010、014、019、020、022 无独立配图。不同节点可复用同一画面。仓库中的 `img/variants/` 和 `img/visual/` 分别存放备选图和独立视觉资料，未计入剧情配图。

保留原文与整理备注的边界。比如 007 的“无电线设备”和 011、013 的“放声痛苦”均按原文保存，后续校订请单独标注。尚未决定的场景模板、生成点、Prefab、时间轴和事件条件不从图像自动推导。

更新时检查 ID 唯一、目标存在、结局无后继、所有节点从入口可达，图片路径存在且与图层逐项对应。若 Figma 与已确认的剧情发生冲突，保留双方版本并标出分歧。
