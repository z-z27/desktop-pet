# M4 实施计划：聊天 UI 与 MockProvider

状态：已完成（2026-07-26）

开始日期：2026-07-24

## 目标

M4 在不联网、不使用凭据、不引入数据库的前提下，打通下面的完整闭环：

```text
用户输入
  → ChatService
  → MockProvider
  → 不可信响应解析与降级
  → 聊天记录和宠物气泡
  → 经过 ActionPolicy 的情绪/高层行为反馈
```

## 范围

### M4-A：协议与应用层

- 定义稳定的 `IModelProvider`、请求、响应、健康状态和模型信息契约。
- 定义进程内聊天消息和轮次结果。
- 实现有长度上限、并发保护和取消支持的 `ChatService`。
- 实现 `pet-response` 1.0 JSON 解析、首个 JSON 对象提取和纯文本降级。
- 丢弃 `actions` 和 `memory_candidates`；不执行 `animation_hint`。

### M4-B：MockProvider

- 在 Infrastructure 实现唯一的 M4 Provider：`MockProvider`。
- Provider 完全离线，不创建 HTTP 客户端，不读取凭据。
- 提供正常回复、纯文本降级样例和可取消的慢回复样例。
- 不把用户输入或完整回复写入日志。

### M4-C：Godot 聊天表现层

- 在宠物窗口内提供自动隐藏的短气泡。
- 提供独立聊天窗口、消息列表、单行输入、发送、取消和清空。
- 显示固定的 Mock Provider 和模型状态。
- 通过右键宠物或托盘菜单打开聊天窗口。
- 聊天窗口关闭只隐藏窗口，不退出桌宠。

### M4-D：行为联动与验证

- 生成期间显示 `Thinking`，成功后只提交已验证的情绪和高层行为。
- 拖拽或用户取消能够取消正在进行的 Mock 请求。
- 回复行为仍经过 M3 `BehaviorService` 和 `ActionPolicy`。
- 添加单元测试、架构测试、Godot 冒烟脚本和 Windows 11 人工清单。

## 安全与架构边界

- Domain 不引用 Godot、JSON、Provider、HTTP、数据库或日志框架。
- Application 拥有 Provider 契约、聊天编排和响应校验。
- Infrastructure 只实现离线 MockProvider。
- Presentation 只显示应用层结果，并将已验证的高层行为交给
  `BehaviorService`；它不解析 Provider JSON。
- AI/Provider 输出不得直接操作窗口、坐标、Live2D 参数、Motion、
  Expression、文件、存储或系统能力。
- M4 不保存聊天记录；关闭进程后记录消失。

## 明确不做

- OpenAI-compatible 或 Ollama 请求。
- API Key、Windows 凭据存储、Provider 设置或云端回退。
- SQLite、消息持久化、长期记忆或摘要。
- 流式输出、语音、系统动作、文件/剪贴板/屏幕访问。
- 首次启动引导和最终产品化设置窗口。

## 验收标准

- 普通 Mock 消息可以完成“输入—思考—回复—气泡—行为反馈”闭环。
- `测试非法响应` 使用纯文本降级且应用不崩溃。
- `取消测试` 可以在慢回复完成前取消，且不会产生助手消息。
- 同一时间只允许一个生成请求；空白和超长输入被安全拒绝。
- 右键宠物和托盘入口都能打开聊天窗口。
- 聊天窗口可关闭、重新打开、清空，且不影响桌宠退出路径。
- 日志不包含完整聊天正文、凭据或 Provider 原始响应。
- Domain/Application 架构边界、M1–M3 功能、公共导出和资产审计保持通过。
