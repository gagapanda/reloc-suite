# iOS 端（RelocSuite）

SwiftUI 应用，面向 iOS 16+，无第三方依赖。

## 功能

- 位置：WGS-84 / GCJ-02 / BD-09 输入、互转、本机预览、读取真实位置（只读）
- 收藏：保存/载入/删除
- 路线：点列表、速度与循环、本机预览、GPX 导入导出
- 工具：JSON 备份导入导出、`reloc://set?lat=..&lng=..&datum=wgs84` 链接
- 说明：iOS 公共 API 不允许 App 修改系统定位；系统级定位由 Windows 控制台通过 pymobiledevice3（USB 开发者模式）完成

## 本机构建（macOS）

```bash
brew install xcodegen
cd ios
xcodegen generate
open RelocSuite.xcodeproj
```

在 Xcode 的 Signing & Capabilities 里选择你的 Team，连接设备后 Run。

命令行模拟器构建（未签名）：

```bash
xcodebuild -project RelocSuite.xcodeproj -scheme RelocSuite \
  -configuration Release -sdk iphoneos -derivedDataPath build \
  CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO build
```

## GitHub Actions 生成未签名 IPA

推送仓库后在 GitHub `Actions → iOS Unsigned IPA → Run workflow`。产物为 `RelocSuite-unsigned-ipa` artifact，内含 `RelocSuite-unsigned.ipa` 和 sha256。

未签名 IPA 不能直接安装，需要用 Sideloadly、AltStore、TrollStore 等在自己的设备上自签安装（需要 Apple ID / 开发者证书）。

## 系统级定位

在 Windows 上运行 `RelocSuite-Setup.exe`：

1. 安装 Python 3 与 `pymobiledevice3`（Windows 控制台有「安装 pymobiledevice3」按钮）
2. USB 连接 iPhone，解锁并信任此电脑
3. 在 Windows 控制台「设备与模拟」页刷新，输入坐标后点击「开始 iOS 开发者定位」

`pymobiledevice3 developer dvt simulate-location set` 在 iOS 17+ 生效，iOS 16 及以下使用 legacy 命令。模拟期间保持 USB 连接；点「停止 iOS 定位并清除」或拔线后恢复真实定位。
