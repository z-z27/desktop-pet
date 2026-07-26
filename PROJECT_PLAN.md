# AI 桌面宠物项目规划书

**项目代号：** DesktopPet  
**目标平台：** Windows 11  
**文档状态：** 可执行基线  
**当前里程碑：** M0–M5 已完成；M6 尚未开始（2026-07-26）
**主要用途：** 作为 Codex 创建仓库、实现功能、编写测试和构建发布的统一依据  
**架构原则：** 模块化单体、模型可插拔、本地行为主导、最小权限、默认保护隐私

---

## 1. 项目概述

本项目旨在构建一个运行于 Windows 11 的 AI 桌面宠物。桌宠以小型透明置顶窗口形式存在，使用 Live2D 参数、动作、表情和物理效果呈现角色，支持拖拽、有明确触发原因的移动、点击交互、文字聊天、轻量情绪与亲密度状态、对话记忆，以及云端 API 或本地模型两种 AI 推理方式。

Codex 作为项目开发代理，负责：

- 初始化仓库和工程结构
- 实现功能模块
- 编写和运行测试
- 维护架构文档
- 修复构建与测试问题
- 生成 Windows Portable ZIP
- 输出每个里程碑的变更说明与人工验收步骤

Codex 不进入桌宠运行时链路。桌宠最终运行时仅依赖自身程序、SQLite、本地资源，以及用户选择的云端 API 或本地模型服务。

---

## 2. 产品目标

### 2.1 核心目标

第一版必须实现以下闭环：

1. 用户启动桌宠。
2. 宠物以透明置顶窗口显示在 Windows 11 桌面。
3. 宠物能够播放待机、眨眼、走动、说话、开心、睡觉等动画。
4. 用户可以点击和拖拽宠物。
5. 用户可以输入文字与宠物聊天。
6. 系统可以选择 Mock、OpenAI-compatible API 或 Ollama 作为模型 Provider。
7. AI 返回文本、情绪和高层行为意图。
8. 本地程序校验 AI 输出后切换表情、动画和行为。
9. 对话与允许保存的记忆写入 SQLite。
10. 用户可以查看、删除、关闭或清空记忆。
11. 项目可以构建为 Windows 11 Portable ZIP。

### 2.2 用户价值

- 提供一个常驻桌面的陪伴型交互入口。
- 允许用户在云端模型和本地模型之间自主选择。
- 在无模型或无网络环境下仍保留基本桌宠行为。
- 通过有限记忆形成持续性和个性化。
- 不默认获得高风险系统权限。

### 2.3 成功标准

MVP 完成时，应满足：

- 在 Windows 11 上可启动、可退出、无明显窗口残留。
- 透明背景、无边框、置顶和拖拽稳定。
- 宠物透明区域尽量不阻挡桌面操作。
- Mock Provider 可以完整打通聊天、状态和动画闭环。
- OpenAI-compatible Provider 与 Ollama Provider 均可配置和测试连接。
- 非法 JSON、超时、断网和本地模型离线不会导致应用崩溃。
- 数据库迁移可重复执行，已有用户数据不会被覆盖。
- 业务逻辑具备自动化测试。
- Portable ZIP 在干净的 Windows 11 环境中可运行。

---

## 3. 非目标

MVP 不实现以下功能：

- 语音识别
- 语音合成
- 自研 2D 骨骼编辑器或自研角色渲染器
- 自动将单张图片拆分、补画并绑定为 Live2D 模型
- 多只宠物
- 换装商城
- 云端账号与同步
- 插件市场
- 自动更新
- 截图理解
- 任意文件读取
- 剪贴板监控
- 执行命令
- 控制其他应用
- 自动发送消息
- 跨平台支持
- 自动跨显示器漫游
- 向量数据库
- 多智能体系统

这些功能必须作为后续独立提案评估，不得在 MVP 开发中顺带加入。

---

## 4. 冻结的技术基线

### 4.1 主体技术栈

- Godot Engine .NET：`4.7-stable x86_64`
- Godot C# SDK：`Godot.NET.Sdk/4.7.0`
- .NET SDK：`10.0.301 x64`
- Target Framework：`net10.0`
- C# Language Version：`12.0`
- 主语言：C#
- 角色运行时：Live2D Cubism SDK for Native `5-r.5`
- Godot 集成：项目维护的 GDCubism `v0.9.1` 兼容分支/补丁，基线 commit `60e9c61ed20d08ec19b2cb80fb492ce6344927c6`
- 角色动画：Cubism 参数、Motion、Expression、Physics 和 Pose
- Godot `AnimationPlayer`：仅用于 UI、窗口或非角色组合动画
- 原生编译：MSVC v143；SCons `4.7.0` 使用仓库忽略的本地虚拟环境
- 数据库：SQLite
- SQLite 驱动：`Microsoft.Data.Sqlite 10.0.9`
- JSON：`System.Text.Json`
- HTTP：`System.Net.Http.HttpClient`
- 日志：Serilog
- 测试：xUnit v3
- 构建目标：Windows 11 Portable ZIP

### 4.2 NuGet 版本

建议中央管理以下版本：

```xml
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>

  <ItemGroup>
    <PackageVersion Include="Microsoft.Data.Sqlite" Version="10.0.9" />
    <PackageVersion Include="Microsoft.Extensions.Configuration.Json" Version="10.0.9" />
    <PackageVersion Include="Microsoft.Extensions.Configuration.Binder" Version="10.0.9" />
    <PackageVersion Include="Microsoft.Extensions.DependencyInjection" Version="10.0.9" />
    <PackageVersion Include="Microsoft.Extensions.Logging.Abstractions" Version="10.0.9" />

    <PackageVersion Include="Serilog" Version="4.4.0" />
    <PackageVersion Include="Serilog.Extensions.Logging" Version="10.0.0" />
    <PackageVersion Include="Serilog.Sinks.File" Version="7.0.0" />

    <PackageVersion Include="xunit.v3" Version="3.2.2" />
    <PackageVersion Include="xunit.runner.visualstudio" Version="3.1.5" />
    <PackageVersion Include="Microsoft.NET.Test.Sdk" Version="18.7.0" />
    <PackageVersion Include="coverlet.collector" Version="10.0.1" />
  </ItemGroup>
</Project>
```

