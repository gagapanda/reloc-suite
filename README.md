# Reloc Suite 三端定位工作台

Windows 控制台 + Android 定位 App（同时是 LSPosed/Xposed 模块）+ iOS SwiftUI 工程。

## 下载（v1.4.0）

- Windows 安装包：[RelocSuite-Setup.exe](https://github.com/gagapanda/reloc-suite/releases/download/v1.4.0/RelocSuite-Setup.exe)
- Android APK：[RelocSuite.apk](https://github.com/gagapanda/reloc-suite/releases/download/v1.4.0/RelocSuite.apk)
  - SHA-256：`177ee91b1cfc203d062cd564568b6a210867bffa3d4b543f4741481f811a77c4`
- iOS：源码在 `ios/`，用 XcodeGen 生成工程；未签名 IPA 需在 macOS 上构建

## 光速虚拟机 / LSPosed 模式

本 APK 同时是 LSPosed/Xposed 模块：`assets/xposed_init` → `com.relocsuite.android.xposed.XposedEntry`，通过 `content://com.relocsuite.android.location/current` 读取坐标与开关。

1. 虚拟机内需有已启用的 LSPosed（之前用过「定位助手」模块说明环境已具备）。
2. 虚拟机内安装 `RelocSuite.apk`，打开一次并允许定位权限。
3. LSPosed → 模块 → 启用「定位工作台」；作用域只勾微信 `com.tencent.mm`；强制停止并重启微信。
4. 定位工作台地图选点 → 「确认」；主界面「LSPosed 模块 / 光速虚拟机」卡片显示「模块已接入：com.tencent.mm」表示微信进程已加载 hook。
5. 回到微信打开小程序；恢复真实位置时在定位工作台点「停止模拟」。

## 地图与检查更新

全屏高德地图（中心图钉、实时 WGS-84 坐标、搜索、卫星图、校区地标、确认后自动模拟），预置四川师范大学成龙校区/狮子山校区及 15 个校内地标。Android 主界面、Windows 设置页、iOS 工具页均支持检查更新。

> 仅用于自有设备的功能测试与学习，请勿用于违规用途。