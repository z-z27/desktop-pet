# M2 本地 Live2D 开发

本流程只用于用户自己的 Windows 11 机器。Cubism SDK、Cubism Core、GDCubism 编译产物和 Live2D 模型都不得提交到公共仓库。

普通 `restore`、`build`、`test`、Godot smoke、Windows export 和 Portable package 不需要 Live2D，并始终保留静态占位降级。

## 1. 外部输入

准备三个仓库外或 Git 忽略的路径：

- Cubism SDK for Native 5-r.5；
- GDCubism v0.9.1 commit `60e9c61ed20d08ec19b2cb80fb492ce6344927c6`；
- SCons 4.7.0 虚拟环境中的 `scons.exe`。

设置当前终端环境变量：

```powershell
$env:CUBISM_SDK_NATIVE_DIR = "<CubismSdkForNative-5-r.5>"
$env:GDCUBISM_SOURCE_DIR = "<pinned gd_cubism checkout>"
$env:SCONS_BIN = "<SCons 4.7.0 virtual environment>\Scripts\scons.exe"
```

脚本会验证 SDK metadata、GDCubism commit、SCons 版本、MSVC v143 和兼容补丁。缺失或不匹配时立即停止，不会联网下载或安装软件。

## 2. 构建和 staging

```powershell
pwsh ./scripts/build-live2d-native.ps1
pwsh ./scripts/stage-live2d-local.ps1
```

构建脚本幂等应用 `patches/gdcubism-v0.9.1-cubism-native-5-r5.patch`，并构建 Debug/Release DLL。staging 脚本只将 DLL 和必需 shader 复制到被 Git 忽略的 `addons/gd_cubism/`，并刷新已暂存 shader 的时间戳，确保 Godot 不会继续使用旧的本地着色器缓存。

公共 export preset 明确排除该目录；Portable 打包还会拒绝常见 Live2D 模型、源工程和原生二进制文件。

## 3. 本地模型配置

复制示例：

```powershell
Copy-Item ./appsettings.Local.example.json ./appsettings.Local.json
```

编辑被忽略的 `appsettings.Local.json`：

```json
{
  "DesktopPet": {
    "Live2D": {
      "Enabled": true,
      "ModelRoot": "<仓库外模型目录的绝对路径>",
      "ManifestFile": "pet.manifest.json",
      "DisplayHeight": 0,
      "MaskViewportSize": 512
    }
  }
}
```

把 `scripts/templates/pet.manifest.local.example.json` 复制到外部模型根目录，命名为 `pet.manifest.json`，然后按模型实际内容填写：

- `runtime.model_file`：模型根目录内的相对 model3 路径；
- `parameters`：11 个 M2 语义参数到 Cubism 参数 ID 的映射；
- `motions` / `expressions`：受支持的高层动作映射；
- `hit_areas`：model3 HitArea 名称、Drawable ID 和点击动作；
- `behavior`：有界的移动速度、距离、重力、落地时间和点击判定阈值。

Manifest 不能包含绝对路径、AI 指令或可执行行为。加载器拒绝仓库内模型、绝对/`..` 越界路径、未知动作名、错误 model3 版本、缺失 moc3/纹理，以及越界的 Motion、Expression、Physics、Pose、DisplayInfo 和 Sound 引用。非关键 Motion/Expression 不存在时记录稳定警告并按本地回退链运行；必需 Idle、参数或有效 HitArea 缺失时使用静态占位图。

日志只记录模型 ID、计数和稳定错误码，不记录完整私人路径。

## 4. 验证和运行

```powershell
pwsh ./scripts/live2d-smoke.ps1
pwsh ./scripts/run-live2d-local.ps1
```

冒烟命令先在 headless 模式构建 C#，然后打开真实渲染窗口约三秒并自动关闭。运行命令则保持窗口打开，用于人工检查外观和交互。可见渲染阶段用于捕获 headless 场景加载无法可靠覆盖的原生 mesh/渲染生命周期错误。

当前 M2-A～M2-D 验证：

- GDExtension 注册；
- model3/moc3/纹理和引用资源加载；
- M2 必需参数存在；
- Idle Motion 存在并循环；
- 自动眨眼、呼吸和 Physics 节点启动；
- Manifest 的参数、Motion、Expression 和 HitArea 映射通过校验；
- 鼠标驱动头部/眼球注视，嘴型参数使用持有并释放的复用句柄；
- 点击使用当前 Live2D Drawable 网格三角形精确命中，不使用固定矩形猜测；
- 双击左右半边触发有边界的水平移动，普通拖放停留在松手位置，按住 Shift 松手执行重力下落与落地状态；
- 模型卸载和 Godot 退出没有 `ERROR`；
- 缺少配置、模型或运行时时安全显示静态占位图。