### 4.3 版本锁定

仓库必须包含：

- `global.json`
- `Directory.Packages.props`
- `packages.lock.json`
- `RestorePackagesWithLockFile=true`
- CI 中使用 `dotnet restore --locked-mode`
- 禁止预览版 SDK、NuGet 包和 Godot 版本
- 升级 Godot、.NET 或核心依赖必须单独提交，并运行完整测试

### 4.4 Live2D 原生依赖规则

- Cubism SDK for Native 固定为 `5-r.5`；该包中 Cubism Core 在验证时报告 `6.0.1`。
- GDCubism 是非官方 GDExtension，不能视为 Live2D 官方支持组件。
- GDCubism v0.9.1 不能直接编译 Cubism Native 5-r.5；必须使用 ADR-006 记录并测试的项目兼容补丁。
- Cubism SDK、Core、官方示例模型、个人 PSD、moc3、纹理、Motion 和 Expression 不进入公共仓库。
- M2 原生构建通过明确的用户级环境变量（建议 `CUBISM_SDK_NATIVE_DIR`）读取仓库外 SDK；缺失或版本不符时停止并报告，不自动下载或安装。
- 普通 `restore/build/test` 和 M1 smoke 在没有 SDK/私人模型的干净 checkout 上仍必须通过。
- 公共发布前必须单独审核 Live2D SDK、Core、模型、美术和第三方 notices；工程文档不替代法律判断。

建议 `global.json`：

```json
{
  "sdk": {
    "version": "10.0.301",
    "rollForward": "latestPatch",
    "allowPrerelease": false
  }
}
```

---

## 5. 整体架构

项目采用模块化单体架构：

```text
Presentation
    ↓
Application
    ↓
Domain

Infrastructure 实现 Application/Domain 定义的接口
AI Providers 实现统一 IModelProvider
```

### 5.1 表现层 Presentation

职责：

- Godot 场景
- 透明窗口
- 鼠标点击与拖拽
- 宠物动画显示
- Live2D 模型、参数、动作、表情、物理和命中区域适配
- 对话气泡
- 完整聊天窗口
- 设置窗口
- 系统托盘
- 错误和状态提示

禁止：

- 直接执行 SQL
- 直接调用具体 AI Provider
- 直接解析模型 JSON
- 保存 API Key
- 实现业务规则
- 将 Live2D 参数 ID、Motion 名称或原生对象暴露给 Application/Domain/AI

### 5.2 应用层 Application

职责：

- 用例编排
- 聊天流程
- 记忆检索与写入协调
- Provider 路由
- 设置读取和修改
- 行为意图到本地行为的转换
- 事件发布
- 超时、取消和错误处理

主要服务：

- `ChatService`
- `BehaviorService`
- `MemoryService`
- `SettingsService`
- `ProviderService`
- `PetLifecycleService`

### 5.3 领域层 Domain

职责：

- 宠物状态
- 情绪
- 精力
- 亲密度
- 行为规则
- 行为优先级
- 动作权限策略
- 记忆策略
- 对话领域对象

领域层不得依赖：

- Godot 节点
- SQLite
- HTTP
- Serilog
- 操作系统 API
- 具体 Provider

### 5.4 基础设施层 Infrastructure

职责：

- SQLite
- Migration
- Repository
- 配置文件
- 日志
- Windows 凭据存储
- HTTP Client
- Provider 实现
- 文件路径
- Windows 系统集成

---

## 6. 建议仓库结构

```text
desktop-pet/
├── AGENTS.md
├── README.md
├── ROADMAP.md
├── PROJECT_PLAN.md
├── DesktopPet.sln
├── project.godot
├── global.json
├── Directory.Build.props
├── Directory.Packages.props
├── export_presets.cfg
│
├── docs/
│   ├── architecture.md
│   ├── product-requirements.md
│   ├── pet-behavior-spec.md
│   ├── pet-resource-spec.md
│   ├── ai-provider-design.md
│   ├── ai-response-protocol.md
│   ├── memory-policy.md
│   ├── security-model.md
│   ├── testing-strategy.md
│   ├── live2d-local-development.md
│   ├── marin-live2d-production-guide.md
│   ├── windows-11-m2-live2d-acceptance.md
│   └── decisions/
│       ├── ADR-001-technology-stack.md
│       ├── ADR-002-modular-monolith.md
│       ├── ADR-003-model-provider.md
│       ├── ADR-004-memory-storage.md
│       ├── ADR-005-windows-window-mode.md
│       └── ADR-006-live2d-character-runtime.md
│
├── schemas/
│   ├── pet-response.schema.json
│   ├── pet-action.schema.json
│   ├── memory-candidate.schema.json
│   ├── pet-manifest.schema.json
│   └── settings.schema.json
│
├── scenes/
│   ├── bootstrap/
│   ├── pet/
│   ├── chat/
│   ├── settings/
│   └── shared/
│
├── assets/
│   ├── pets/
│   │   └── default/
│   ├── icons/
│   ├── themes/
│   └── sounds/
│
├── src/
│   ├── Presentation/
│   ├── Application/
│   ├── Domain/
│   └── Infrastructure/
│
├── tests/
│   ├── Domain.Tests/
│   ├── Application.Tests/
│   ├── Infrastructure.Tests/
│   └── Godot.SmokeTests/
│
├── scripts/
│   ├── bootstrap.ps1
│   ├── restore.ps1
│   ├── build.ps1
│   ├── test.ps1
│   ├── build-live2d-native.ps1
│   ├── stage-live2d-local.ps1
│   ├── live2d-smoke.ps1
│   ├── run-live2d-local.ps1
│   ├── export-windows.ps1
│   └── package-portable.ps1
│
├── patches/
│   └── gdcubism-v0.9.1-cubism-native-5-r5.patch
│
└── artifacts/
    └── .gitkeep
```

---

## 7. Windows 11 窗口设计

MVP 采用宠物大小的小透明窗口，不采用全屏 Overlay。

