#Requires AutoHotkey v2.0

; 判断是否接管。看开关、暂停、排除、全屏。
class AppRuleManager {
    __New(config) {
        this.userPaused := false
        ; 前台窗口判定结果缓存：滚轮热路径每格都会查询，重复走 Win32 太贵。
        this.cachedHwnd := 0
        this.cachedCanHandle := true
        this.cacheTick := 0
        this.SetConfig(config)
    }

    SetConfig(config) {
        this.enabled := config["enabled"]
        this.pauseInFullscreen := config["pauseInFullscreen"]
        this.excludedApps := config["excludedApps"]
        this.excludedPaths := Map()
        this.excludedNames := Map()
        for rule in this.excludedApps {
            ruleName := StrLower(Trim(rule["name"]))
            rulePath := StrLower(Trim(rule["path"]))
            if rulePath != ""
                this.excludedPaths[this.NormalizePath(rulePath)] := true
            if ruleName != ""
                this.excludedNames[ruleName] := true
        }
        this.cachedHwnd := 0
    }

    SetPaused(paused) {
        this.userPaused := !!paused
        this.cachedHwnd := 0
    }

    ShouldHandle() {
        if !this.enabled || this.userPaused {
            return false
        }

        hwnd := WinExist("A")
        ; WinExist 失败仍接管。
        if !hwnd {
            return true
        }

        ; 同一窗口在短时间内的判定结果一致，直接复用，避免每次滚轮都枚举进程与显示器。
        ; 窗口切换或超过 250 毫秒重新计算，保证排除应用与全屏状态仍能及时生效。
        now := A_TickCount
        if hwnd = this.cachedHwnd && now - this.cacheTick < 250 {
            return this.cachedCanHandle
        }

        result := this.EvaluateWindow(hwnd)
        this.cachedHwnd := hwnd
        this.cachedCanHandle := result
        this.cacheTick := now
        return result
    }

    EvaluateWindow(hwnd) {
        if this.IsExcludedWindow(hwnd) {
            return false
        }
        if this.pauseInFullscreen && this.IsFullscreenWindow(hwnd) {
            return false
        }
        return true
    }

    IsExcludedWindow(hwnd) {
        ; 没有排除项时不必查询进程名与路径，省掉两次 Win32 调用。
        if this.excludedPaths.Count = 0 && this.excludedNames.Count = 0 {
            return false
        }
        processName := ""
        processPath := ""
        try processName := StrLower(WinGetProcessName("ahk_id " hwnd))
        try processPath := StrLower(WinGetProcessPath("ahk_id " hwnd))

        ; 路径优先，其次进程名。索引在配置变更时建好，热路径只做哈希查找。
        if processPath != "" {
            normalizedPath := this.NormalizePath(processPath)
            if this.excludedPaths.Has(normalizedPath) || this.excludedNames.Has(normalizedPath) {
                return true
            }
        }
        if processName != "" && this.excludedNames.Has(processName) {
            return true
        }
        return false
    }

    IsFullscreenWindow(hwnd) {
        try {
            windowClass := WinGetClass("ahk_id " hwnd)
            ; 桌面与任务栏不当成全屏。
            if this.IsDesktopSurfaceClass(windowClass) {
                return false
            }
            ; 最大化或最小化则否。
            if WinGetMinMax("ahk_id " hwnd) != 0 {
                return false
            }
            WinGetPos(&windowLeft, &windowTop, &windowWidth, &windowHeight, "ahk_id " hwnd)
        } catch {
            return false
        }

        if windowWidth <= 0 || windowHeight <= 0 {
            return false
        }
        centerX := windowLeft + windowWidth / 2
        centerY := windowTop + windowHeight / 2
        monitorCount := MonitorGetCount()
        loop monitorCount {
            MonitorGet(A_Index, &monitorLeft, &monitorTop, &monitorRight, &monitorBottom)
            if centerX < monitorLeft || centerX >= monitorRight
                || centerY < monitorTop || centerY >= monitorBottom {
                continue
            }
            ; 窗体盖住显示器。容差 3 像素。
            tolerance := 3
            return windowLeft <= monitorLeft + tolerance
                && windowTop <= monitorTop + tolerance
                && windowLeft + windowWidth >= monitorRight - tolerance
                && windowTop + windowHeight >= monitorBottom - tolerance
        }
        return false
    }

    ; 类名属于桌面、任务栏、任务视图。
    IsDesktopSurfaceClass(windowClass) {
        return windowClass = "Progman"
            || windowClass = "WorkerW"
            || windowClass = "Shell_TrayWnd"
            || windowClass = "Shell_SecondaryTrayWnd"
            || windowClass = "MultitaskingViewFrame"
            || windowClass = "XamlExplorerHostIslandWindow"
    }

    NormalizePath(path) => RTrim(StrReplace(path, "/", "\"), "\")
}
