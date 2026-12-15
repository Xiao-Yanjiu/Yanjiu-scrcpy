# Windows x64 兼容预览版 r13

本目录保存 r13 的兼容层源码和打包入口。仓库中的主工程继续提供原版源码，r13 以提交 391837e 对应的 desktop-2026-11-23 Windows 发布包为输入。直接构建主工程不会自动套用这些改动。

## 构建

在 Windows x64 上使用较短的仓库路径。需要 Git、Python 3.10、Node.js 22 和 npm，以及 Windows 的 .NET Framework 3.5 和 4.x 编译环境。进入本目录后运行

```powershell
npm install --ignore-scripts --no-audit --no-fund
python build.py
```

构建脚本会按 inputs.json 下载并校验原版程序、Electron 22.3.27、Platform Tools、Windows SDK 和 Google USB Driver。也可预先将文件按清单名称放入 inputs。输出在 out 目录。重复构建前请移走旧的 out 目录。C# 编译结果和压缩包时间戳可能不同。

## 维护

- src/desktop-runtime.cjs 负责 ADB 选择、独立端口、连接检测、驱动提示与应用栏窗口逻辑。
- src/main.patch 和 src/preload.patch 应用于转换后的 Electron 主进程和预加载脚本。前端 JS 和 CSS 为 r13 实际使用的打包后资源，文件名对应固定基线。更新主工程后应重新适配。
- src/Usb12.cs 是只针对缺驱动 ADB 接口的检测和安装工具。优先使用系统匹配的 Microsoft WinUSB，兼容安装使用 Google 签名 INF 和微软组件。部分机型需要厂商驱动。安装由用户确认，需要管理员权限。
- src/bridge12.cs 是 Win7 窗口桥接程序，其他 Windows 版本使用 src/desktop-window.ps1。
- 内置 ADB 在 Win7 使用 33.0.3，在 Win10、Win11 使用 37.0.0。选择外部 adb.exe 会使用 5037 端口。切换后重启程序生效。

## 验证范围

在 Win11 隔离配置中用模拟设备连续打开应用栏三次，确认每次只触发一次显示。没有完成 Win7、Win10 真机回归、缺驱动设备安装及全部投屏交互测试。此版本为兼容旧系统采用旧版 Electron，请仅用于可信设备及本地内容。