窗口要求：

- 无边框
- 透明背景
- 始终置顶
- 可拖拽
- 可点击
- 透明区域尽量支持鼠标穿透
- 不强制抢占输入焦点
- 可通过托盘隐藏、显示和退出
- 关闭主窗口时默认最小化到托盘或按设置退出
- 禁止生成无法关闭的窗口

屏幕与多显示器规则：

- 由直接交互或经策略验证的高层意图触发移动时，宠物只在当前显示器的可工作区域内移动。
- 不进入任务栏覆盖区域。
- 不自动跨显示器漫游。
- 用户拖动到另一显示器后，以新显示器为当前显示器。
- 显示器断开后，将宠物移动回主显示器可见区域。
- 处理 Windows 11 不同 DPI 缩放。
- 持久化窗口位置时同时记录显示器标识和归一化位置。
- 启动时发现保存位置不可见，应回退到主显示器右下区域。

---

## 8. 宠物资源与形象系统

### 8.1 资源原则

宠物资源必须与业务逻辑分离。更换宠物包时，不应修改 ChatService、MemoryService 或 Provider 代码。

公共仓库只保留 M1 静态占位资源、应用侧模型描述 Schema、适配代码和不含版权素材的测试替身。私人角色模型和专有 SDK 输入保存在仓库外，通过本地配置加载。

Live2D 资源包包括：

- 应用侧 `pet.manifest.json`
- Cubism `*.model3.json`
- Cubism `*.moc3`
- 纹理 PNG
- 可选 `*.physics3.json`
- 可选 `*.pose3.json`
- 可选 Motion、Expression 和 DisplayInfo
- 高层行为到 Motion/Expression/参数的本地映射
- 交互区域、脚底基准、缩放和气泡锚点
- 可选音效和头像

### 8.2 第一版美术形式

- 完整全身 Live2D 模型
- 正常动漫人体比例，不以 Q 版为强制要求
- 透明背景
- 中性正面姿势，脚底中心为视觉基准点
- Idle、自动眨眼、自动呼吸和轻微物理摆动
- 参数驱动的视线、嘴型和表情
- 不要求换装
- 不在运行时自动生成、拆分或绑定模型

正式分层 PSD 建议至少约 `2048 px` 高，并补齐遮挡区域。当前 512×512 正面图仅作为造型参考。建议桌面显示高度为 `192–480 px`，由设置控制缩放并保持模型比例。

### 8.3 必需动画

M2 最低可用模型必须提供：

- 可加载的 model3、moc3 和全部引用纹理
- 中性 Idle（Motion 或稳定的默认参数状态）
- 左右眼开合参数
- 呼吸参数或等价的本地呼吸效果
- 头部角度和眼球方向参数
- 嘴巴开合参数
- 至少一个点击反馈 Motion，或声明回退为参数反馈

MVP 后续高层行为映射包括：

- `idle`
- `look_at_cursor`
- `talk`
- `happy`
- `sad`
- `sleep`
- `dragged`
- `walk_left`
- `walk_right`
- `fall`
- `land`

缺少非关键 Motion/Expression 时允许回退，例如：

```text
happy Motion 不存在 → happy Expression → 中性 Idle
talk Motion 不存在 → ParamMouthOpenY → 中性 Idle
walk Motion 不存在 → 窗口移动 + 中性 Idle
fall/land Motion 不存在 → dragged 或中性 Idle
```

model3、moc3、引用纹理或最低参数映射缺失时，该私人模型包无效；应用必须显示仓库内占位资源和安全诊断，而不是崩溃。

### 8.4 示例 manifest

```json
{
  "id": "local_marin",
  "display_name": "Local Marin",
  "version": "1.0.0",
  "runtime": {
    "kind": "live2d_cubism",
    "model_file": "Marin.model3.json"
  },
  "visual": {
    "default_height": 320,
    "facing_direction": "front",
    "pivot": "feet_center",
    "bubble_anchor": { "x": 0.0, "y": -0.9 }
  },
  "parameters": {
    "angle_x": "ParamAngleX",
    "angle_y": "ParamAngleY",
    "eye_l_open": "ParamEyeLOpen",
    "eye_r_open": "ParamEyeROpen",
    "eye_ball_x": "ParamEyeBallX",
    "eye_ball_y": "ParamEyeBallY",
    "mouth_open": "ParamMouthOpenY",
    "mouth_form": "ParamMouthForm",
    "breath": "ParamBreath"
  },
  "motions": {
    "idle": { "group": "Idle", "index": 0, "loop": true },
    "tap_body": { "group": "TapBody", "index": 0, "loop": false }
  },
  "expressions": {
    "happy": "happy",
    "sad": "sad"
  },
  "behavior": {
    "walk_speed": 80,
    "interaction_radius": 120
  }
}
```

应用侧 manifest 只描述运行时映射，不能包含 AI 提示词、业务规则、凭据或绝对私人路径。manifest 内的文件路径必须相对资源包根目录，并在加载前完成规范化和边界校验。

---

## 9. 人格系统

人格与皮肤分离。

### 9.1 PersonalityProfile

包含：

- 显示名称
- 语气
- 回复长度
- 是否使用 emoji
- 好奇程度
- 主动程度
- 活泼程度
- 耐心程度
- 对用户称呼
- 主动消息频率限制
- 勿扰策略

### 9.2 PetRuntimeState

第一版只保留：

- `Mood`
- `Energy`
- `Affinity`
- `LastInteractionAt`
- `CurrentBehavior`
- `CurrentDisplayId`
- `Position`
- `FacingDirection`

不实现：

- 金币
- 商店
- 物品
- 等级
- 经验
- 饥饿
- 每日任务

---

## 10. 行为系统

AI 不直接控制帧、窗口坐标或数据库。AI 只提供高层行为意图。

### 10.1 状态维度

拆分为：

- 行为状态：Idle、Walking、Sleeping、Talking 等
- 情绪状态：Neutral、Happy、Sad、Curious、Tired、Concerned
- 交互状态：Free、Hovered、Dragging、Chatting、MenuOpen
- AI 状态：Idle、Thinking、Responding、Offline、Error

