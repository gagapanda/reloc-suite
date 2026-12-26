# Reloc Suite 定位工作台

跨平台位置模拟工具套件，包含 Windows 控制台、Android 定位 App 和 iOS SwiftUI App。

> 仅用于自有设备的功能测试、开发调试与学习。请遵守所在平台的使用规则，不要用于考勤代签、诈骗或其他违规用途。

## 目录

```
reloc-suite/
  windows/   Windows 控制台（WinForms，.NET 10）
  android/   Android 定位 App（Java，无 Gradle，脚本直接构建）
  ios/       iOS SwiftUI App（XcodeGen + GitHub Actions 生成未签名 IPA）
  dist/      预构建发布物：Windows 安装程序、Android APK
```

## Windows

### 直接安装

运行 [dist/RelocSuite-Setup.exe](dist/RelocSuite-Setup.exe)。默认安装到 `%LOCALAPPDATA%\Programs\RelocSuite`，安装桌面/开始菜单快捷方式，不需要管理员权限。卸载入口在「设置 → 应用」。

### 功能

- 坐标输入与 WGS-84 / GCJ-02 / BD-09 互转
- 收藏地点、JSON 备份导入导出
- Android：通过 adb 启动 Android App 并传入坐标
- 内置「检查更新」：通过 GitHub Release 比较版本，发现新版本后应用内直接下载 APK 并拉起系统安装器（Windows 版会下载安装程序并自动启动）
- iOS：通过 pymobiledevice3 的 DVT / 开发者模拟定位（USB）设置 iPhone 位置
- 设备检测、安装 APK、授予定位权限、打开开发者选项

### 从源码构建

需要 .NET 10 SDK。进入 `windows/RelocSuite` 和 `windows/Installer` 执行：

```powershell
dotnet publish -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o publish
```

Installer 工程会把 `RelocSuite.exe` 作为嵌入资源打进安装程序。构建后先用 `RelocSuite.exe --selftest report.txt` 做逻辑自测。

## Android

安装 [dist/RelocSuite.apk](dist/RelocSuite.apk)（package `com.relocsuite.android`，minSdk 26，targetSdk 34，v1.7 支持应用内下载并安装更新）。

首次使用：

1. 打开 App，允许定位权限
2. 在系统「开发者选项 → 选择模拟位置信息应用」中选择「定位工作台」（应用显示名；Android 12+ 必须手动选择，Windows 控制台有按钮可直接跳转）
3. 点「地图选点」进入类似参考软件的全屏地图：拖动地图，把中心蓝色图钉对准目标位置，底部实时显示 WGS-84 坐标，点「确认」自动开始模拟。顶部搜索框可搜索校区/地标或输入 `经度,纬度`，右侧按钮可切换卫星图、打开校区列表、回到当前点。
4. Windows 控制台选择设备后点「开始 Android 模拟」会自动拉起 App 并开始模拟。

Windows 控制台通过 `am start -n com.relocsuite.android/.MainActivity --es lat ... --es lng ... --ez autostart true` 发送坐标（前台 Activity 启动前台服务，避免 Android 12+ 后台启动限制），App 调用 `LocationManager.setTestProviderLocation` 更新位置；停止发送 `--ez stop true`。`LocationCommandReceiver` 仍保留用于兼容广播调用。

### 光速虚拟机 / LSPosed 模式（v1.3+，v1.5 界面精简）

本 APK 同时是 LSPosed/Xposed 模块：`assets/xposed_init` 指向 `com.relocsuite.android.xposed.XposedEntry`，manifest 带 `xposedmodule` 元数据，并通过导出的 `content://com.relocsuite.android.location/current` 提供当前坐标和开关状态。

在光速虚拟机（VPhoneGaGa）里使用微信小程序时：

1. 虚拟机内需要有已启用的 LSPosed（若此前已用「定位助手」作为 LSPosed 模块，说明环境已具备）。
2. 在虚拟机内安装本 APK，打开一次以初始化坐标并允许定位权限。
3. 打开 LSPosed → 模块 → 启用「定位工作台」；作用域只勾选目标应用（如微信 `com.tencent.mm`），不要勾选系统框架；然后强制停止并重启微信。
4. 打开定位工作台 → 地图选点 → 点「确认」，此时模块激活（主界面状态显示「模块已激活」）；切到微信打开小程序即可看到模拟位置。主界面「LSPosed 模块 / 光速虚拟机」卡片会显示「模块已接入：com.tencent.mm」表示微信进程已经加载 hook；如果只显示「模块已开启，但目标应用还没有加载模块」，说明 LSPosed 作用域/重启微信没生效。
5. 需要恢复真实位置时，回到定位工作台点「停止模拟」。

模块在目标应用进程内替换：`LocationManager.getLastKnownLocation/getLastLocation/requestLocationUpdates/getProviders/isProviderEnabled`、`Location.getLatitude/getLongitude/getAccuracy/isMock/isFromMockProvider`、腾讯定位 `TencentLocation.getLatitude/getLongitude`、`WifiManager.getScanResults` / `WifiInfo`、`TelephonyManager.getCellLocation/getAllCellInfo`、`Settings` 中 `mock_location/development_settings_enabled/adb_enabled` 等。模块不需要目标应用声明额外权限，也不需要 Root。

若没有 LSPosed，可用 LSPatch 把本 APK 作为本地模块嵌入微信 APK（重新签名可能导致微信登录校验失败，需自行评估）。光速虚拟机自带 Magisk boot 修补能力时可自行安装 LSPosed。

### 从源码构建

无需 Gradle。需要 JDK 17、Android SDK build-tools 34.0.0 和 platform android-34：

