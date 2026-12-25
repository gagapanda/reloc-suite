# Reloc Suite 三端定位工作台

Windows 控制台 + Android 定位 App（同时是 LSPosed/Xposed 模块）+ iOS SwiftUI 工程 + RelocSpace 单 APK 容器 POC。

## 下载（v1.7.0）

- Windows 安装包：[RelocSuite-Setup.exe](https://github.com/gagapanda/reloc-suite/releases/download/v1.7.0/RelocSuite-Setup.exe)
- Android APK：[RelocSuite.apk](https://github.com/gagapanda/reloc-suite/releases/download/v1.7.0/RelocSuite.apk)
  - SHA-256：`dae56e1b539436c347451f1e2ad9842500cb19093b78c6ade3aac8971e589654`
- 单 APK 容器 POC：[RelocSpace-1.0.0-poc.apk](https://github.com/gagapanda/reloc-suite/releases/download/v1.7.0/RelocSpace-1.0.0-poc.apk)
- iOS：源码在 `ios/`，用 XcodeGen 生成工程；未签名 IPA 需在 macOS 上构建

## 应用内更新（v1.7 新增）

Android 主界面右上角「检查更新」：发现新版本后直接在应用内下载 `RelocSuite.apk`，下载完成拉起系统安装器；首次会要求允许「定位工作台」安装未知应用。Windows 设置页「检查更新」会直接下载 `RelocSuite-Setup.exe` 并启动安装程序。

## 光速虚拟机 / LSPosed 模式

本 APK 同时是 LSPosed/Xposed 模块：`assets/xposed_init` → `com.relocsuite.android.xposed.XposedEntry`，通过 `content://com.relocsuite.android.location/current` 读取坐标与开关。

1. 虚拟机内需有已启用的 LSPosed。
2. 虚拟机内安装 `RelocSuite.apk`，打开一次并允许定位权限。
3. LSPosed → 模块 → 启用「定位工作台」；作用域只勾微信 `com.tencent.mm`；强制停止并重启微信。
4. 定位工作台地图选点 → 「确认」；主界面显示「模块已接入：com.tencent.mm」表示微信进程已加载 hook。
5. 回到微信打开小程序；恢复真实位置时在定位工作台点「停止模拟」。

## 单 APK 容器 POC

`RelocSpace-1.0.0-poc.apk` 基于 SpaceCore SDK：一个 APK 内置虚拟空间，克隆/导入微信后直接用容器定位 API 设置位置，不需要 LSPosed/Root/光速虚拟机。属于预发布原型，微信登录/小程序兼容性需真机验证。

> 仅用于自有设备的功能测试与学习。