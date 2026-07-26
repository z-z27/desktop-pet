# M5 实施计划：真实 Provider、安全配置与凭据

状态：完成；自动化、本机 Ollama、DeepSeek、Windows UI、导出与 Portable 验收均已通过

开始日期：2026-07-26

## 目标

M5 在保留 M4 离线闭环的前提下，加入两个真实 Provider：

```text
聊天输入
  → ChatService
  → ModelRouter（显式选择、超时、无静默回退）
  ├─ MockProvider
  ├─ OllamaProvider
  └─ OpenAICompatibleProvider
  → M4 响应解析
  → M3 行为策略
```

## M5-A：设置与路由

- 定义版本化、无凭据的 Provider 设置。
- 原子保存 active Provider、Base URL、模型、超时和云端数据同意。
- 校验 HTTPS、回环 HTTP、Ollama 回环限制和长度边界。
- 实现 `ModelRouter`，只选择用户明确指定的 Provider。
- 默认 Mock；生成请求不重试、不自动切换 Provider。

## M5-B：Windows Credential Manager

- Application 定义凭据存储契约。
- Infrastructure 使用 Windows Generic Credential 保存 DeepSeek/API Key。
- UI 只提供“保存新密钥”和“删除密钥”，不回显已保存内容。
- 普通 JSON、日志、异常、测试产物和 Portable 中不得出现密钥。

## M5-C：真实 Provider

- `OllamaProvider`：本机健康检查、模型列表、非流式聊天和 JSON 输出。
- `OpenAICompatibleProvider`：模型列表、Chat Completions、Bearer 认证。
- 两者支持调用方取消和 Router 超时。
- HTTP 状态、断网、认证、限流、模型不存在和非法响应映射为安全错误。
- 响应正文有硬上限，且不得写入日志。

## M5-D：Godot 设置界面

- 从托盘和聊天窗口打开 Provider 设置。
- 聊天与设置窗口使用统一暖色主题、左右消息卡片和面向用户的状态文案。
- 原生窗口使用产品名 `DesktopPet`；生成状态留在聊天输入区，不占用角色气泡。
- 选择 Mock、Ollama 或 OpenAI-compatible。
- 编辑 Base URL、模型和请求超时。
- 刷新模型、测试连接、保存/删除 API Key。
- 选择云端聊天时明确说明最近会话将发送给第三方 Provider。
- 生成期间禁止修改 Provider。

## M5-E：验证

- 单元测试使用假的 HTTP Handler，不需要真实网络和 API Key。
- Windows 凭据测试使用唯一临时目标并在 `finally` 中删除。
- Godot M5 冒烟强制使用内存 Mock 设置，不覆盖用户配置。
- 本机 Ollama 冒烟使用显式模型参数，首个验收目标为
  `qwen3.5:9b`。
- DeepSeek 使用用户在设置窗口中自行保存的密钥进行人工验收。

## 明确不做

- 流式输出或逐字气泡。
- 自动云端回退。
- 多账号、多 Provider Profile 或负载均衡。
- 把 API Key 写入 JSON、环境示例、命令行或仓库。
- SQLite、消息持久化、长期记忆、摘要或记忆 UI。
- 工具调用、文件/剪贴板/屏幕访问或系统动作。
- 私人角色人格提示词和首次启动引导。

## 验收标准

- Mock 在完全离线和无配置时保持可用。
- Ollama 能发现本机模型并使用显式选择的模型完成真实聊天。
- OpenAI-compatible 能保存凭据引用、获取模型并完成真实聊天。
- 超时、取消、认证失败、限流、离线和模型缺失均有明确安全提示。
- Ollama 失败不会向云端发送请求。
- 配置、日志、Git、公共导出和 Portable 不包含 API Key。
- M0–M4 自动化与 Windows 行为不回归。