### 10.2 第一版行为

- `Idle`
- `Blink`
- `LookAtCursor`
- `WalkLeft`
- `WalkRight`
- `Sleep`
- `WakeUp`
- `Talk`
- `Happy`
- `Sad`
- `Dragged`
- `Fall`
- `Land`
- `Celebrate`
- `Comfort`

### 10.3 行为优先级

从高到低：

1. 应用关闭与错误恢复
2. 用户拖拽
3. 用户直接交互
4. 对话反馈
5. AI 高层反应
6. 主动行为
7. 随机空闲行为

### 10.4 行为边界

- 拖拽可中断大多数行为。
- 落地动画完成前不可被普通随机行为中断。
- 对话时允许播放 talk，但不允许自动睡眠。
- AI 请求期间可以播放 thinking，但不得阻塞拖拽。
- 隐藏到托盘后暂停随机空闲调度和大部分动画。
- 无 AI 时本地行为系统必须正常工作。

### 10.5 本地行为调度

普通行为不调用模型：

- 眨眼
- 待机
- 睡觉
- 伸展
- 观察鼠标
- 点击反馈

行为调度以低频定时评估，不允许每帧执行复杂随机决策。

随机空闲调度只允许不改变窗口位置的短时待机反馈，不得发起
`WalkLeft` 或 `WalkRight`。左右移动能力继续属于本地系统，但必须由
用户直接交互，或由未来具有明确上下文且通过 `ActionPolicy` 校验的
高层意图触发；AI 仍不得直接提供窗口坐标。

---

## 11. AI Provider 设计

### 11.1 Provider 范围

MVP 只实现：

- `MockProvider`
- `OpenAICompatibleProvider`
- `OllamaProvider`

禁止为各家模型平台单独复制一套业务逻辑。

### 11.2 统一接口

概念接口：

```csharp
public interface IModelProvider
{
    string ProviderId { get; }

    Task<ProviderHealth> CheckHealthAsync(
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ModelInfo>> ListModelsAsync(
        CancellationToken cancellationToken);

    Task<ModelResponse> GenerateAsync(
        ModelRequest request,
        CancellationToken cancellationToken);
}
```

如果未来需要流式输出，应扩展新接口，不得破坏非流式接口。

### 11.3 ModelRouter

职责：

- 读取当前 Provider 设置
- 检查 Provider 可用性
- 选择具体 Provider
- 应用超时
- 支持取消
- 处理有限重试
- 执行隐私策略
- 禁止静默由本地切到云端

### 11.4 云端回退规则

默认：

```text
本地 Provider 不可用
→ 显示错误或提供手动切换
→ 不自动发送到云端
```

只有用户明确开启“允许云端回退”后，才允许自动切换。

---

## 12. AI 响应协议

### 12.1 标准响应

```json
{
  "version": "1.0",
  "reply": "你今天辛苦啦，要不要休息一下？",
  "emotion": "concerned",
  "behavior_intent": "comfort",
  "animation_hint": "talk",
  "actions": [],
  "memory_candidates": []
}
```

### 12.2 emotion 枚举

- `neutral`
- `happy`
- `sad`
- `curious`
- `tired`
- `concerned`

### 12.3 behavior_intent 枚举

- `idle`
- `talk`
- `celebrate`
- `comfort`
- `encourage`
- `sleep`
- `wake_up`
- `none`

### 12.4 第一版 action 规则

MVP 的 `actions` 默认只允许低风险内部动作：

- `show_suggestion`
- `suggest_break`
- `change_local_mood`

禁止：

- 执行命令
- 打开任意文件
- 截图
- 读取剪贴板
- 控制应用
- 发送消息
- 网络下载文件

### 12.5 解析降级

处理顺序：

1. 直接解析完整 JSON。
2. 尝试从文本中提取首个合法 JSON 对象。
3. Schema 校验。
4. 字段非法时使用默认值。
5. 仍失败时，将原始文本作为 `reply`。
6. 情绪回退为 `neutral`。
7. 行为回退为 `talk` 或 `idle`。
8. 丢弃全部 actions 和 memory candidates。

任何模型输出不得直接执行。

---

## 13. 记忆系统

### 13.1 记忆类型

- 最近消息
- 原始对话
- 用户事实
- 用户偏好
- 项目上下文
- 情景记忆
- 会话摘要
- 宠物自身状态

### 13.2 第一版存储

使用 SQLite，不使用向量数据库。

主要表：

- `conversations`
- `messages`
- `memories`
- `pet_state`
- `settings`
- `schema_migrations`
- `action_logs`

### 13.3 MemoryRecord 建议字段

- `id`
- `kind`
- `canonical_key`
- `content`
- `tags_json`
- `importance`
- `confidence`
- `confirmed`
- `source_message_id`
- `created_at`
- `updated_at`
- `last_used_at`
- `expires_at`
- `deleted_at`
- `superseded_by`

### 13.4 记忆写入流程

```text
对话完成
→ MemoryExtractor 产生候选
→ SchemaValidator
→ MemoryPolicy
→ 去重与冲突处理
→ 必要时请求确认
→ Repository 写入
```

AI 不得直接写数据库。

### 13.5 自动保存策略

可自动保存：

- 用户当前项目
- 用户明确表达的长期偏好
- 用户确认的称呼
- 宠物名称
- 稳定项目技术决策

需要确认：

- 精确生日
- 联系方式
- 工作单位
- 健康相关信息
- 位置
- 私人日程
- 其他敏感个人信息

永不保存：

- 密码
- API Key
- 验证码
- 身份证件号码
- 支付信息
- 私密文件原文

### 13.6 冲突策略

结构化事实发生冲突时：

- 新记录不直接覆盖旧记录。
- 旧记录标记为 superseded。
- 新记录成为 active。
- 保留来源消息。
- 对称呼等关键偏好，可在置信度不足时询问用户。

### 13.7 记忆检索

每次对话最多选取有限记忆：

- 最近 10–20 条消息
- 匹配 canonical key 的事实
- 关键词与标签相关记忆
- 最近会话摘要
- 最多 3–8 条长期记忆

