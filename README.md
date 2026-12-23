# MK500-MouseDrive（汉王 MK500 按键助手）

中国移动赠品-鼠标汉王砚鼠。

## 快速开始（直接下载运行）

无需自己编译，前往 [Releases 发布页](https://github.com/owlshadowwhite/MK500-MouseDrive/releases/latest) 下载打包好的程序即可使用（适用于 64 位 Windows）：

- **方式一：单文件绿色版（最简单）**  
  直接下载 [`MK500.exe`](https://github.com/owlshadowwhite/MK500-MouseDrive/releases/latest/download/MK500.exe)，**双击即可直接运行**。程序会在后台监听鼠标连接，连上鼠标后任务栏右下角托盘会出现「MK500 按键助手」图标。
- **方式二：完整安装包（含开机自启）**  
  下载 [`MK500-Windows-x64.zip`](https://github.com/owlshadowwhite/MK500-MouseDrive/releases/latest/download/MK500-Windows-x64.zip)（不含语音解码库）或 [`MK500-Windows-x64-with-decoder.zip`](https://github.com/owlshadowwhite/MK500-MouseDrive/releases/latest/download/MK500-Windows-x64-with-decoder.zip)（已包含 `audio_decoder.dll`），完整解压后**双击 `Install.cmd`**（无需管理员权限），即可自动安装、配置开机自启并立即启动；也可以直接双击解压后的 `MK500.exe` 运行。如需单独下载解码库，可从 Release 附件获取 [`audio_decoder.dll`](https://github.com/owlshadowwhite/MK500-MouseDrive/releases/latest/download/audio_decoder.dll) 放在 `MK500.exe` 同目录。

> 提示：由于是开源自编译程序未购买商业代码签名，首次双击运行如遇 Windows SmartScreen 拦截提示，点击「更多信息」→「仍要运行」即可。

### 语音听写前置：安装 VB-CABLE（仅语音键需要）

如果需要使用鼠标的**语音听写键**，请先安装免费虚拟声卡驱动 **[VB-CABLE（官方下载页）](https://vb-audio.com/Cable/)**：
1. 打开 [VB-CABLE 官网](https://vb-audio.com/Cable/)，下载 Windows 版压缩包并完整解压；
2. 右键点击 `VBCABLE_Setup_x64.exe` → 选择**「以管理员身份运行」** → 点击 **Install Driver**；
3. 安装完成后**重启一次电脑**，之后按住鼠标语音键即可正常触发 Windows 听写（仅使用 AI 键无需安装 VB-CABLE）。

## 安装与卸载

1. 在 64 位 Windows 上完整解压安装 ZIP，双击 `Install.cmd`。安装无需管理员权限（若旧版正在运行会自动优雅退出后覆盖更新）。
2. 安装程序将 `MK500.exe` 与图形化卸载工具 `Uninstall.exe` 放到 `%LOCALAPPDATA%\MK500 Button Helper`，立即启动连接监视器、创建当前用户的登录启动快捷方式，并自动注册到 Windows **「设置 → 应用 → 已安装的应用」**。
3. **如何完美卸载（零残留、无需管理员权限）**：任选以下三种方式之一，都会自动结束运行中的 `MK500.exe`（含后台监视器）、删除开机自启、清理系统应用列表项与安装目录（默认同时清理个人配置与日志）：
   - **方式一（最推荐）**：在 Windows **「设置 → 应用 → 已安装的应用」**中搜索 **「汉王 MK500 按键助手」** → 点击 **卸载**；
   - **方式二**：直接双击安装目录或解压目录中的 **`Uninstall.exe`**；
   - **方式三**：右键点击右下角托盘图标 → 点击 **「卸载 MK500…」**。

AI 键需要当前用户已安装 Antigravity 桌面版（默认识别 `%LOCALAPPDATA%\Programs\Antigravity\Antigravity.exe` 等标准路径，也可在 `MK500.exe` 旁新建 `antigravity.path` 写入自定义路径）。语音键另需 [VB-CABLE](https://vb-audio.com/Cable/) 和汉王原厂的 `audio_decoder.dll`。使用公开版安装包时，可从合法取得的原厂软件中找到这个 DLL，放在 `Install.cmd` 旁再安装，也可以将其复制到已安装的 `MK500.exe` 旁。

## 使用

登录 Windows 后，MK500 连接监视器会在后台运行。它根据鼠标的蓝牙输入接口或 2.4G 接收器的无线状态启动和退出按键助手。如果登录时 2.4G 接收器已经插着，移动一下鼠标即可确认连接。

双击 `MK500.exe` 运行后，任务栏通知区域会立即出现「MK500 按键助手」图标（如果图标被收起，点任务栏右下角的「^」）。**右键点击托盘图标**（或双击图标）可以：
- 点击 **「选择 AI 键应用…」**：自由勾选并配置 **1 个、2 个或 3 个**要启动的应用（支持浏览 `.exe`、桌面快捷方式 `.lnk`、网址，也支持一键从当前正在运行的窗口中选取），并可选择**「同时启动 / 唤出全部已选应用」**或**「依次轮流切换已选应用」**，保存后立即生效（配置保存在同目录的 `ai_apps.cfg`）。
- 点击 **「立即执行 AI 键」**：直接测试当前配置效果。
- 查看当前连接状态（蓝牙 / 2.4G / 等待连接）或退出程序。

从托盘手动退出后，可以双击 `MK500.exe` 恢复，也可以等鼠标下次连接。要关闭登录启动，按 `Win + R`，输入 `shell:startup`，删除其中的 `MK500 Button Helper` 快捷方式。

| 操作 | 效果 |
| --- | --- |
| 按住语音键 | 在文本框中按住，等 Windows 开始听写后对着鼠标说话，松开即停止。 |
| 按下 AI 键 | 按托盘中「选择 AI 键应用…」的配置，启动/唤出 1～3 个自定义应用（或依次轮流切换）；若目标已在前台再按一下可隐藏/最小化。未配置时默认适配 Antigravity。 |
| 左键、右键、中键和滚轮 | 由 Windows 按常规鼠标输入处理。 |

如果鼠标仍会触发厂商的网页命令，原项目在测试机上通过禁用对应的独立 HID 键盘接口来屏蔽该命令。

鼠标麦克风通过蓝牙或 2.4G 接收器发送声音。助手使用同目录的汉王 `audio_decoder.dll` 解码，并通过已安装的 VB-CABLE 将声音送给 Windows 听写。听写期间助手临时切换默认录音输入，松手后恢复原来的输入。音频在助手内存中转发。

助手适配 `HW mouse` 蓝牙配对、MK500 2.4G 接收器和 Antigravity 桌面版。语音和 AI 键在助手运行期间生效。

## 编译和打包

在 64 位 Windows 上运行 `build.cmd` 可编译 `MK500.exe`。如果正在从源码目录运行助手，先退出托盘助手并结束后台监视器。编译使用系统自带的 .NET Framework C# 编译器。

在项目目录运行以下命令，安装包会生成在 `dist` 下。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\package.ps1
```

默认生成 `MK500-Windows-x64.zip`。自用打包时，将自己取得的 `audio_decoder.dll` 放在项目根目录，并在命令末尾加 `-IncludeDecoder`，生成 `MK500-Windows-x64-with-decoder.zip`。
