# Reloc Suite 三端定位工作台

Windows 控制台 + Android 定位 App + iOS SwiftUI 工程。

## 下载（v1.2.0）

- Windows 安装包：[RelocSuite-Setup.exe](https://github.com/gagapanda/reloc-suite/releases/download/v1.2.0/RelocSuite-Setup.exe)
- Android APK：[RelocSuite.apk](https://github.com/gagapanda/reloc-suite/releases/download/v1.2.0/RelocSuite.apk)
  - SHA-256：`b2d6f1a7e5595a601c7c68c85d39776eda9ace57ce41f7ea4b7f78f01e57dd31`
  - 应用显示名「定位工作台」；装好后到「开发者选项 → 选择模拟位置信息应用」选它（不是旧版「定位助手」）
- iOS：源码在 `ios/`，用 XcodeGen 生成工程；未签名 IPA 需在 macOS 上构建
- 详细说明：[README 正文](https://github.com/gagapanda/reloc-suite/blob/main/README.md)

## Android v1.2 地图选点

全屏高德地图（GCJ-02），拖动地图让中心蓝色图钉对准目标点，底部实时显示 WGS-84 经度/纬度，点「确认」自动开始模拟。顶部可搜索校区/地标或输入 `经度,纬度`；右侧按钮切换卫星图、展开校区列表、回到当前点。

已预置四川师范大学成龙校区、狮子山校区及 15 个校内地标（龙湖、图书馆、教学楼、校门、食堂、运动场等）。

## 检查更新

Android 主界面右上角「检查更新」、Windows 设置页「检查更新」、iOS 工具页「检查更新」都会读取 GitHub 最新 Release，比较当前版本并给出下载入口。

> 仅用于自有设备的功能测试与学习，请勿用于考勤代签等违规用途。