第一版相关性可基于：

- canonical key
- 标签
- 关键词
- 项目名
- 时间衰减
- 重要性
- 置信度

### 13.8 用户控制

必须提供：

- 长期记忆开关
- 查看记忆
- 删除单条
- 清空聊天
- 清空长期记忆
- 清空所有数据
- 导出数据可推迟到后续版本

---

## 14. SQLite Migration

采用自定义 Forward-only SQL Migration Runner。

目录：

```text
src/Infrastructure/Persistence/
├── DatabaseInitializer.cs
├── MigrationRunner.cs
├── SqliteConnectionFactory.cs
└── Migrations/
    ├── 0001_initial_schema.sql
    ├── 0002_add_memory_confirmation.sql
    └── ...
```

迁移表：

```sql
CREATE TABLE IF NOT EXISTS schema_migrations (
    version INTEGER PRIMARY KEY,
    name TEXT NOT NULL,
    checksum TEXT NOT NULL,
    applied_at TEXT NOT NULL
);
```

数据库设置：

```sql
PRAGMA foreign_keys = ON;
PRAGMA journal_mode = WAL;
PRAGMA synchronous = NORMAL;
PRAGMA busy_timeout = 5000;
```

规则：

- 已发布 migration 永远不修改。
- 只能新增 migration。
- 每个 migration 单独事务。
- 使用 checksum 检测历史文件变更。
- 失败时回滚。
- Migration 失败后数据模块不得继续初始化。
- 数据库升级前创建备份。
- 不实现自动 Down Migration。

建议数据路径：

```text
%LOCALAPPDATA%\DesktopPet\data\desktop-pet.db
```

普通配置：

```text
%LOCALAPPDATA%\DesktopPet\config\
```

日志：

```text
%LOCALAPPDATA%\DesktopPet\logs\
```

---

## 15. 配置与密钥

普通设置可以保存为 JSON 或 SQLite，但不得包含明文 API Key。

API Key 优先存储在 Windows 凭据系统中。普通配置只保存密钥引用。

设置项至少包括：

- 宠物大小
- 始终置顶
- 开机启动
- 主动消息开关
- 勿扰时间
- AI 开关
- active provider
- provider base URL
- 模型名称
- 超时
- 是否允许云端回退
- 记忆开关
- 日志级别

日志禁止记录：

- API Key
- Authorization Header
- 密码
- 完整凭据
- 默认情况下的完整聊天正文

---

## 16. 聊天界面

采用混合模式：

- 宠物头顶气泡：短回复、状态和提示
- 独立聊天窗口：完整聊天、历史记录和长输入

气泡原则：

- 过长文本截断或引导打开聊天窗口
- 不遮挡宠物主体
- 自动隐藏
- AI 生成期间显示 thinking 状态
- 错误提示应简短，不泄漏内部异常详情

完整聊天窗口：

- 消息列表
- 输入框
- 发送
- 取消生成
- Provider 状态
- 当前模型
- 清空会话
- 打开设置
- 打开记忆管理

---

## 17. 首次启动流程

首次启动应引导用户：

1. 设置宠物名称。
2. 选择默认人格。
3. 选择 AI 模式：
   - Mock
   - OpenAI-compatible API
   - Ollama
   - 暂不启用 AI
4. 配置或检测 Provider。
5. 选择是否开启长期记忆。
6. 阅读隐私说明。
7. 完成后进入桌面。

引导必须可跳过，跳过后默认进入 Mock 或无 AI 模式。

---

## 18. 错误与降级策略

### 18.1 Provider 错误

- 超时：显示超时提示，允许重试。
- 取消：立即停止 UI 等待状态。
- 限流：显示稍后重试。
- API Key 无效：提示重新配置。
- Ollama 离线：提示启动服务或切换 Provider。
- 模型不存在：刷新模型列表或重新选择。
- 非法响应：执行文本降级。
- 云端失败：不得自动转发其他 Provider，除非用户明确允许。

### 18.2 数据库错误

- Migration 失败：保留备份并进入受限模式。
- 写入失败：聊天仍可显示，但提示本轮未保存。
- 数据损坏：禁止自动删除；提供日志和恢复提示。
- 数据库锁定：应用 busy timeout，并有限重试。

### 18.3 资源错误

- Live2D 原生运行时不可用：使用默认静态占位宠物并给出有界诊断。
- model3、moc3 或引用纹理缺失：拒绝加载该私人模型包。
- 非关键 Motion/Expression 缺失：按 manifest 映射回退到参数反馈或中性 Idle。
- 必需参数缺失：报告模型不兼容并回退占位资源，不允许直接写未知参数。
- manifest 非法或路径越界：拒绝加载并使用默认占位宠物。
- 原生版本不匹配：停止 Live2D 初始化，不自动下载或安装依赖。
- 音效缺失：静默跳过并记录 Warning。

---

## 19. 安全与隐私原则

必须遵守：

- 最小权限。
- 默认不读取屏幕、文件和剪贴板。
- 默认不执行系统命令。
- 默认不静默将本地请求发送到云端。
- API Key 不进入源码、普通配置、日志或崩溃报告。
- AI 输出全部视为不可信输入。
- 所有结构化响应必须校验。
- 所有 actions 必须通过白名单与参数校验。
- 用户可以关闭记忆并删除数据。
- 遥测默认关闭。
- 错误报告默认不包含完整聊天正文。
- 第三方 Provider 的数据发送范围应在设置中明确说明。

---

## 20. 性能要求

桌宠是常驻应用，Codex 实现时必须考虑：

- 空闲时 CPU 使用率尽量接近 0。
- 不允许每帧轮询网络、数据库或复杂行为决策。
- 隐藏到托盘后暂停非必要动画和定时任务。
- HTTP 请求必须异步。
- 数据库操作不得阻塞 Godot 主线程。
- AI 请求必须支持取消。
- 动画资源按需加载。
- Live2D 模型隐藏到托盘后暂停 Motion、Physics、眨眼和呼吸更新。
- 不允许每帧重新创建 Cubism 参数包装器、Mesh、Material 或 SubViewport。
- Mask viewport 分辨率必须受模型显示尺寸和配置上限约束。
- 模型加载、切换和退出必须确定性释放 Godot/Cubism 对象，并检查 ObjectDB/RID 泄漏。
- 日志文件必须滚动，避免无限增长。
- 随机行为使用低频调度器。
- 应用退出时正确释放连接、取消任务并保存状态。