Windows 上的 `WindowSetMousePassthrough` 同时会裁掉多边形外的绘制内容，因此 Live2D 加载成功后会用模型 canvas 矩形替换 M1 静态占位图轮廓。这样可保证全身模型完整显示，并让矩形外透明区域继续穿透。canvas 矩形内部再使用模型当前 HitArea 网格做精确点击/拖拽判定；矩形内部的透明缝隙受 Windows 裁剪机制限制，暂时不能继续转发给下层窗口。

### 人工交互检查

运行 `pwsh ./scripts/run-live2d-local.ps1` 后：

1. 在窗口内外移动鼠标，确认眼睛和头部平滑跟随且不会超出模型变形范围。
2. 分别短按脸、头发、胸前、裙子和腿部，确认只有真实 HitArea 接收操作，并播放对应反馈。
3. 快速连续点击，确认动作不会无限叠加；约 0.28 秒内的重复反馈会被限流。
4. 双击角色左半边或右半边，确认窗口向相应方向移动约 160 像素，且不越过当前显示器工作区。
5. 把角色拖到桌面中上部后普通松开，确认角色停留在该位置并可在重启后恢复。
6. 再次拖动角色，按住 `Shift` 松开，确认窗口下落到当前显示器任务栏上方并进入落地状态。

嘴型参数通道已经实现，并已通过显式的本地诊断循环验证；M2 当前没有聊天 UI，因此不新增联网或 AI 触发入口。当前本地声音不会由 DesktopPet 播放。

### 稳定性、性能与 Windows 系统状态

```powershell
pwsh ./scripts/live2d-lifecycle-stress.ps1
pwsh ./scripts/live2d-performance.ps1
pwsh ./scripts/live2d-dpi-check.ps1 -ExpectedScalePercent 100
pwsh ./scripts/live2d-dpi-check.ps1 -ExpectedScalePercent 125
pwsh ./scripts/live2d-dpi-check.ps1 -ExpectedScalePercent 150
pwsh ./scripts/live2d-sleep-resume.ps1
```

生命周期脚本在同一个 Godot 进程中执行 10 次模型卸载/重载和 10 次隐藏/显示，并拒绝 `ERROR`、ObjectDB、RID 和泄漏标记。性能脚本默认执行 1800 秒可见 Idle、120 秒隐藏对照和恢复检查，每 10 秒记录一次进程 CPU、GPU engine、工作集、私有内存和 GPU 内存。CSV、JSON 与 Markdown 报告写入被 Git 忽略的 `artifacts/verification/`。

隐藏主窗口后，Presentation 会将整个 Live2D 视觉树切换到 `Disabled` process mode，并停止光标和参数更新；显示后恢复处理并重新进入中性 Idle。DPI 脚本不会修改系统缩放，它只在当前缩放恰好等于请求值时启动模型并记录真实窗口 DPI/物理尺寸。睡眠脚本也不会擅自让电脑休眠；它等待用户从 Windows 电源菜单执行一次睡眠，恢复后确认进程存活，再要求用户检查动画、执行一次托盘 Hide/Show 并从托盘退出。

### 本地 Release Portable

```powershell
pwsh ./scripts/export-live2d-local.ps1
pwsh ./scripts/package-live2d-local.ps1 -LocalUseOnly
pwsh ./scripts/live2d-portable-smoke.ps1
```

该流程只生成被 Git 忽略的私人本地包。它仅包含 Release GDExtension，校验文件哈希并排除 Debug、源码、中间产物和创作工程。当前模型没有随附再分发许可证，因此生成包禁止发布或分享；公共 Portable 始终使用静态占位图。

## 5. 当前本地模型

2026-07-23 的本地验证模型使用 model3 v3 / moc3 4.0，包含 86 meshes、72 parameters、6 motion groups、7 expressions、5 hit areas 和 12 physics settings。11 个 M2 必需参数全部存在。本地 Manifest 启用了 1 个 Idle、5 个点击 Motion、3 个 Expression 和全部 5 个 HitArea。模型本身没有专门的 walk/fall/land Motion，因此这些状态执行窗口移动并按 Manifest 回退为中性 Idle。

该模型仅作为用户本地模型，不进入 Git、公共 CI 或公共 Portable 包。模型目录没有随附许可证或 README，因此本项目不主张其再分发权，也不启用随附声音。
