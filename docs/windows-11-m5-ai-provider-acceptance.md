# M5 Windows 11 人工验收：真实模型、设置与凭据

状态：已通过 Windows 11 人工验收

日期：2026-07-26

验收记录：

- 本机 Ollama `qwen3.5:9b` 模型发现、连接与聊天正常。
- DeepSeek OpenAI-compatible 模型列表、Credential Manager Key、
  云端同意、连接与聊天正常。
- 托盘和聊天窗口的设置入口正常。
- 首次可见验收发现的 Godot `AlwaysOnTop + Transient` 气泡窗口冲突
  已修复；复测气泡与后台输出均正常。
- 聊天与模型设置窗口已统一为暖色桌宠主题；原生标题使用
  `DesktopPet`，消息依靠左右卡片区分身份，生成时不显示头顶
  “思考中…”气泡；用户复测通过。
- 运行日志和 Provider JSON 审计未发现凭据字段值或错误标记。

## 重要说明

- 不要把 DeepSeek API Key 发到聊天、终端参数、配置文件或仓库。
- 只在 DesktopPet 的“模型设置”窗口中粘贴 Key。
- 云端模式会发送当前输入，以及本次程序运行期间最近最多 20 条聊天
  消息；勾选同意框前请确认可以接受。
- M5 不保存聊天记录。关闭程序后，本轮对话会消失。
- M5 不实现 SQLite、长期记忆、工具调用或系统操作。

## 1. 启动

在仓库根目录运行：

```powershell
pwsh ./scripts/run-m5-local.ps1
```

确认：

- 桌宠正常显示，Live2D 模型完整。
- 托盘菜单有 `Open Chat` 和 `Model Settings`。
- 聊天窗口底部有“模型设置”按钮。
- 两个入口都能打开同一个“DesktopPet 模型设置”窗口。

## 2. 离线 Mock

1. 在模型设置中选择“离线 Mock”。
2. 点击“保存设置”。
3. 点击“测试连接”，应显示可用或 `offline_ready`。
4. 打开聊天并发送“你好”。

预期：

- 不需要 Ollama 或网络即可回复。
- Provider 状态显示 `mock` 和 `mock-companion-v1`。
- 错误、取消、非法响应和长回复的 M4 行为仍然正常。

## 3. 本机 Ollama

先确认 Ollama 正在运行，并且 `ollama list` 中存在
`qwen3.5:9b`。

1. 选择“本机 Ollama”。
2. Base URL 填写 `http://127.0.0.1:11434`。
3. 点击“刷新模型列表”。
4. 从列表选择 `qwen3.5:9b`，或手动输入该模型 ID。
5. 超时建议先设为 `180` 秒。
6. 点击“测试连接”，再点击“保存设置”。
7. 在聊天窗口发送一条普通中文消息。

预期：

- 模型列表包含 `qwen3.5:9b`。
- 回复来自本机模型，并能正常驱动经过校验的说话/情绪反馈。
- 聊天或日志不显示模型的 thinking 内容。
- 点击“取消”能够停止当前等待，且不会产生半条助手消息。

验证无静默云端回退：

1. 暂时把 Ollama Base URL 改为 `http://127.0.0.1:11435` 并保存。
2. 发送消息。
3. 应收到“当前模型服务无法连接”等安全提示，而不是 Mock 或云端回复。
4. 把地址恢复为 `http://127.0.0.1:11434`。

## 4. DeepSeek / OpenAI 兼容 Provider

DeepSeek 当前官方 OpenAI 兼容 Base URL 为
`https://api.deepseek.com`。模型列表由服务端返回，不在仓库中冻结具体
模型名。

1. 选择“OpenAI 兼容（DeepSeek 等）”。
2. Base URL 填写 `https://api.deepseek.com`。
3. 在遮罩输入框粘贴自己的 Key，点击“保存 Key”。
4. 确认输入框立即清空，状态显示“已安全保存（不会回显）”。
5. 阅读云端发送范围，勾选明确同意框。
6. 点击“刷新模型列表”，选择服务端实际返回的可用模型。
7. 点击“测试连接”，再点击“保存设置”。
8. 在聊天窗口发送一条不敏感的测试消息。

预期：

- Key 保存到当前 Windows 用户的 Credential Manager，不写入仓库。
- DeepSeek 返回的回复可显示，并经过 M4 Schema 解析与 M3 行为策略。
- 认证、限流、超时或无效响应只显示安全错误，不显示上游响应正文。
- DeepSeek 不可用时，不会自动切换到 Ollama 或 Mock。

再次取消勾选云端同意并保存，然后发送消息。预期不会发起云端聊天，
并提示需要先确认云端数据发送。保存 Key 本身不能绕过这个开关。

如需移除 Key，可点击“删除 Key”。删除后连接测试应提示未保存 Key。

## 5. 生成期间锁定设置

1. 使用本机模型发送一条需要较长时间回答的问题。
2. 回复尚未完成时打开模型设置。

预期：

- Provider、URL、模型、同意框、Key 和保存/测试按钮均不可修改。
- 回复结束或取消后控件恢复。

## 6. 重启与进程内记录

1. 选择一个 Provider 并保存。
2. 关闭 DesktopPet 后重新运行。

预期：

- Provider、Base URL、模型、超时和同意状态保留。
- 已保存 Key 仍仅显示“已安全保存”，不会回显。
- 上次聊天内容不会恢复；这是 M6 之前的预期行为。

## 7. 配置、日志与 Portable 隐私检查

非敏感设置位于：

```text
%LOCALAPPDATA%\DesktopPet\config\provider-settings.json
```

该文件只能包含 Provider ID、Base URL、模型、超时、云端同意状态和固定
凭据引用。不得包含 Key、Bearer 值或完整聊天内容。

日志位于：

```text
%LOCALAPPDATA%\DesktopPet\logs\
```

可以搜索 `Authorization`、`Bearer`、`apiKey`、`password` 等字段名，
但不要把真实 Key 写进搜索命令或命令历史。日志不得包含凭据、上游响应
正文或完整聊天内容。

公共 Portable ZIP 不包含 `%LOCALAPPDATA%` 下的设置或 Windows
Credential Manager 内容，因此不会携带用户 Key。

## 8. 验收结束

建议最后把 Provider 恢复为“离线 Mock”。如果暂时不使用 DeepSeek，
同时点击“删除 Key”。

全部通过后，把本文档顶部状态改为：

```text
状态：已通过 Windows 11 人工验收
```