MVP 暂不设硬性内存数字，但必须在 README 中记录实测空闲内存和 CPU。

---

## 21. 测试策略

### 21.1 Domain.Tests

不依赖 Godot、网络和数据库。

覆盖：

- 情绪状态变化
- Energy 和 Affinity 规则
- 行为优先级
- 行为中断
- ActionPolicy
- MemoryPolicy
- 记忆冲突
- 记忆评分
- AI 响应默认值

### 21.2 Application.Tests

使用 Mock/Fake：

- MockProvider
- FakeMemoryRepository
- FakeSettingsRepository
- FakeEventBus

覆盖：

- ChatService 完整流程
- Provider 路由
- 超时和取消
- JSON 降级
- 记忆候选处理
- 不允许静默云端回退
- 错误提示映射

### 21.3 Infrastructure.Tests

使用临时 SQLite 文件：

- Migration 首次执行
- Migration 重复执行
- Checksum 不一致
- Repository CRUD
- 并发读写
- 配置序列化
- Provider 请求序列化
- 凭据引用存取适配器

### 21.4 Godot.SmokeTests

覆盖：

- 主场景可加载
- 关键节点存在
- 默认宠物资源可加载
- 设置窗口可实例化
- 聊天窗口可实例化
- 导出资源不缺失
- Live2D 运行时缺失时占位降级可启动
- 启用本地 Live2D 验证配置时，GDExtension、model3、参数和基础 Motion 可加载
- 模型卸载和进程退出无 ObjectDB/RID 泄漏

### 21.5 Windows 11 人工验收

必须提供清单：

- 透明窗口
- 无边框
- 置顶
- 鼠标拖拽
- 透明区域点击穿透
- 系统托盘
- 多显示器
- DPI 100%、125%、150%
- 任务栏在不同方向
- 睡眠和唤醒
- 显示器断开
- Portable ZIP 解压运行
- 应用正常退出
- API Key 不出现在日志
- Live2D Idle、呼吸、眨眼、视线和嘴型
- 私人模型和专有 SDK 文件不出现在公共 Git/CI 产物

---

## 22. 构建与发布

### 22.1 必须提供的脚本

```text
scripts/bootstrap.ps1
scripts/restore.ps1
scripts/build.ps1
scripts/test.ps1
scripts/export-windows.ps1
scripts/package-portable.ps1
```

### 22.2 推荐统一命令

```powershell
pwsh ./scripts/bootstrap.ps1
pwsh ./scripts/build.ps1
pwsh ./scripts/test.ps1
pwsh ./scripts/package-portable.ps1
```

### 22.3 Portable ZIP 内容

应包含：

- Windows 可执行程序
- Godot 运行所需文件
- 仓库安全的默认占位宠物
- 经许可、经显式本地打包配置选中的 Live2D 运行文件和模型（仅限允许的发布场景）
- 默认配置
- README
- LICENSE
- 第三方依赖说明

不得包含：

- 用户数据库
- API Key
- 本地日志
- 开发缓存
- 测试产物
- NuGet 缓存
- `.git`
- Cubism SDK 源码、编译中间文件和未授权示例模型
- 私人 PSD、Cubism Editor 工程源文件或未经允许公开的角色素材

---

## 23. 里程碑规划

### M0：仓库与工程基础

目标：

- 初始化 Godot .NET 项目
- 初始化解决方案
- 建立目录
- 锁定 SDK 与依赖
- 添加构建、测试和打包脚本
- 添加 CI
- 添加日志和配置骨架
- 编写 AGENTS.md
- 创建默认占位资源

验收：

- 一条命令可 restore
- 一条命令可 build
- 一条命令可 test
- Godot 主场景可启动
- CI 通过
- 无业务功能也必须可运行

### M1：Windows 透明桌宠壳

目标：

- 透明窗口
- 无边框
- 置顶
- 拖拽
- 托盘
- 保存位置
- 当前显示器边界限制

验收：

- Windows 11 人工清单通过
- 不存在无法退出问题
- 位置不可见时可恢复

### M2：Live2D 角色运行时、资源映射和移动

完成状态（2026-07-24）：M2 已完成。固定版本的原生构建、外部资源校验、Live2D Presentation 适配、交互、移动、降级、10 次生命周期与隐藏/显示、30 分钟资源测量、100%/125%/150% DPI、睡眠恢复、本地 Release Portable 和 Windows 11 人工验收均已通过。私人模型没有附带分发许可证，因此生成包仅限私人本地使用且禁止发布/分享；公共构建继续使用静态占位图。

目标：

- 固定并构建 GDCubism/Cubism Native 兼容层
- 使用仓库外 SDK 与私人模型路径
- Live2D manifest 与安全相对路径加载
- model3/moc3/纹理加载和占位降级
- Presentation 侧 Live2D 适配器与确定性生命周期
- Idle、自动眨眼、自动呼吸
- 头部/视线和嘴型参数控制
- Motion/Expression/参数的高层行为映射与降级
- 命中区域和点击反馈
- LocomotionController
- 左右移动
- fall/land
- Release 原生 DLL、Windows 导出和 Portable 本地验证
- 授权、notices 和资产审计边界

验收：

- 普通仓库 restore/build/test/smoke 在没有专有 SDK 和私人模型时仍通过
- 原生 Debug/Release 构建、Godot headless、Windows 导出和导出 EXE 启动通过
- 私人模型显示、Idle、呼吸、眨眼、视线、嘴型和点击反馈通过人工验收
- 替换兼容 Live2D 模型无需修改 Domain、Application、聊天或记忆代码
- 缺失非关键 Motion/Expression 时可回退，模型或运行时缺失时回退静态占位资源
- 模型重复加载/卸载和退出无 ObjectDB/RID 泄漏
- 移动逻辑可单元测试
- Domain/Application 不依赖 Godot、GDCubism 或 Live2D
- 公共 Git/CI 产物不包含 SDK、Core、官方示例模型或私人角色素材
- [M2 Windows 11 Live2D 人工验收清单](docs/windows-11-m2-live2d-acceptance.md)全部通过