```powershell
$env:JAVA_HOME = 'C:\Program Files\Java\jdk-17'
$env:ANDROID_HOME = 'C:\Users\you\AppData\Local\Android\Sdk'
cd android
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

脚本执行 aapt2 → javac → d8 → zipalign → apksigner，产物在 `android/dist/RelocSuite.apk`。签名证书 `android/keystore/relocsuite.jks`（口令 `android`，仅用于测试签名）。

## iOS

iOS 公共 API 不允许 App 直接修改系统定位。因此分工是：

- **系统级定位**：由 Windows 控制台的 iPhone USB 开发者定位完成（`pymobiledevice3`，iOS 17+ 走 DVT 通道，iOS 16 及以下走 legacy `developer simulate-location`）
- **iOS App**：做选点、坐标转换、收藏、JSON 备份、`reloc://set?lat=...&lng=...` URL Scheme 和本机预览

### 在 Mac 上构建

```bash
brew install xcodegen
cd ios
xcodegen generate
open RelocSuite.xcodeproj
```

在 Xcode 中选择自己的 Team 并连接设备运行。App 需要 iOS 16+。

### GitHub Actions 未签名 IPA

推送到 GitHub 后，`Actions → iOS Unsigned IPA → Run workflow` 会生成 `RelocSuite-unsigned.ipa` artifact。未签名 IPA 需要用 Sideloadly / AltStore / TrollStore 等自签渠道安装。

当前仓库不提交 IPA（Windows 无 Xcode，无法本地构建）。

## 单 APK 内置容器 POC（space/，SpaceCore）

`space/` 是用 **SpaceCore SDK** 搭的单 APK 容器原型：把微信克隆/导入到本应用内置的虚拟空间里运行，并用 `FCore.setGlobalLocation / setLocation` 在容器层设置定位，不需要 LSPosed、Root，也不需要另外安装光速虚拟机。

- 预构建 APK：`dist/RelocSpace-1.0.2-poc.apk`
- 源码：`space/`（Gradle 8.7 + AGP 8.5.2；SDK 为 `space/app/libs/flib-release.aar`，SpaceCore SDK 免费使用但非开源）
- 构建：`JAVA_HOME=<JDK17> gradle :app:assembleRelease`

使用方式：安装 POC APK → 打开 → 「从本机克隆微信」（或选择微信 APK）→ 地图选点 → 「设置位置并打开微信」。首次在容器里打开微信需要像新设备一样登录。

POC 也内置「检查更新」：读取 GitHub releases 中命名形如 `RelocSpace-<版本>-poc.apk` 的资产，比较版本后在应用内下载并拉起系统安装器（首次需允许安装未知应用）。

1.0.2 修复：设置位置与启动容器应用改到后台线程执行，避免主线程阻塞导致 ANR。

已知风险（未在真机微信上完成验收）：

- 这是 VirtualApp/BlackBox 类容器，不是完整虚拟机；微信可能检测到虚拟环境，或出现扫码、网络、登录问题（SpaceCore 仓库 issues 里已有微信相关反馈）。
- 需要用户先在手机上安装微信才能克隆；也可以手动导入微信 APK。
- 仅用于自有项目的功能测试；微信版本更新后可能需要调整容器规则。

## 开源参考

- [ZCShou/GoGoGo](https://github.com/ZCShou/GoGoGo)（GPL-3.0）：Android 调试 API + 百度地图，位置/路线/摇杆，本项目未复用其代码
- [languang666/geoshift](https://github.com/languang666/geoshift)（Apache-2.0）：LSPosed 系统侧伪装，坐标转换与路线功能参考
- [zhaoyuxiangyyds-lab/AnyDoor](https://github.com/zhaoyuxiangyyds-lab/AnyDoor)（MIT）：Xposed 全局定位与环境伪装
- [Elysia-SHY/FakeGPS-next](https://github.com/Elysia-SHY/FakeGPS-next)：Compose 路线与 GPX 功能参考
- [noobexon1/XposedFakeLocation](https://github.com/noobexon1/XposedFakeLocation)（MIT）：Xposed 模块参考
- [doronz88/pymobiledevice3](https://github.com/doronz88/pymobiledevice3)（GPL-3.0）：iOS USB 开发者定位命令

本项目代码为独立实现，没有复制上述仓库源代码；参考 APK/IPA 仅做行为分析，未随仓库分发。

## 已知限制

- Android 地图使用高德在线瓦片（GCJ-02），需要联网；点选后自动换算为 WGS-84。预设了四川师范大学成龙校区（WGS-84 30.568071, 104.199646）和狮子山校区（30.612683, 104.120209）以及 15 个校内地标（龙湖、图书馆、教学楼、校门、食堂等）。
- iOS App 没有内置地图；系统级定位由 Windows 控制台的 USB 开发者定位完成，iOS 页面只提供校区快捷按钮、本机预览与 GPX/备份工具。
- Android：Android 12+ 无法通过 adb 自动授予「模拟位置信息应用」，需在手机开发者选项手动选择。部分第三方应用会检测 `isMock` 标记或传感器，本工具不做绕过。Foreground service 需要通知权限时请允许。
- iOS：系统级 USB 定位在 iOS 17+ 需要开发者模式/DeveloperDiskImage，首次连接可能需要在设备上确认信任；USB 断开后模拟位置会恢复。
- Windows：未做代码签名，SmartScreen 可能提示「未知发布者」；点击「更多信息 → 仍要运行」。
- 项目未实现基站/WiFi 伪造、防检测、虚拟机内置等，这些属于参考样本里的商业化模块，需要 Root/LSPosed/越狱或虚拟化环境，超出普通 App 权限。
