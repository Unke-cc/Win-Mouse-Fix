# 发布与安装

本文说明 Win Mouse Fix `0.1.9` 安装程序的生成、安装、更新、卸载和发布检查。安装器最低系统版本为 Windows 10 22H2 x64，发布验收以 Windows 11 x64 为主。

## 生成安装程序

需要 .NET SDK、.NET Framework 4.8 Developer Pack、AutoHotkey v2、Ahk2Exe、Inno Setup 6。可用 `AHK2EXE_EXE`、`INNO_SETUP_COMPILER` 指定路径。

```powershell
.\scripts\validate.ps1
.\scripts\package.ps1
```

成功后得到：

- `dist/app/`：便携运行目录。
- `dist/WinMouseFix-Setup-0.1.9.exe`：当前用户安装程序。

发布时记录安装包大小和 SHA256，以最后一次打包输出为准。

`package.ps1` 先生成 `dist/app`。GUI 与托盘主程序及其依赖不超过 10 MiB；鼠标核心和 `config/` 不计。托盘图标在 `dist/app/assets/`。

## 安装行为

- 安装前检查 .NET Framework 4.8。
- 默认 `%LocalAppData%\Programs\Win Mouse Fix`，不要求管理员。
- 创建开始菜单入口；桌面快捷方式可选。
- AutoHotkey v2 已打进鼠标核心。

## 更新与卸载

固定 `AppId`。新安装包更新同一位置；安装前关闭 GUI、托盘和核心。

用户设置在 `%AppData%\WinMouseFix`，安装、更新、卸载都不删该目录。卸载移除程序文件、开始菜单入口和 `WinMouseFix` 登录运行登记。登录运行命令为 `WinMouseFix.Tray.exe --background`。

改版本号时同时改 `installer/WinMouseFix.iss` 和 `scripts/package.ps1` 中的输出文件名。未要求前不要把版本升到 `1.0`。

## GitHub 与 Gitee 更新检查

关于页默认只查正式版；勾选 Beta 后接受预发布。先读 GitHub `Unke-cc/Win-Mouse-Fix`（约 3 秒），失败改查 Gitee `unkecc/Win-Mouse-Fix`。项目主页、许可、更新页使用本次可访问的同一来源。

更新检查是 GitHub 优先、失败回退 Gitee；关于页选择项目主页和许可来源时，才是双源并发探测并优先采用 GitHub。发现新版后由用户主动点击下载；下载安装包和同名 `.sha256`，校验大小与 SHA256 后显示“立即安装”。GitHub 下载失败时，按同一版本号改查 Gitee。安装器启动后，当前设置进程保存并关闭。

双源发布时使用相同 `v0.1.9` tag，上传同一安装包和 `.sha256`。正式版不能标预发布。

## 发布检查

发布前执行 [发布候选检查清单](../tests/manual/mvp-checklist.md) 和 [0.1.9 发布验收清单](../tests/manual/v0.1.9-release-checklist.md)，至少确认：

1. Windows 10 22H2 x64 和 Windows 11 x64 可安装启动。
2. 重复启动只显示已有窗口；`WinMouseFix.Tray.exe --background` 只进托盘。
3. 开始菜单可用；直接更新后设置保留。
4. 卸载后登录运行登记删除，用户设置仍在。
5. `validate.ps1`、`package.ps1` 返回 0。
6. 关于页能处理无 Release、已是最新、发现新版。
7. 三模式滚动、原生下放行触控板、左键右键不可手势、HUD 胶囊已手工确认。
8. 发布记录含文件名、大小、SHA256 和实际发布的源地址；Gitee 未发布时不得写成已同步。

## 0.1.9 发布记录

0.1.8 已先行发布，其安装包不含按键状态修复。0.1.9 作为稳定性修复版单独发布，不复用 `v0.1.8` tag：

- GitHub 正式版 `v0.1.9` 已发布：<https://github.com/Unke-cc/Win-Mouse-Fix/releases/tag/v0.1.9>。
- 安装包 `WinMouseFix-Setup-0.1.9.exe`，大小 3,201,878 字节。
- SHA256：`6d851b64751ee380dbd0be4333acf39a55eab6917fc63c7f1d80b494a445dc85`。
- Gitee 本次未同步发布。
- Release 说明见 [0.1.9 发布说明](./v0.1.9-release-notes.md)，包含「按键用一段时间后失灵」「录入区暂停泄漏」「托盘退出崩溃」三项修复。
- 0.1.8 用户覆盖安装即可，配置目录不变；已出现无响应的用户安装后需重启一次核心。
