# K19 剧情节点

[剧情路线](StoryGraph.md) · [字段与维护约定](NodeSchema.md) · [Figma 原画板](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=79-39)

2026-12-12 从 **Game / K19 Story/Gameplay** 整理。阿尔希波夫从医院醒来，病房门变成潜艇舱门。故事由此进入 K-19 的事故现场，部分路线延伸至 B-59。

**阅读提示**　原文逐字保留。标题取自 Frame 名称，分类和配图对应关系由整理者标注。下表及各节点的去向均按画板布局推断，尚未确认。编号用于定位，不代表播放顺序。

| 节点 | 标题 | 图数 | 推测去向 |
|---|---|---:|---|
| [K19-001](#k19-001) | 医院醒来 | 2 | [K19-002](#k19-002) |
| [K19-002](#k19-002) | 生活舱 | 1 | [K19-003](#k19-003) |
| [K19-003](#k19-003) | 指挥室 | 1 | [K19-004](#k19-004) |
| [K19-004](#k19-004) | 反应堆舱 | 1 | [K19-005](#k19-005) |
| [K19-005](#k19-005) | 主冷却系统破裂 | 2 | [K19-006](#k19-006) |
| [K19-006](#k19-006) | 无线电失联 | 1 | 广播求救 → [K19-007](#k19-007) · 命令抢修组 → [K19-008](#k19-008) |
| [K19-007](#k19-007) | 广播求救 | 1 | [K19-009](#k19-009) |
| [K19-008](#k19-008) | 命令抢修组 | 4 | [K19-010](#k19-010) |
| [K19-009](#k19-009) | 结局 C · 军事法庭 | 1 | 结局 C |
| [K19-010](#k19-010) | 逃跑还是直面 | 0 | 直面 → [K19-011](#k19-011) · 向后跑 → [K19-012](#k19-012) |
| [K19-011](#k19-011) | 直面士兵 · 反应堆舱 | 2 | [K19-013](#k19-013) |
| [K19-012](#k19-012) | 逃跑 · 辐射扩散 | 3 | [K19-014](#k19-014) |
| [K19-013](#k19-013) | 直面士兵 · 居住舱 | 2 | [K19-015](#k19-015) |
| [K19-014](#k19-014) | 结局 D · 良心的谴责和审判 | 0 | 结局 D |
| [K19-015](#k19-015) | 医院 · 愧疚与痛苦 | 2 | [K19-016](#k19-016) |
| [K19-016](#k19-016) | 葬礼 · 秘密下葬 | 1 | [K19-017](#k19-017) |
| [K19-017](#k19-017) | 回到 B-59 | 1 | [K19-018](#k19-018) |
| [K19-018](#k19-018) | B-59 · 是否发射 | 1 | 拒绝 → [K19-019](#k19-019) · 发射 → [K19-020](#k19-020) |
| [K19-019](#k19-019) | 拒绝 | 0 | [K19-021](#k19-021) |
| [K19-020](#k19-020) | 发射 | 0 | [K19-022](#k19-022) |
| [K19-021](#k19-021) | 结局 B · 病床上的蓝火 | 1 | 结局 B |
| [K19-022](#k19-022) | 结局 A · 核弹头爆炸 | 0 | 结局 A |

## K19-001

### 医院醒来

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-5) · 推测去向　[K19-002](#k19-002)

**原始设计文本**

```text
介绍时间地点人物：
角色：阿尔希波夫
环境：病床/医院
物品：
《莫斯科第六临床医院病危通知单》
黑白合影旧照片
演出：角色站起来，门变成潜水艇的制式门

*这里的【物品】可以拿起来阅读，考虑AI生成图片
```

[![K19-001 图 1　病床视角](../img/K19-001_01.jpeg)](../img/K19-001_01.jpeg) [![K19-001 图 2　病房内出现舱门](../img/K19-001_02.jpeg)](../img/K19-001_02.jpeg)

<details>
<summary>结构化数据 · K19-001</summary>

```yaml
id: "K19-001"
title: "医院醒来"
type: "introduction"
status: "draft"
figma_node_id: "82:5"
figma_text_id: "82:4"
character: "阿尔希波夫"
environments: ["病床/医院"]
items: ["《莫斯科第六临床医院病危通知单》","黑白合影旧照片"]
interaction: "物品可以拿起来阅读（原文备注）"
performance: "角色站起来，门变成潜水艇的制式门"
door: null
ending: null
images: ["../img/K19-001_01.jpeg","../img/K19-001_02.jpeg"]
figma_image_ids: ["82:84","82:87"]
transitions: [{"target":"K19-002","choice":null,"condition":null,"basis":"inferred"}]
```

</details>

## K19-002

### 生活舱

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-89) · 推测去向　[K19-003](#k19-003)

**原始设计文本**

```text
介绍时间地点人物：
角色：阿尔希波夫
环境：K19舰艇生活仓
```

[![K19-002 图 1　生活舱](../img/K19-002_01.jpeg)](../img/K19-002_01.jpeg)

<details>
<summary>结构化数据 · K19-002</summary>

```yaml
id: "K19-002"
title: "生活舱"
type: "introduction"
status: "draft"
figma_node_id: "82:89"
figma_text_id: "82:90"
character: "阿尔希波夫"
environments: ["K19舰艇生活仓"]
items: null
interaction: null
performance: null
door: null
ending: null
images: ["../img/K19-002_01.jpeg"]
figma_image_ids: ["82:93"]
transitions: [{"target":"K19-003","choice":null,"condition":null,"basis":"inferred"}]
```

</details>

## K19-003

### 指挥室

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-101) · 推测去向　[K19-004](#k19-004)

**原始设计文本**

```text
介绍时间地点人物：
角色：阿尔希波夫
环境：K19潜艇指挥室
物品：《“极地”演习绝密命令书》
```

[![K19-003 图 1　指挥室](../img/K19-003_01.png)](../img/K19-003_01.png)

<details>
<summary>结构化数据 · K19-003</summary>

```yaml
id: "K19-003"
title: "指挥室"
type: "introduction"
status: "draft"
figma_node_id: "82:101"
figma_text_id: "82:102"
character: "阿尔希波夫"
environments: ["K19潜艇指挥室"]
items: ["《“极地”演习绝密命令书》"]
interaction: null
performance: null
door: null
ending: null
images: ["../img/K19-003_01.png"]
figma_image_ids: ["82:105"]
transitions: [{"target":"K19-004","choice":null,"condition":null,"basis":"inferred"}]
```

</details>

## K19-004

### 反应堆舱

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-95) · 推测去向　[K19-005](#k19-005)

**原始设计文本**

```text
介绍时间地点人物：
角色：阿尔希波夫
环境：K19潜艇反应堆舱
```

[![K19-004 图 1　反应堆舱](../img/K19-004_01.jpeg)](../img/K19-004_01.jpeg)

<details>
<summary>结构化数据 · K19-004</summary>

```yaml
id: "K19-004"
title: "反应堆舱"
type: "introduction"
status: "draft"
figma_node_id: "82:95"
figma_text_id: "82:96"
character: "阿尔希波夫"
environments: ["K19潜艇反应堆舱"]
items: null
interaction: null
performance: null
door: null
ending: null
images: ["../img/K19-004_01.jpeg"]
figma_image_ids: ["82:99"]
transitions: [{"target":"K19-005","choice":null,"condition":null,"basis":"inferred"}]
```

</details>

## K19-005

### 主冷却系统破裂

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-6) · 推测去向　[K19-006](#k19-006)

**原始设计文本**

```text
故事冲突：主冷却系统破裂
环境：K19潜艇生活仓
环境：K19潜艇反应堆舱
```

**整理备注**　同一文本框写了两处环境。两张图的排列不能确定是否需要切换关卡。

[![K19-005 图 1　生活舱警报](../img/K19-005_01.jpeg)](../img/K19-005_01.jpeg) [![K19-005 图 2　反应堆舱异常](../img/K19-005_02.jpeg)](../img/K19-005_02.jpeg)

<details>
<summary>结构化数据 · K19-005</summary>

```yaml
id: "K19-005"
title: "主冷却系统破裂"
type: "conflict"
status: "draft"
figma_node_id: "82:6"
figma_text_id: "82:7"
character: null
environments: ["K19潜艇生活仓","K19潜艇反应堆舱"]
items: null
interaction: null
performance: null
door: null
ending: null
images: ["../img/K19-005_01.jpeg","../img/K19-005_02.jpeg"]
figma_image_ids: ["82:110","82:113"]
transitions: [{"target":"K19-006","choice":null,"condition":null,"basis":"inferred"}]
```

</details>

## K19-006

### 无线电失联

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-21) · 推测去向　广播求救 → [K19-007](#k19-007) · 命令抢修组 → [K19-008](#k19-008)

**原始设计文本**

```text
故事冲突：无线电失联
环境：K19潜艇反应堆舱
演出：文本：无法联系莫斯科！我们应该广播求救！
此处走过门是指挥室
```

**整理备注**　“过门”说明空间去向。广播求救与命令抢修组的分支具体在哪里生效，原文未定。

[![K19-006 图 1　失联时的反应堆舱](../img/K19-006_01.jpeg)](../img/K19-006_01.jpeg)

<details>
<summary>结构化数据 · K19-006</summary>

```yaml
id: "K19-006"
title: "无线电失联"
type: "choice"
status: "draft"
figma_node_id: "82:21"
figma_text_id: "82:22"
character: null
environments: ["K19潜艇反应堆舱"]
items: null
interaction: null
performance: "文本：无法联系莫斯科！我们应该广播求救！"
door: "此处走过门是指挥室"
ending: null
images: ["../img/K19-006_01.jpeg"]
figma_image_ids: ["82:115"]
transitions: [{"target":"K19-007","choice":"广播求救","condition":null,"basis":"inferred"},{"target":"K19-008","choice":"命令抢修组","condition":null,"basis":"inferred"}]
```

</details>

## K19-007

### 广播求救

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-24) · 推测去向　[K19-009](#k19-009)

**原始设计文本**

```text
重要选择：放弃保密，广播求救
环境：此门打开回到反应堆舱
交互：交互无电线设备；
演出：英语台词
```

**整理备注**　原文写的是“无电线设备”。开门返回反应堆舱是否允许重新选择，尚未确认。

[![K19-007 图 1　指挥室](../img/K19-007_01.png)](../img/K19-007_01.png)

<details>
<summary>结构化数据 · K19-007</summary>

```yaml
id: "K19-007"
title: "广播求救"
type: "action"
status: "draft"
figma_node_id: "82:24"
figma_text_id: "82:25"
character: null
environments: null
items: null
interaction: "交互无电线设备"
performance: "英语台词"
door: "此门打开回到反应堆舱"
ending: null
images: ["../img/K19-007_01.png"]
figma_image_ids: ["82:117"]
transitions: [{"target":"K19-009","choice":null,"condition":null,"basis":"inferred"}]
```

</details>

## K19-008

### 命令抢修组

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-9) · 推测去向　[K19-010](#k19-010)

**原始设计文本**

```text
重要选择：命令抢修组
环境：K19潜艇反应堆舱
交互：交互反应堆
演出：打开反应堆，士兵带着电焊设备进入反应堆
```

[![K19-008 图 1　抢修组进入](../img/K19-008_01.jpeg)](../img/K19-008_01.jpeg) [![K19-008 图 2　舱门附近](../img/K19-008_02.jpeg)](../img/K19-008_02.jpeg) [![K19-008 图 3　士兵返回](../img/K19-008_03.jpeg)](../img/K19-008_03.jpeg) [![K19-008 图 4　士兵迎面走来](../img/K19-008_04.png)](../img/K19-008_04.png)

<details>
<summary>结构化数据 · K19-008</summary>

```yaml
id: "K19-008"
title: "命令抢修组"
type: "action"
status: "draft"
figma_node_id: "82:9"
figma_text_id: "82:10"
character: null
environments: ["K19潜艇反应堆舱"]
items: null
interaction: "交互反应堆"
performance: "打开反应堆，士兵带着电焊设备进入反应堆"
door: null
ending: null
images: ["../img/K19-008_01.jpeg","../img/K19-008_02.jpeg","../img/K19-008_03.jpeg","../img/K19-008_04.png"]
figma_image_ids: ["82:123","82:126","82:129","82:132"]
transitions: [{"target":"K19-010","choice":null,"condition":null,"basis":"inferred"}]
```

</details>

## K19-009

### 结局 C · 军事法庭

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-72) · 终点　结局 C

**原始设计文本**

```text
结局C：军事法庭
场景：军事法庭
演出：各种文本再说
```

[![K19-009 图 1　军事法庭](../img/K19-009_01.jpeg)](../img/K19-009_01.jpeg)

<details>
<summary>结构化数据 · K19-009</summary>

```yaml
id: "K19-009"
title: "结局 C · 军事法庭"
type: "ending"
status: "draft"
figma_node_id: "82:72"
figma_text_id: "82:73"
character: null
environments: ["军事法庭"]
items: null
interaction: null
performance: "各种文本再说"
door: null
ending: "C"
images: ["../img/K19-009_01.jpeg"]
figma_image_ids: ["82:120"]
transitions: []
```

</details>

## K19-010

### 逃跑还是直面

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-32) · 推测去向　直面 → [K19-011](#k19-011) · 向后跑 → [K19-012](#k19-012)

**原始设计文本**

```text
重要选择：向后跑还是直面？
```

**整理备注**　原文提出两种选择，尚未说明如何判断玩家的意图。

画板右侧未放置配图。

<details>
<summary>结构化数据 · K19-010</summary>

```yaml
id: "K19-010"
title: "逃跑还是直面"
type: "choice"
status: "draft"
figma_node_id: "82:32"
figma_text_id: "82:33"
character: null
environments: null
items: null
interaction: null
performance: null
door: null
ending: null
images: []
figma_image_ids: []
transitions: [{"target":"K19-011","choice":"直面","condition":null,"basis":"inferred"},{"target":"K19-012","choice":"向后跑","condition":null,"basis":"inferred"}]
```

</details>

## K19-011

### 直面士兵 · 反应堆舱

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-80) · 推测去向　[K19-013](#k19-013)

**原始设计文本**

```text
重要选择：直面每一个人
交互：抚摸蓝火士兵；
环境：反应仓；
演出：交互辐射士兵，士兵脱下头盔，放声痛苦，随风消散；
```

[![K19-011 图 1　戴头盔的士兵](../img/K19-011_01.png)](../img/K19-011_01.png) [![K19-011 图 2　摘下头盔的士兵](../img/K19-011_02.png)](../img/K19-011_02.png)

<details>
<summary>结构化数据 · K19-011</summary>

```yaml
id: "K19-011"
title: "直面士兵 · 反应堆舱"
type: "action"
status: "draft"
figma_node_id: "82:80"
figma_text_id: "82:81"
character: null
environments: ["反应仓"]
items: null
interaction: "抚摸蓝火士兵"
performance: "交互辐射士兵，士兵脱下头盔，放声痛苦，随风消散"
door: null
ending: null
images: ["../img/K19-011_01.png","../img/K19-011_02.png"]
figma_image_ids: ["82:134","82:137"]
transitions: [{"target":"K19-013","choice":null,"condition":null,"basis":"inferred"}]
```

</details>

## K19-012

### 逃跑 · 辐射扩散

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-35) · 推测去向　[K19-014](#k19-014)

**原始设计文本**

```text
重要选择：跑辐射扩散
```

**整理备注**　右侧三张图依次对应三个位置。文字没有指定切换时机。

[![K19-012 图 1　反应堆舱](../img/K19-012_01.png)](../img/K19-012_01.png) [![K19-012 图 2　居住舱](../img/K19-012_02.jpeg)](../img/K19-012_02.jpeg) [![K19-012 图 3　指挥室](../img/K19-012_03.jpeg)](../img/K19-012_03.jpeg)

<details>
<summary>结构化数据 · K19-012</summary>

```yaml
id: "K19-012"
title: "逃跑 · 辐射扩散"
type: "action"
status: "draft"
figma_node_id: "82:35"
figma_text_id: "82:36"
character: null
environments: null
items: null
interaction: null
performance: null
door: null
ending: null
images: ["../img/K19-012_01.png","../img/K19-012_02.jpeg","../img/K19-012_03.jpeg"]
figma_image_ids: ["82:145","82:147","82:152"]
transitions: [{"target":"K19-014","choice":null,"condition":null,"basis":"inferred"}]
```

</details>

## K19-013

### 直面士兵 · 居住舱

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-18) · 推测去向　[K19-015](#k19-015)

**原始设计文本**

```text
重要选择：直面每一个人
交互：抚摸蓝火士兵；
环境：居住舱；
演出：交互辐射士兵，士兵脱下头盔，放声痛苦，随风消散；
```

[![K19-013 图 1　居住舱的蓝火士兵](../img/K19-013_01.jpeg)](../img/K19-013_01.jpeg) [![K19-013 图 2　摘下头盔的士兵](../img/K19-013_02.jpeg)](../img/K19-013_02.jpeg)

<details>
<summary>结构化数据 · K19-013</summary>

```yaml
id: "K19-013"
title: "直面士兵 · 居住舱"
type: "action"
status: "draft"
figma_node_id: "82:18"
figma_text_id: "82:19"
character: null
environments: ["居住舱"]
items: null
interaction: "抚摸蓝火士兵"
performance: "交互辐射士兵，士兵脱下头盔，放声痛苦，随风消散"
door: null
ending: null
images: ["../img/K19-013_01.jpeg","../img/K19-013_02.jpeg"]
figma_image_ids: ["82:140","82:143"]
transitions: [{"target":"K19-015","choice":null,"condition":null,"basis":"inferred"}]
```

</details>

## K19-014

### 结局 D · 良心的谴责和审判

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-41) · 终点　结局 D

**原始设计文本**

```text
结局D：良心的谴责和审判

“1961年7月，K-19号潜艇成功获救。全艇无人死亡。”
“但有些门一旦关上，就再也没有人能走出来了。”
```

**整理备注**　引号内文字属于结局文案，不能直接作为历史资料引用。

画板右侧未放置配图。

<details>
<summary>结构化数据 · K19-014</summary>

```yaml
id: "K19-014"
title: "结局 D · 良心的谴责和审判"
type: "ending"
status: "draft"
figma_node_id: "82:41"
figma_text_id: "82:42"
character: null
environments: null
items: null
interaction: null
performance: null
door: null
ending: "D"
images: []
figma_image_ids: []
transitions: []
```

</details>

## K19-015

### 医院 · 愧疚与痛苦

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-44) · 推测去向　[K19-016](#k19-016)

**原始设计文本**

```text
医院：愧疚和痛苦伴我一生
```

[![K19-015 图 1　病房](../img/K19-015_01.jpeg)](../img/K19-015_01.jpeg) [![K19-015 图 2　窗边的士兵](../img/K19-015_02.jpeg)](../img/K19-015_02.jpeg)

<details>
<summary>结构化数据 · K19-015</summary>

```yaml
id: "K19-015"
title: "医院 · 愧疚与痛苦"
type: "narrative"
status: "draft"
figma_node_id: "82:44"
figma_text_id: "82:45"
character: null
environments: ["医院"]
items: null
interaction: null
performance: null
door: null
ending: null
images: ["../img/K19-015_01.jpeg","../img/K19-015_02.jpeg"]
figma_image_ids: ["82:149","82:155"]
transitions: [{"target":"K19-016","choice":null,"condition":null,"basis":"inferred"}]
```

</details>

## K19-016

### 葬礼 · 秘密下葬

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-47) · 推测去向　[K19-017](#k19-017)

**原始设计文本**

```text
葬礼：同僚秘密下葬
```

[![K19-016 图 1　葬礼](../img/K19-016_01.jpeg)](../img/K19-016_01.jpeg)

<details>
<summary>结构化数据 · K19-016</summary>

```yaml
id: "K19-016"
title: "葬礼 · 秘密下葬"
type: "narrative"
status: "draft"
figma_node_id: "82:47"
figma_text_id: "82:48"
character: null
environments: null
items: null
interaction: null
performance: null
door: null
ending: null
images: ["../img/K19-016_01.jpeg"]
figma_image_ids: ["82:158"]
transitions: [{"target":"K19-017","choice":null,"condition":null,"basis":"inferred"}]
```

</details>

## K19-017

### 回到 B-59

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-50) · 推测去向　[K19-018](#k19-018)

**原始设计文本**

```text
回到潜艇：B59
```

[![K19-017 图 1　B-59 指挥室](../img/K19-017_01.png)](../img/K19-017_01.png)

<details>
<summary>结构化数据 · K19-017</summary>

```yaml
id: "K19-017"
title: "回到 B-59"
type: "narrative"
status: "draft"
figma_node_id: "82:50"
figma_text_id: "82:51"
character: null
environments: ["潜艇B59"]
items: null
interaction: null
performance: null
door: null
ending: null
images: ["../img/K19-017_01.png"]
figma_image_ids: ["82:160"]
transitions: [{"target":"K19-018","choice":null,"condition":null,"basis":"inferred"}]
```

</details>

## K19-018

### B-59 · 是否发射

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-56) · 推测去向　拒绝 → [K19-019](#k19-019) · 发射 → [K19-020](#k19-020)

**原始设计文本**

```text
潜艇B59：紧急情况，是否发射
```

**整理备注**　绿色与红色按钮分别记录在 019 和 020。两个节点是否共用同一个场景，原文未定。

[![K19-018 图 1　按钮与士兵](../img/K19-018_01.jpeg)](../img/K19-018_01.jpeg)

<details>
<summary>结构化数据 · K19-018</summary>

```yaml
id: "K19-018"
title: "B-59 · 是否发射"
type: "choice"
status: "draft"
figma_node_id: "82:56"
figma_text_id: "82:57"
character: null
environments: ["潜艇B59"]
items: null
interaction: null
performance: null
door: null
ending: null
images: ["../img/K19-018_01.jpeg"]
figma_image_ids: ["82:168"]
transitions: [{"target":"K19-019","choice":"拒绝","condition":null,"basis":"inferred"},{"target":"K19-020","choice":"发射","condition":null,"basis":"inferred"}]
```

</details>

## K19-019

### 拒绝

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-59) · 推测去向　[K19-021](#k19-021)

**原始设计文本**

```text
重要选择：拒绝
环境：B59指挥室
交互：绿色按钮
```

画板右侧未放置配图。

<details>
<summary>结构化数据 · K19-019</summary>

```yaml
id: "K19-019"
title: "拒绝"
type: "action"
status: "draft"
figma_node_id: "82:59"
figma_text_id: "82:60"
character: null
environments: ["B59指挥室"]
items: null
interaction: "绿色按钮"
performance: null
door: null
ending: null
images: []
figma_image_ids: []
transitions: [{"target":"K19-021","choice":null,"condition":null,"basis":"inferred"}]
```

</details>

## K19-020

### 发射

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-62) · 推测去向　[K19-022](#k19-022)

**原始设计文本**

```text
重要选择：发射
环境：B59指挥室
交互：红色按钮
```

画板右侧未放置配图。

<details>
<summary>结构化数据 · K19-020</summary>

```yaml
id: "K19-020"
title: "发射"
type: "action"
status: "draft"
figma_node_id: "82:62"
figma_text_id: "82:63"
character: null
environments: ["B59指挥室"]
items: null
interaction: "红色按钮"
performance: null
door: null
ending: null
images: []
figma_image_ids: []
transitions: [{"target":"K19-022","choice":null,"condition":null,"basis":"inferred"}]
```

</details>

## K19-021

### 结局 B · 病床上的蓝火

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-68) · 终点　结局 B

**原始设计文本**

```text
结局B：病床
手上燃起了蓝色的火焰
```

**整理备注**　画板复用了 001 的首张图。手上燃起蓝火的效果仅见于文字。

[![K19-021 图 1　病床视角](../img/K19-021_01.jpeg)](../img/K19-021_01.jpeg)

<details>
<summary>结构化数据 · K19-021</summary>

```yaml
id: "K19-021"
title: "结局 B · 病床上的蓝火"
type: "ending"
status: "draft"
figma_node_id: "82:68"
figma_text_id: "82:69"
character: null
environments: ["病床"]
items: null
interaction: null
performance: null
door: null
ending: "B"
images: ["../img/K19-021_01.jpeg"]
figma_image_ids: ["82:165"]
transitions: []
```

</details>

## K19-022

### 结局 A · 核弹头爆炸

[Figma 原节点](https://www.figma.com/design/F1OquRPFNYCtekTPQgyYWB/Projects-Design?node-id=82-65) · 终点　结局 A

**原始设计文本**

```text
结局A：核弹头爆炸
```

画板右侧未放置配图。

<details>
<summary>结构化数据 · K19-022</summary>

```yaml
id: "K19-022"
title: "结局 A · 核弹头爆炸"
type: "ending"
status: "draft"
figma_node_id: "82:65"
figma_text_id: "82:66"
character: null
environments: null
items: null
interaction: null
performance: null
door: null
ending: "A"
images: []
figma_image_ids: []
transitions: []
```

</details>
