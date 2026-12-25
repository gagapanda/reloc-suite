# Reloc Suite 三端定位工作台

Windows 控制台 + Android 定位 App（同时是 LSPosed/Xposed 模块）+ iOS SwiftUI 工程。

## 下载（v1.3.0）

- Windows 安装包：[RelocSuite-Setup.exe](https://github.com/gagapanda/reloc-suite/releases/download/v1.3.0/RelocSuite-Setup.exe)
- Android APK：[RelocSuite.apk](https://github.com/gagapanda/reloc-suite/releases/download/v1.3.0/RelocSuite.apk)
  - SHA-256：`97fbec34d8fa5cd4e9c4c99edea7dffee5b2b95ebb4ed987aed335bcac1f6dab`
- iOS：源码在 `ios/`，用 XcodeGen 生成工程；未签名 IPA 需在 macOS 上构建

## 光速虚拟机 / LSPosed 模式（v1.3 新增）

本 APK 同时是 LSPosed/Xposed 模块：`assets/xposed_init` → `com.relocsuite.android.xposed.XposedEntry`，manifest 带 `xposedmodule` 元数据，并通过 `content://com.relocsuite.android.location/current` 提供当前坐标与开关状态。

在光速虚拟机（VPhoneGaGa）里用微信小程序：

1. 虚拟机内需有已启用的 LSPosed（如果你之前已用「定位助手」作为模块，环境就已具备）。
2. 在虚拟机内安装 `RelocSuite.apk`，打开一次并允许定位权限。
3. 打开 LSPosed → 模块 → 启用「定位工作台」；作用域只勾选微信 `com.tencent.mm`（不要勾系统框架），然后强制停止并重启微信。
4. 在定位工作台地图选点 → 点「确认」激活模块；再切到微信打开小程序。
5. 恢复真实位置：回到定位工作台点「停止模拟」。

模块在目标进程内替换：`LocationManager.getLastKnownLocation/getLastLocation/requestLocationUpdates/getProviders/isProviderEnabled`、`Location.getLatitude/getLongitude/getAccuracy/isMock/isFromMockProvider`、腾讯定位 `TencentLocation.getLatitude/getLongitude`、`WifiManager.getScanResults` / `WifiInfo`、`TelephonyManager.getCellLocation/getAllCellInfo`、`Settings` 的 `mock_location/development_settings_enabled/adb_enabled` 等。

## 地图与检查更新

Android v1.2+ 全屏高德地图选点（中心图钉、实时 WGS-84 坐标、搜索、卫星图、校区地标列表、确认后自动模拟），预置四川师范大学成龙校区/狮子山校区及 15 个校内地标。Android 主界面、Windows 设置页、iOS 工具页均支持检查更新。

> 仅用于自有设备的功能测试与学习，请勿用于考勤代签等违规用途。