### M3：领域状态与本地行为

完成状态（2026-07-24）：领域状态、Energy/Affinity 规则、行为优先级与中断策略、低频随机调度、拖拽/对话互斥、隐藏暂停以及 Presentation 高层行为映射已经实现。根据产品复核，随机空闲调度已改为只产生非位移待机反馈，`ActionPolicy` 同时拒绝 `RandomIdle` 左右移动；自动化复验和 Windows 11 聚焦人工复验均已通过。M3 已完成。

目标：

- Mood
- Energy
- Affinity
- 行为优先级
- 中断规则
- 不产生窗口位移的随机空闲行为调度
- 有明确来源并通过策略校验的移动
- 拖拽与对话互斥处理

验收：

- 无 AI 时桌宠仍能自然运行
- 空闲等待不会导致宠物无理由左右移动
- 双击等直接交互仍可触发有界移动
- 领域层无 Godot 依赖
- 核心规则有单元测试

### M4：聊天 UI 与 MockProvider

完成状态（2026-07-26）：Application Provider 契约、边界化
`ChatService`、`pet-response` 1.0 解析与降级、完全离线
`MockProvider`、原生聊天窗口、角色气泡、取消/清空、安全错误恢复及
M3 行为策略联动已经实现。Release 构建、134 项全量测试、Godot
headless 冒烟、Windows 导出、公共 Portable 审计和 Windows 11 人工
验收均已通过。长回复气泡在首次人工验收中发现的裁切问题已经通过
动态高度与专用回归路径修复并复测通过。M5 已在后续里程碑完成；
SQLite 与记忆尚未开始。

目标：

- 气泡
- 完整聊天窗口
- 输入与发送
- 取消
- MockProvider
- AI 响应 Schema
- JSON 解析和文本降级
- 动画与回复联动

验收：

- 完整闭环可运行
- 不联网也能测试
- 非法 JSON 不崩溃

### M5：配置、密钥与真实 Provider

完成状态（2026-07-26）：M5 的默认 Mock、显式 Provider 路由、
Windows Credential Manager、回环 Ollama、OpenAI-compatible、非流式
请求、超时/取消、安全错误、设置 UI、自动化以及 `qwen3.5:9b` 本机
Ollama 冒烟已经实现并通过。Windows 设置 UI、真实 Ollama 与 DeepSeek
API 人工验收、气泡窗口修复复验、Windows 导出及 Portable 审计均已
通过；无静默云端回退及 M6/M7 数据与记忆边界保持不变。

目标：

- Provider 设置
- OpenAICompatibleProvider
- OllamaProvider
- 健康检查
- 模型列表
- 超时与取消
- Windows 凭据存储
- 禁止静默云端回退

验收：

- 两种 Provider 均可配置
- 错误场景有明确提示
- 日志无 API Key
- 本地失败不会偷偷调用云端

### M6：SQLite 与记忆基础

目标：

- Migration Runner
- MessageRepository
- MemoryRepository
- PetStateRepository
- SettingsRepository
- 最近消息
- 结构化事实
- 记忆管理 UI

验收：

- 迁移可重复执行
- 数据重启后保留
- 支持删除与清空
- 关闭长期记忆后不再新增长期记忆

### M7：记忆提取、检索和摘要

目标：

- MockMemoryExtractor
- LlmMemoryExtractor
- MemoryPolicy
- 冲突处理
- 检索评分
- 会话摘要
- Token/上下文预算

验收：

- AI 不能直接写数据库
- 敏感候选不自动保存
- 上下文不会无限增长
- 相关记忆数量受限

### M8：首次启动与产品化

目标：

- 首次启动引导
- 隐私说明
- 勿扰模式
- 主动消息频率
- 数据目录
- 日志查看
- Portable ZIP

验收：

- 新用户可独立完成配置
- 跳过 AI 仍可运行
- 数据和日志路径清晰
- Portable ZIP 在干净环境运行

### M9：稳定性与发布候选

目标：

- 完整回归测试
- 性能检查
- 多显示器和 DPI 检查
- 崩溃恢复
- 文档补全
- 发布候选包

验收：

- 所有自动化测试通过
- Windows 11 人工清单通过
- 无 Blocker/Critical 缺陷
- 发布包可重复构建

---

## 24. Codex 工作规则

Codex 每次任务必须：

1. 先读取根目录 `AGENTS.md`。
2. 阅读与任务相关的 docs 和 ADR。
3. 先检查现有实现，不重复创建相同模块。
4. 不在未说明的情况下改变架构。
5. 不升级 Godot、.NET 或核心依赖。
6. 不添加预览版依赖。
7. 不把 API Key 写进仓库。
8. 不绕过失败测试。
9. 不删除测试来让构建通过。
10. 新增业务逻辑必须新增或更新测试。
11. 修改协议时必须同步更新 JSON Schema 和文档。
12. 修改数据库时只能新增 migration。
13. 修改用户数据结构时必须说明兼容策略。
14. 完成任务后运行指定构建和测试命令。
15. 输出变更摘要、测试结果、已知限制和人工验收步骤。

---

## 25. Definition of Done

一个任务只有同时满足以下条件才算完成：

- 代码实现完成
- 编译通过
- 相关测试通过
- 无跳过或删除失败测试
- 错误路径已处理
- 取消和超时已处理
- 日志不泄漏敏感信息
- 架构边界未被破坏
- 文档已更新
- Schema 已同步
- Migration 规则已遵守
- 提供人工验收步骤
- 没有把非本任务功能顺带加入
- 没有遗留未说明的 TODO
- 变更摘要清晰

---

## 26. 第一批 Codex 任务

建议不要一次要求 Codex 完成整个 MVP。先按以下顺序执行。

