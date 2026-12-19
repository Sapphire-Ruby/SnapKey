<p align="center">
  <img src="docs/snapkey.svg" width="100%" alt="SnapKey · 按住 CapsLock，依次按 D D Q，把窗口移到右侧屏幕的左上角">
</p>

# SnapKey · Windows 单手分屏

**左手按键，右手不用离开鼠标。** 按住 <kbd>CapsLock</kbd>，按 <kbd>A</kbd> 把当前窗口放到左半屏，按 <kbd>Q</kbd> 放到左上角。想去另一块屏幕？先连按两下方向键，再选位置。松开时，窗口就落在蓝色预览区域。

**[下载 Windows 版 EXE · 83 KiB](https://github.com/Sapphire-Ruby/SnapKey/releases/download/v0.3.0/SnapKey-v0.3.0.exe)**　·　[完整包（含源码）](https://github.com/Sapphire-Ruby/SnapKey/releases/download/v0.3.0/SnapKey-v0.3.0-windows.zip)　·　[版本记录](https://github.com/Sapphire-Ruby/SnapKey/releases)　·　[English](README.en.md)　·　[MIT](LICENSE)

Windows 10 / 11 · .NET Framework 4.8+ · 单文件免安装 · 离线运行 · 中文界面

## 第一次使用

1. 运行 `SnapKey-v0.3.0.exe`，点击 **隐藏到托盘**，切换到要移动的窗口。
2. 按住 <kbd>CapsLock</kbd>，按一个位置键。看一眼蓝色预览，松开 <kbd>CapsLock</kbd> 完成分屏。按 <kbd>Esc</kbd> 可以取消。
3. 想换键位或调整比例时，双击托盘图标，打开 **自定义设置**。
4. 如有需要，在首页右下角开启 **开机自启动**。下次登录 Windows，SnapKey 会直接进入托盘，不弹出主面板。

单点 <kbd>CapsLock</kbd> 仍可切换大小写。默认配置保留 <kbd>Ctrl</kbd> 和 <kbd>Alt</kbd> 组合键。关闭面板后软件仍在运行，右键托盘图标可暂停快捷键或退出。

![SnapKey v0.3.0 主面板，右下角可以切换预览、三竖栏和开机自启动](docs/panel.png)

## 记住左右两列就能分屏

键盘上的 <kbd>Q</kbd> <kbd>A</kbd> <kbd>Z</kbd> 控制左侧，<kbd>E</kbd> <kbd>D</kbd> <kbd>C</kbd> 控制右侧。中间的 <kbd>S</kbd> 用来最大化。以下操作都先按住 **CapsLock**。

| 布局 | 左 | 中 | 右 |
| --- | :---: | :---: | :---: |
| 上方两个角 | **Q** 左上 | | **E** 右上 |
| 左右分屏 | **A** 左侧 | **S** 最大化 | **D** 右侧 |
| 下方两个角 | **Z** 左下 | | **C** 右下 |
| 三竖栏（可选） | **1** 左栏 | **2** 中栏 | **3** 右栏 |

### 哪种布局适合你的桌面？

![三组比例示例，左右 2 比 1、等分四角、三竖栏 1 比 2 比 1。字母和数字表示对应位置键](docs/layouts.svg)

- **一边写作，一边查资料**　左右宽度设成 `2∶1`，用 A 放文档，用 D 放参考网页。
- **对照四个窗口**　左右宽度和上下高度都用 `1∶1`。依次选中各窗口，用 Q、E、Z、C 分别放到四角。
- **大屏上保留主工作区**　在首页开启三竖栏，宽度填 `1∶2∶1`。用 2 把编辑器放中间，两侧分别放文件和笔记。

图中是三种布局示例。默认左右等宽、上下等高，三竖栏默认关闭。每次只移动当前窗口，其他窗口保持原位。

## 从一块屏幕移到另一块

SnapKey 按 Windows 显示设置中的实际排列寻找相邻屏幕。连按时保持触发键按下，每次按完字母都松开，不需要抢时间。

| 操作 | 按键顺序 |
| --- | --- |
| 向左或向右换屏 | <kbd>A</kbd> <kbd>A</kbd> 或 <kbd>D</kbd> <kbd>D</kbd> |
| 向上或向下换屏 | <kbd>W</kbd> <kbd>W</kbd> 或 <kbd>S</kbd> <kbd>S</kbd> |
| 放到右侧屏幕的左上角 | <kbd>D</kbd> <kbd>D</kbd> <kbd>Q</kbd> |
| 在右侧屏幕最大化 | <kbd>D</kbd> <kbd>D</kbd> <kbd>S</kbd> |

**S 按一次最大化，按两次向下换屏。** 松开触发键时才执行操作。只换屏时默认保留相对位置和大小。目标方向没有屏幕时，窗口留在原位。也可以开启边缘循环，让窗口从一端回到另一端。跨屏需要 Windows 使用扩展桌面。

## 自定义设置

点开下面的选项可以查看对应界面。进入编辑页会暂停分屏快捷键。点击 **保存并应用** 后生效，**恢复推荐配置** 会重置分屏选项，离开设置页前可以撤销恢复。开机自启动开关保持不变。

<details>
<summary><b>快捷键</b>　改触发键、重新分配位置键、检查冲突</summary>

![触发键和动作绑定设置界面](docs/keys.png)

触发键可以选择 CapsLock、左右 Ctrl / Alt / Shift、Ctrl + Alt、Ctrl + Shift、Alt + Shift、ScrollLock、Insert、菜单键或 F1 至 F24。点击某个动作旁的键位再按新键。右键清空，Esc 放弃录入。可以增设取消键，Esc 始终有效。

软件会检查重复分配、触发键与动作重叠、跨屏单按与分屏冲突。单按和连按两次可共用一个键。关闭三竖栏后仍保留对应键位，若需另作他用可先清空。

使用标准修饰键时，保存前会检查可检测的 Windows 全局热键。其他应用内部快捷键和键盘钩子无法全部检测。例如，使用左 Ctrl 作触发键可能影响 Ctrl + C 复制。

</details>

<details>
<summary><b>分屏比例</b>　分别设置左右宽度、上下高度、三竖栏宽度</summary>

![分屏比例设置和实时预览](docs/ratios.png)

每项可以填写 1 到 999 之间的整数，表示相对份数。四角共用左右和上下分界线，三竖栏单独计算。设置对所有显示器生效，各屏按可用工作区计算，自动避开任务栏。

</details>

<details>
<summary><b>跨屏操作</b>　设置每个方向的按键、单按或连按、跨屏后的位置和边缘循环</summary>

![跨屏动作设置界面](docs/cross.png)

每个方向都能单独改键。跨屏后可保持原布局、最大化，或直接落在指定区域。松开触发键前仍可继续输入方向或位置键。

</details>

## v0.3.0 的后台占用

程序仍然只有一个 EXE。日常分屏只需要托盘进程。打开设置面板时，同一个 EXE 会启动一个临时进程来显示 WPF 界面。关闭面板后该进程退出，快捷键继续工作。

在同一台 Windows 10 电脑上，启用快捷键、关闭主面板后连续采样 60 秒，每版各取 61 个样本。以下为托盘进程的平均值，实际用量与运行环境、操作历史有关。

| 指标 | v0.2.0 | v0.3.0 |
| --- | ---: | ---: |
| 独占物理内存（专用工作集） | 36.1 MiB | 6.6 MiB |
| 总工作集（含共享页） | 97.0 MiB | 32.8 MiB |

两行不能相加。新版采样期间未测到可分辨的 CPU 时间增长。打开设置时，临时界面进程会额外使用内存。可以在托盘运行时用 `tests\Measure.ps1` 复测。

## 运行说明

- **下载与升级**　发布的 EXE 未做代码签名，可在 [发布页](https://github.com/Sapphire-Ruby/SnapKey/releases/tag/v0.3.0) 核对 SHA-256。升级前先从托盘退出旧版。v0.3.0 保留 v0.2 的自定义配置，也可读取 v0.1 的预览和三竖栏设置。
- **开机自启动**　默认关闭。开启后只在当前用户的 Windows 登录启动项中登记当前 EXE 和 `--tray` 参数。关闭开关可移除本版的启动项。移动、改名或升级前请先关闭开关，之后在新位置重新开启。删除 EXE 前也请先关闭该选项。
- **本地数据**　设置保存在 `%LOCALAPPDATA%\SnapKey\preferences.txt`。程序通过 Windows 低级键盘钩子识别组合键，不保存输入内容，不联网。暂停、编辑配置或退出时会移除钩子。
- **窗口兼容性**　固定大小、独占全屏、权限较高的窗口可能无法调整。应用自身的最小尺寸也会限制分屏。SnapKey 按工作区定位窗口，不创建系统贴靠组。
- **启动参数**　`--tray` 启动到托盘，`--paused` 暂停快捷键。

## 从源码构建

项目使用 C#、WPF 和 Win32。安装 .NET Framework 4.8 后，在项目根目录打开 Windows PowerShell，选择需要的命令。构建脚本使用框架自带的 C# 编译器，无需下载 NuGet 包。

```powershell
.\build.ps1                    # 编译 bin\SnapKey-v0.3.0.exe
.\build.ps1 -Test              # 编译并测试按键、配置与布局
.\build.ps1 -DesktopTest       # 加测真实窗口、最大化、设置页和托盘
.\build.ps1 -Stage             # 输出到 obj，适合程序仍在运行时使用
```

桌面测试只移动自行创建的测试窗口，自启动读写使用隔离测试项。v0.3.0 在 Windows 10 单屏环境通过桌面测试。多屏排列和循环换屏使用模拟坐标测试，混合缩放和热插拔还需要更多实机验证。

欢迎通过 [Issues](https://github.com/Sapphire-Ruby/SnapKey/issues) 反馈问题。请附上 Windows 版本、应用名称、屏幕排列和缩放比例、按键顺序以及预期结果。截图时请遮挡私人信息。

## 许可证

[MIT License](LICENSE) · Copyright © 2026 SnapKey contributors
