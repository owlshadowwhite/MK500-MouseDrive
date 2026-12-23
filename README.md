# MK500-MouseDrive（汉王 MK500 按键助手）

中国移动赠品-鼠标汉王砚鼠。

## 安装

1. 在 64 位 Windows 上完整解压安装 ZIP，双击 `Install.cmd`。安装无需管理员权限。
2. 安装程序将助手放到 `%LOCALAPPDATA%\MK500 Button Helper`，立即启动连接监视器，并创建当前用户的登录启动快捷方式。
3. 如需更新或卸载，先从托盘退出助手，再在任务管理器结束后台的 `MK500.exe` 监视器。更新时双击新包的 `Install.cmd`。卸载时，在解压目录打开命令提示符，运行 `Install.cmd -Uninstall`。

AI 键需要当前用户已安装 Antigravity 桌面版（默认识别 `%LOCALAPPDATA%\Programs\Antigravity\Antigravity.exe` 等标准路径，也可在 `MK500.exe` 旁新建 `antigravity.path` 写入自定义路径）。语音键另需 VB-CABLE 和汉王原厂的 `audio_decoder.dll`。使用公开版安装包时，可从合法取得的原厂软件中找到这个 DLL，放在 `Install.cmd` 旁再安装，也可以将其复制到已安装的 `MK500.exe` 旁。

## 使用

登录 Windows 后，MK500 连接监视器会在后台运行。它根据鼠标的蓝牙输入接口或 2.4G 接收器的无线状态启动和退出按键助手。如果登录时 2.4G 接收器已经插着，移动一下鼠标即可确认连接。

鼠标连接时，可以在任务栏通知区域找到「MK500 按键助手」图标。如果图标被收起，点任务栏右下角的「^」。从托盘手动退出后，可以双击 `MK500.exe` 恢复，也可以等鼠标下次连接。要关闭登录启动，按 `Win + R`，输入 `shell:startup`，删除其中的 `MK500 Button Helper` 快捷方式。

| 操作 | 效果 |
| --- | --- |
| 按住语音键 | 在文本框中按住，等 Windows 开始听写后对着鼠标说话，松开即停止。 |
| 按下 AI 键 | 打开或切换到 Antigravity；若当前已在前台，再按一下隐藏到系统托盘。 |
| 左键、右键、中键和滚轮 | 由 Windows 按常规鼠标输入处理。 |

如果鼠标仍会触发厂商的网页命令，原项目在测试机上通过禁用对应的独立 HID 键盘接口来屏蔽该命令。右键点击托盘图标可以查看连接方式和状态，也可以退出。

鼠标麦克风通过蓝牙或 2.4G 接收器发送声音。助手使用同目录的汉王 `audio_decoder.dll` 解码，并通过已安装的 VB-CABLE 将声音送给 Windows 听写。听写期间助手临时切换默认录音输入，松手后恢复原来的输入。音频在助手内存中转发。

助手适配 `HW mouse` 蓝牙配对、MK500 2.4G 接收器和 Antigravity 桌面版。语音和 AI 键在助手运行期间生效。

## 编译和打包

在 64 位 Windows 上运行 `build.cmd` 可编译 `MK500.exe`。如果正在从源码目录运行助手，先退出托盘助手并结束后台监视器。编译使用系统自带的 .NET Framework C# 编译器。

在项目目录运行以下命令，安装包会生成在 `dist` 下。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\package.ps1
```

默认生成 `MK500-Windows-x64.zip`。自用打包时，将自己取得的 `audio_decoder.dll` 放在项目根目录，并在命令末尾加 `-IncludeDecoder`，生成 `MK500-Windows-x64-with-decoder.zip`。