### Task 1：初始化项目控制文件

创建：

- `AGENTS.md`
- `README.md`
- `ROADMAP.md`
- `docs/`
- `docs/decisions/`
- `schemas/`
- `scripts/`
- `global.json`
- `Directory.Build.props`
- `Directory.Packages.props`

要求：

- 只建立工程规范和文档骨架
- 不实现业务功能
- 验证版本锁定和基本命令

### Task 2：创建 Godot .NET 空项目

要求：

- Godot 4.7 .NET
- net10.0
- C# 12
- 主场景可启动
- 基础依赖注入入口
- 基础日志
- 基础配置
- 空测试项目
- CI 构建通过

### Task 3：建立领域模型与接口

创建：

- PetRuntimeState
- Emotion
- BehaviorIntent
- 行为优先级
- IModelProvider
- IMemoryRepository
- ISettingsRepository
- 统一响应模型

要求：

- 不接 UI
- 不接 SQLite
- 不接真实 Provider
- 完整单元测试

### Task 4：创建 Live2D 资源描述与安全加载边界

要求：

- 保留仓库内静态占位资源
- 定义 Live2D pet manifest Schema
- 通过本地配置读取仓库外 model3 路径
- 验证 model3/moc3/纹理和必需参数
- 加载 Idle、眨眼、呼吸、视线和嘴型映射
- 非关键 Motion/Expression 缺失时降级
- 运行时或模型缺失时回退静态占位资源
- 错误日志
- Smoke Test

### Task 5：实现 Windows 透明窗口原型

要求：

- 透明
- 无边框
- 置顶
- 拖拽
- 托盘退出
- 位置恢复
- 提供 Windows 11 人工测试清单

只有以上任务验收通过后，才进入后续里程碑。

---

## 27. 推荐给 Codex 的首个总控提示词

```text
你正在构建一个 Windows 11 AI 桌面宠物项目。

在执行任何修改前：
1. 阅读根目录 AGENTS.md。
2. 阅读 PROJECT_PLAN.md。
3. 阅读 docs/architecture.md 和适用 ADR。
4. 检查当前仓库状态和现有测试。

项目冻结约束：
- Godot 4.7-stable .NET x86_64
- .NET SDK 10.0.301
- TargetFramework net10.0
- C# 12
- 模块化单体
- Windows 11 首发
- 小型透明置顶窗口
- Live2D Cubism SDK for Native 5-r.5 + 项目维护的 GDCubism v0.9.1 兼容层
- Cubism SDK 与私人模型位于仓库外，公共构建必须保留静态占位降级
- SQLite + forward-only SQL migrations
- MockProvider、OpenAICompatibleProvider、OllamaProvider
- AI 输出必须校验
- 本地 Provider 失败时禁止静默切换云端
- API Key 禁止进入普通配置、源码和日志
- MVP 禁止截图、文件读取和命令执行

本次只执行我指定的里程碑或任务，不提前实现后续功能。

任务完成后必须：
- 运行构建
- 运行相关测试
- 报告变更文件
- 报告测试结果
- 报告已知限制
- 提供人工验收步骤
- 更新相关文档
```

---

## 28. 项目风险

### 高风险

- Windows 透明区域鼠标穿透在不同系统配置下行为不一致
- Godot 导出与 .NET 运行时打包问题
- 本地小模型不稳定遵守 JSON
- 多显示器与 DPI 坐标错误
- AI 输出触发未经授权的动作
- 记忆保存过多或保存敏感信息

### 中风险

- SQLite 与主线程交互造成卡顿
- Live2D 模型脚底基准、参数和 Motion 映射不一致
- GDCubism 非官方兼容层与 Cubism/Godot API 漂移
- 原生对象生命周期、Mask viewport 和常驻性能问题
- Live2D SDK/Core/模型/角色美术的授权和发布边界
- 分层 PSD 补画不足导致模型转动破洞或穿帮
- Provider API 差异
- 日志文件增长
- 长会话上下文膨胀

### 主要缓解措施

- Windows 11 人工验收清单
- MockProvider 和固定测试样例
- SchemaValidator + 文本降级
- ActionPolicy
- MemoryPolicy
- Provider 适配层
- Migration checksum
- 低频行为调度
- 明确资源规范
- 固定原生版本和兼容补丁
- 独立 Live2D 构建命令、占位降级和资产审计
- ObjectDB/RID 泄漏检查与 Windows Release 启动验证
- M2 Live2D 人工验收清单
- 分里程碑交付

---

## 29. 后续版本候选

MVP 稳定后再评估：

- TTS 语音输出
- 语音识别
- 更复杂的 Live2D 参数、物理和多层动作混合
- Live2D 换装、多个模型和运行时模型切换
- 自定义 Cubism 高级 Blend mode 渲染
- 换装
- 提醒功能
- 天气能力
- 剪贴板能力
- 屏幕理解
- 插件系统
- 多宠物
- 自动更新
- Windows 安装包
- 代码签名
- macOS/Linux

每项能力必须单独进行权限、隐私、架构和测试评估。

---

## 30. 最终架构边界

必须长期保持以下边界：

1. Codex 是开发代理，不是桌宠运行时依赖。
2. AI 不直接操作窗口。
3. AI 不直接播放具体帧、Motion、Expression，也不直接写 Live2D 参数。
4. AI 不直接写数据库。
5. AI 不直接执行系统能力。
6. 记忆系统不直接控制动画。
7. 表现层不直接执行 SQL。
8. 业务层不依赖具体模型 SDK。
9. 本地模型失败时不静默发送云端。
10. 宠物资源和 Live2D manifest 不包含业务逻辑或 AI 指令。
11. Domain/Application 不依赖 Godot、GDCubism、Live2D 或模型文件格式。
12. 已发布 migration 不得修改。
13. API Key 不得进入源码、普通配置或日志。

---

**文档结论：**  
本规划书可作为仓库级项目基线。Codex 应按里程碑逐步实现，而不是一次性生成完整产品。任何会影响架构、安全、数据格式、权限或用户隐私的变更，必须先更新 ADR 和相关规格文档，再进入代码实现。
