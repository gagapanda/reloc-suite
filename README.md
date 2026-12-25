# Reloc Suite 三端定位工作台

Windows 控制台 + Android 定位 App（同时是 LSPosed/Xposed 模块）+ iOS SwiftUI 工程。

## 下载（v1.5.0）

- Windows 安装包：[RelocSuite-Setup.exe](https://github.com/gagapanda/reloc-suite/releases/download/v1.5.0/RelocSuite-Setup.exe)
- Android APK：[RelocSuite.apk](https://github.com/gagapanda/reloc-suite/releases/download/v1.5.0/RelocSuite.apk)
  - SHA-256：`149337d9b6b7b85e56dbb6c17937480404d1f18a5bb6e8aebedf3b90258b87ab`
- iOS：源码在 `ios/`，用 XcodeGen 生成工程；未签名 IPA 需在 macOS 上构建

## 界面（v1.5）

Android 主界面精简为：地图选点 → 川师成龙/狮子山快捷点 → 目标坐标与开始/停止 → 运行状态与 LSPosed 模块状态 → 使用提示。已移除路线模拟、加入路线、GPX 等校园跑相关入口。Windows 侧边栏同步移除路线页。

## 光速虚拟机 / LSPosed 模式

本 APK 同时是 LSPosed/Xposed 模块：`assets/xposed_init` → `com.relocsuite.android.xposed.XposedEntry`，通过 `content://com.relocsuite.android.location/current` 读取坐标与开关。

1. 虚拟机内需有已启用的 LSPosed。
2. 虚拟机内安装 `RelocSuite.apk`，打开一次并允许定位权限。
3. LSPosed → 模块 → 启用「定位工作台」；作用域只勾微信 `com.tencent.mm`；强制停止并重启微信。
4. 定位工作台地图选点 → 「确认」；主界面显示「模块已接入：com.tencent.mm」表示微信进程已加载 hook。
5. 回到微信打开小程序；恢复真实位置时在定位工作台点「停止模拟」。

> 仅用于自有设备的功能测试与学习。