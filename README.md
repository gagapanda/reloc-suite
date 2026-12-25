# Reloc Suite 三端定位工作台

Windows 控制台 + Android 定位 App + iOS SwiftUI 工程。

## 下载（v1.1.0）

- Windows 安装包：[RelocSuite-Setup.exe](https://github.com/gagapanda/reloc-suite/releases/download/v1.1.0/RelocSuite-Setup.exe)
- Android APK：[RelocSuite.apk](https://github.com/gagapanda/reloc-suite/releases/download/v1.1.0/RelocSuite.apk)
  - SHA-256：`515ebea2070aa8b77ab6e2d70e131ee3c750cef0e6b60bf3ef901694fa4bc9c7`
  - 应用显示名「定位工作台」；装好后到「开发者选项 → 选择模拟位置信息应用」选它（不是旧版「定位助手」）
- iOS：源码在 `ios/`，用 XcodeGen 生成工程；未签名 IPA 需在 macOS 上构建
- 详细说明：[README 正文](https://github.com/gagapanda/reloc-suite/blob/main/README.md)

## Android 地图选点

v1.1 内置高德瓦片地图（需要联网），点地图任意位置会自动把 GCJ-02 换算为 WGS-84 再模拟。已预置：

- 四川师范大学成龙校区：WGS-84 `30.568071, 104.199646`
- 四川师范大学狮子山校区：WGS-84 `30.612683, 104.120209`

> 仅用于自有设备的功能测试与学习，请勿用于考勤代签等违规用途。