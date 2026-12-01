# 奶娃 · 上班鼓励器

<img src="docs/preview.png" width="720">

一只住在桌面右下角的奶娃。外表是个卖萌桌宠，实际干的是打卡、倒计时、提醒你起来动动的活。

形象、动作和音效来自 [LIN4RUN/naiwa-desktop-pet](https://github.com/LIN4RUN/naiwa-desktop-pet)（MIT），
本仓库只包含自己写的代码，不含任何素材文件。

## ⬇️ 直接下载（最省事）

**[下载 v1.0 开箱即用包（约 150MB）](https://github.com/phanminhquan85753-max/naiwa-work-buddy/releases/download/v1.0/naiwa-pet-v1.0.zip)**

完整解压 → 双击 `奶娃上班鼓励器.exe` → 完成。不用编译、不用跑脚本，Win10 / Win11 自带 .NET Framework 4.8。

懒得手动操作？把这句话丢给豆包（本地电脑模式），它自己会下载、解压、启动：

> 你好豆包，帮我下载 GitHub 上 phanminhquan85753-max 的 naiwa-work-buddy 最新 Release，解压到桌面，然后运行里面的 exe

这个包里带着原作的动画帧和音效（约 140MB），只适合个人学习交流。只要代码的话，走下面的源码构建。

## 它会做什么

- **上班签到**：记下第一次打开的日子，之后显示「陪伴第 N 天」
- **下班倒计时**：头顶的药丸一直显示还有多久下班（默认 10:00–22:00）
- **久坐提醒**：每 45 分钟举牌「起来动动」，同时弹托盘通知
- **整点鼓励**：每到整点冒一句鼓励的话，并跳一段（播原作的 dance.mp3）
- **闲时溜达**：隔一阵子在桌面底部横着走两步，碰到屏幕边缘掉头
- **到点庆祝**：下班时间自动撒花
- **全屏隐藏**：看视频、玩游戏全屏时会自己躲起来，退出全屏再出现
- **托盘**：双击托盘图标让奶娃归位，右键退出

## 交互

| 操作 | 效果 |
| --- | --- |
| 单击奶娃 | 跳一下 |
| 双击奶娃 | 捧腹大笑，播原版笑声 |
| 按住拖动 | 随便挪，松手受重力落到地上 |
| 右键奶娃 | 菜单：大小 / 透明度 / 声音 / 倒计时 / 跳一段 / 工作时间 / 开机自启 / 退出 |

## 源码构建（进阶）

### 1. 准备素材

素材体积大（约 120MB）且版权归原作者，所以没放进仓库。运行一次脚本自动下载解包：

```powershell
powershell -ExecutionPolicy Bypass -File setup-assets.ps1
```

脚本会从作者的 Release 拉 `naiwa-pet-v2.5.1-portable.zip`（187MB），
把里面的 `.nwp` 素材包解成 `assets\idle / laugh / rest / sad / walk / dance`
和 `sound\laugh.wav / cry.wav / dance.mp3`。

### 2. 编译

双击 `build.bat`，或者手动：

```
csc /target:winexe /codepage:65001 /optimize+ /platform:anycpu ^
    /out:"naiwa-pet.exe" ^
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Core.dll ^
    src\NaiwaPet.cs
```

只用 Windows 自带的 .NET Framework 4.x 编译器（`%windir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`），
不需要装 .NET SDK，也不需要 Visual Studio。

### 3. 运行

双击 `naiwa-pet.exe`。第一次会自动生成 `settings.ini`。

## 技术要点

- **异形透明窗口**：WinForms + `UpdateLayeredWindow`，窗口样式 `WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE`，不抢焦点、不占任务栏
- **位图推送**：直接用 `CreateDIBSection` 建 DIB 段、手写预乘 alpha 再交给 `UpdateLayeredWindow`，绕开 `Bitmap.GetHbitmap()` 在转 DDB 时触发的 GDI 颜色抖动
- **缩放防摩尔纹**：原素材带 3D 渲染噪点，缩小用面积平均（先精确减半，再双三次微调），放大时才直接高质插值
- **素材格式**：`.nwp` 就是个 ZipArchive，里面是 `metadata.json` + 一堆 `0000.png`、`0001.png` 帧序列
- **音效**：wav 走 `System.Media.SoundPlayer`，mp3 走 `winmm.dll` 的 MCI 接口

## 素材与版权

形象、动作、音效均来自 [LIN4RUN/naiwa-desktop-pet](https://github.com/LIN4RUN/naiwa-desktop-pet)，MIT License。

原作者说明：素材形象如涉及第三方版权，商用前请自行确认；个人学习交流不受影响。

本仓库代码为 MIT License，**不含**任何来自原作的素材文件。
