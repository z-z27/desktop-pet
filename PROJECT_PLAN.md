# AI 桌面宠物项目规划书

**项目代号：** DesktopPet  
**目标平台：** Windows 11  
**文档状态：** 可执行基线  
**当前里程碑：** M1 Windows 透明桌宠壳已完成并通过 Windows 11 人工验收（2026-07-17）
**主要用途：** 作为 Codex 创建仓库、实现功能、编写测试和构建发布的统一依据  
**架构原则：** 模块化单体、模型可插拔、本地行为主导、最小权限、默认保护隐私

---

## 1. 项目概述

本项目旨在构建一个运行于 Windows 11 的 AI 桌面宠物。桌宠以小型透明置顶窗口形式存在，支持逐帧动画、拖拽、随机移动、点击交互、文字聊天、轻量情绪与亲密度状态、对话记忆，以及云端 API 或本地模型两种 AI 推理方式。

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
- Live2D
- 复杂 2D 骨骼系统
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
- 动画：`AnimatedSprite2D`
- 组合动画：`AnimationPlayer`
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
│   └── decisions/
│       ├── ADR-001-technology-stack.md
│       ├── ADR-002-modular-monolith.md
│       ├── ADR-003-model-provider.md
│       ├── ADR-004-memory-storage.md
│       └── ADR-005-windows-window-mode.md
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
│   ├── export-windows.ps1
│   └── package-portable.ps1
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

- 宠物只在当前显示器的可工作区域内随机移动。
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

资源包包括：

- `manifest.json`
- PNG 动画帧
- 可选音效
- 头像
- 交互区域定义
- 气泡锚点
- 动画元数据

### 8.2 第一版美术形式

- 透明 PNG
- 逐帧动画
- 相同画布尺寸
- 脚底中心为视觉基准点
- 文件名按顺序编号
- 允许左右镜像
- 不要求 Live2D
- 不要求换装

建议初始画布：`512 × 512`  
建议桌面显示高度：`192–320 px`，由设置控制缩放。

### 8.3 必需动画

第一版资源包至少包含：

- `idle`
- `blink`
- `walk`
- `talk`
- `happy`
- `sad`
- `sleep`
- `dragged`
- `fall`
- `land`

缺少非关键动画时允许降级，例如：

```text
happy_walk 不存在 → walk
happy_talk 不存在 → talk
blink 不存在 → idle
```

缺少 `idle` 时视为资源包无效。

### 8.4 示例 manifest

```json
{
  "id": "default_pet",
  "display_name": "Default Pet",
  "version": "1.0.0",
  "visual": {
    "canvas_width": 512,
    "canvas_height": 512,
    "default_scale": 0.5,
    "facing_direction": "right",
    "pivot": { "x": 256, "y": 460 },
    "bubble_anchor": { "x": 256, "y": 70 }
  },
  "animations": {
    "idle": { "loop": true, "fps": 8 },
    "blink": { "loop": false, "fps": 10 },
    "walk": { "loop": true, "fps": 10 },
    "talk": { "loop": true, "fps": 8 },
    "happy": { "loop": false, "fps": 12 },
    "sad": { "loop": false, "fps": 8 },
    "sleep": { "loop": true, "fps": 6 },
    "dragged": { "loop": true, "fps": 6 },
    "fall": { "loop": true, "fps": 8 },
    "land": { "loop": false, "fps": 10 }
  },
  "behavior": {
    "walk_speed": 80,
    "interaction_radius": 120
  }
}
```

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
- 隐藏到托盘后暂停随机移动和大部分动画。
- 无 AI 时本地行为系统必须正常工作。

### 10.5 本地行为调度

普通行为不调用模型：

- 眨眼
- 待机
- 左右走动
- 睡觉
- 伸展
- 观察鼠标
- 点击反馈

行为调度以低频定时评估，不允许每帧执行复杂随机决策。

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

- 非关键动画缺失：降级到基础动画。
- `idle` 缺失：拒绝加载该宠物包。
- manifest 非法：使用默认占位宠物。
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
- 默认宠物包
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

### M2：宠物资源、动画和移动

目标：

- manifest 加载
- AnimatedSprite2D
- 必需动画
- 动画降级
- LocomotionController
- 左右移动
- fall/land
- 点击反馈

验收：

- 替换宠物包无需改业务代码
- 缺失非关键动画可降级
- 移动逻辑可单元测试

### M3：领域状态与本地行为

目标：

- Mood
- Energy
- Affinity
- 行为优先级
- 中断规则
- 随机行为调度
- 拖拽与对话互斥处理

验收：

- 无 AI 时桌宠仍能自然运行
- 领域层无 Godot 依赖
- 核心规则有单元测试

### M4：聊天 UI 与 MockProvider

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

### Task 4：创建默认宠物包与资源加载器

要求：

- 使用占位 PNG
- 定义 manifest Schema
- 加载 idle/walk/talk
- 资源缺失降级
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
- PNG 逐帧动画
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
- 资源包动画锚点不一致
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
- 分里程碑交付

---

## 29. 后续版本候选

MVP 稳定后再评估：

- TTS 语音输出
- 语音识别
- 更复杂骨骼动画
- Live2D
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
3. AI 不直接播放具体帧。
4. AI 不直接写数据库。
5. AI 不直接执行系统能力。
6. 记忆系统不直接控制动画。
7. 表现层不直接执行 SQL。
8. 业务层不依赖具体模型 SDK。
9. 本地模型失败时不静默发送云端。
10. 宠物资源不包含业务逻辑。
11. 已发布 migration 不得修改。
12. API Key 不得进入源码、普通配置或日志。

---

**文档结论：**  
本规划书可作为仓库级项目基线。Codex 应按里程碑逐步实现，而不是一次性生成完整产品。任何会影响架构、安全、数据格式、权限或用户隐私的变更，必须先更新 ADR 和相关规格文档，再进入代码实现。
