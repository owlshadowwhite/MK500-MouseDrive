# MK500-MouseDrive（汉王 MK500 按键助手）

中国移动赠品-鼠标汉王砚鼠的 Windows 按键助手，支持蓝牙（`HW mouse`）与 2.4G 接收器双模连接。

## 主要功能

- **自定义 AI 键应用**：右键系统托盘图标即可自由勾选并配置 **1～3 个**目标应用、快捷方式或网址，支持「同时启动 / 唤出」或「依次轮流切换」，未配置时默认适配 Antigravity。
- **语音听写键**：按住鼠标语音键即可通过 Windows 听写输入文字，松开自动停止并恢复原有录音设备（需安装 VB-CABLE 与解码库 `audio_decoder.dll`）。
- **无感后台驻留与一键卸载**：免管理员权限安装与开机自启，内置独立图形化卸载工具 `Uninstall.exe`，支持从 Windows「设置 → 应用」零残留卸载。

## 快速开始（直接下载使用）

前往 [Releases 发布页](https://github.com/owlshadowwhite/MK500-MouseDrive/releases/latest) 下载对应版本（仅适用于 64 位 Windows）：

- **方式一：完整安装包（推荐，含开机自启与图形化卸载工具）**  
  - 含语音解码库（开箱即用）：下载 [`MK500-Windows-x64-with-decoder.zip`](https://github.com/owlshadowwhite/MK500-MouseDrive/releases/latest/download/MK500-Windows-x64-with-decoder.zip)
  - 公开版（不含语音解码库）：下载 [`MK500-Windows-x64.zip`](https://github.com/owlshadowwhite/MK500-MouseDrive/releases/latest/download/MK500-Windows-x64.zip)（如需语音键，可另下 [`audio_decoder.dll`](https://github.com/owlshadowwhite/MK500-MouseDrive/releases/latest/download/audio_decoder.dll) 放到同目录）  
  完整解压后**双击 `Install.cmd`**（无需管理员权限），程序会自动安装到 `%LOCALAPPDATA%\MK500 Button Helper`、配置当前用户开机自启、注册到 Windows 系统应用列表并立即启动。覆盖更新时直接运行新版 `Install.cmd` 即可，旧进程会自动退出。

- **方式二：单文件绿色版（免安装）**  
  直接下载 [`MK500.exe`](https://github.com/owlshadowwhite/MK500-MouseDrive/releases/latest/download/MK500.exe) **双击即可运行**（如需独立卸载清理工具也可下载 [`Uninstall.exe`](https://github.com/owlshadowwhite/MK500-MouseDrive/releases/latest/download/Uninstall.exe)）。

> 提示：程序为开源自编译，未购买商业代码签名。首次双击运行如遇 Windows SmartScreen 拦截提示，点击「更多信息」→「仍要运行」即可。

### 语音听写前置：安装 VB-CABLE（仅语音键需要）

如果仅使用 AI 键，可跳过此步骤；如需使用**语音听写键**，请先安装免费虚拟声卡驱动 **[VB-CABLE（官方下载页）](https://vb-audio.com/Cable/)**：

1. 打开 [VB-CABLE 官网](https://vb-audio.com/Cable/)，下载 Windows 版压缩包并完整解压；
2. 右键点击 `VBCABLE_Setup_x64.exe` → 选择**「以管理员身份运行」** → 点击 **Install Driver**；
3. 安装完成后**重启一次电脑**，之后按住鼠标语音键即可正常触发 Windows 听写。

## 使用说明

双击运行或开机自启后，任务栏右下角通知区域会立即显示「MK500 按键助手」图标（若被收起，点击任务栏右下角的「^」查看）。如果登录时 2.4G 接收器已插着，移动一下鼠标即可完成连接识别。

**右键点击（或双击）托盘图标**可以：

- **选择 AI 键应用…**：自由勾选并配置 **1～3 个**目标程序（支持浏览 `.exe`、快捷方式 `.lnk`、网址，也支持一键从当前正在运行的窗口中选取），并切换「同时启动 / 唤出全部已选应用」或「依次轮流切换已选应用」，保存后立即生效（配置存于同目录 `ai_apps.cfg`）。
- **立即执行 AI 键**：直接测试当前配置效果。
- **查看状态 / 卸载 MK500… / 退出**：查看当前连接方式（蓝牙 / 2.4G / 等待连接），一键拉起卸载工具或退出程序。

| 按键操作 | 效果 |
| --- | --- |
| 按住语音键 | 在文本框中按住，待 Windows 开始听写后对着鼠标说话，松开即停止并恢复原录音设备。 |
| 按下 AI 键 | 按「选择 AI 键应用…」配置启动或唤出 1～3 个应用（若目标已在前台，再按可隐藏/最小化）。 |
| 左键、右键、中键与滚轮 | 由 Windows 按常规鼠标输入处理。 |

## 完美卸载（零残留、无需管理员权限）

任选以下三种方式之一，均会自动结束运行中的 `MK500.exe`（含后台监视器）、删除开机自启快捷方式、清理系统应用列表项与安装目录（默认同时清理个人配置与日志）：

1. **系统设置卸载（推荐）**：打开 Windows **「设置 → 应用 → 已安装的应用」**，搜索 **「汉王 MK500 按键助手」** → 点击 **卸载**；
2. **托盘右键卸载**：右键右下角「MK500 按键助手」图标 → 点击 **「卸载 MK500…」**；
3. **直接运行卸载工具**：双击安装目录或解压目录中的 **`Uninstall.exe`**。

> 说明：如曾单独安装第三方虚拟声卡 **VB-CABLE**，卸载工具不会自动移除该驱动；如需清理请在 Windows「已安装的应用」中单独卸载。

## 注意事项

- 鼠标麦克风音频仅在本地内存中经 `audio_decoder.dll` 解码并通过 VB-CABLE 转发给 Windows 听写，不上传云端。
- 如果按下特殊键时仍会弹出厂商默认网页，可在 Windows 设备管理器中禁用该鼠标对应的独立 HID 键盘接口以屏蔽原厂网页命令。
