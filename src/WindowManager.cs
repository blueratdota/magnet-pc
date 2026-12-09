using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace MagnetPC
{
    public sealed class WindowManager : IDisposable
    {
        private sealed class SavedWindowState
        {
            public NativeMethods.WINDOWPLACEMENT Placement;
            public NativeMethods.RECT LastSnappedVisibleRect;
            public bool HasLastSnapped;
            public IntPtr LastSnappedMonitor;
            public HorizontalSnapEdge LastSnappedEdge;
        }

        private sealed class MonitorEntry
        {
            public IntPtr Handle;
            public NativeMethods.RECT MonitorRect;
            public NativeMethods.RECT WorkRect;
        }

        private static readonly HashSet<string> ExcludedClassNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Shell_TrayWnd",
            "Shell_SecondaryTrayWnd",
            "Progman",
            "WorkerW",
            "NotifyIconOverflowWindow",
            "TaskListThumbnailWnd",
            "DV2ControlHost",
            "Windows.UI.Core.CoreWindow",
            "MultitaskingViewFrame",
            "ForegroundStaging"
        };

        private readonly uint _ownProcessId;
        private readonly NativeMethods.WinEventDelegate _winEventDelegate;
        private readonly Dictionary<IntPtr, SavedWindowState> _savedStates = new Dictionary<IntPtr, SavedWindowState>();

        private IntPtr _winEventHook = IntPtr.Zero;
        private IntPtr _lastValidForegroundWindow = IntPtr.Zero;
        private bool _disposed;

        public WindowManager()
        {
            _ownProcessId = (uint)Process.GetCurrentProcess().Id;
            _winEventDelegate = OnWinEvent;
            _winEventHook = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_SYSTEM_FOREGROUND,
                NativeMethods.EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero,
                _winEventDelegate,
                0,
                0,
                NativeMethods.WINEVENT_OUTOFCONTEXT);

            IntPtr current = NativeMethods.GetForegroundWindow();
            if (IsManageableWindow(current))
            {
                _lastValidForegroundWindow = current;
            }
        }

        private void OnWinEvent(
            IntPtr hWinEventHook,
            uint eventType,
            IntPtr hwnd,
            int idObject,
            int idChild,
            uint dwEventThread,
            uint dwmsEventTime)
        {
            if (eventType == NativeMethods.EVENT_SYSTEM_FOREGROUND && IsManageableWindow(hwnd))
            {
                _lastValidForegroundWindow = hwnd;
            }
        }

        public void ExecuteBinding(ShortcutBinding binding, int windowGap)
        {
            if (binding == null)
            {
                return;
            }

            PruneDeadWindows();

            IntPtr hwnd = GetTargetWindow();
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            switch (binding.Action)
            {
                case ActionType.Restore:
                    RestoreWindow(hwnd);
                    break;

                case ActionType.Maximize:
                    MaximizeWindow(hwnd, windowGap);
                    break;

                case ActionType.Center:
                    CenterWindow(hwnd, windowGap);
                    break;

                case ActionType.CustomRatio:
                    if (!IsResizableWindow(hwnd))
                    {
                        return;
                    }
                    SnapToRatio(hwnd, binding.X, binding.Y, binding.Width, binding.Height, windowGap);
                    break;

                case ActionType.NextDisplay:
                    MoveToAdjacentDisplay(hwnd, 1, windowGap);
                    break;

                case ActionType.PrevDisplay:
                    MoveToAdjacentDisplay(hwnd, -1, windowGap);
                    break;
            }
        }

        private IntPtr GetTargetWindow()
        {
            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (IsManageableWindow(fg))
            {
                _lastValidForegroundWindow = fg;
                return fg;
            }

            if (IsManageableWindow(_lastValidForegroundWindow))
            {
                return _lastValidForegroundWindow;
            }

            return IntPtr.Zero;
        }

        private bool IsManageableWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd) || !NativeMethods.IsWindowVisible(hwnd))
            {
                return false;
            }

            if (NativeMethods.IsIconic(hwnd))
            {
                return false;
            }

            uint pid;
            NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
            if (pid == _ownProcessId)
            {
                return false;
            }

            int style = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_STYLE);
            if ((style & NativeMethods.WS_CHILD) != 0)
            {
                return false;
            }

            StringBuilder sb = new StringBuilder(128);
            if (NativeMethods.GetClassName(hwnd, sb, sb.Capacity) > 0)
            {
                if (ExcludedClassNames.Contains(sb.ToString()))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsResizableWindow(IntPtr hwnd)
        {
            int style = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_STYLE);
            return (style & NativeMethods.WS_THICKFRAME) != 0;
        }

        private void SavePreSnapStateIfNeeded(IntPtr hwnd)
        {
            NativeMethods.WINDOWPLACEMENT placement = new NativeMethods.WINDOWPLACEMENT();
            placement.length = Marshal.SizeOf(typeof(NativeMethods.WINDOWPLACEMENT));
            if (!NativeMethods.GetWindowPlacement(hwnd, ref placement))
            {
                return;
            }

            NativeMethods.RECT currentVisible = GetVisibleRect(hwnd);
            SavedWindowState existing;
            if (_savedStates.TryGetValue(hwnd, out existing))
            {
                if (existing.HasLastSnapped && RectDiffers(currentVisible, existing.LastSnappedVisibleRect, 6))
                {
                    existing.Placement = placement;
                    existing.HasLastSnapped = false;
                }
                return;
            }

            SavedWindowState state = new SavedWindowState();
            state.Placement = placement;
            state.HasLastSnapped = false;
            _savedStates[hwnd] = state;
        }

        private void RecordLastSnappedRect(IntPtr hwnd, NativeMethods.RECT visibleRect)
        {
            RecordLastSnappedRect(hwnd, visibleRect, IntPtr.Zero, HorizontalSnapEdge.None);
        }

        private void RecordLastSnappedRect(
            IntPtr hwnd,
            NativeMethods.RECT visibleRect,
            IntPtr monitorHandle,
            HorizontalSnapEdge edge)
        {
            SavedWindowState state;
            if (_savedStates.TryGetValue(hwnd, out state))
            {
                state.LastSnappedVisibleRect = visibleRect;
                state.HasLastSnapped = true;
                state.LastSnappedMonitor = monitorHandle;
                state.LastSnappedEdge = edge;
            }
        }

        private void RestoreWindow(IntPtr hwnd)
        {
            SavedWindowState state;
            if (!_savedStates.TryGetValue(hwnd, out state))
            {
                if (NativeMethods.IsZoomed(hwnd))
                {
                    NativeMethods.ShowWindow(hwnd, NativeMethods.SW_RESTORE);
                }
                return;
            }

            state.Placement.length = Marshal.SizeOf(typeof(NativeMethods.WINDOWPLACEMENT));
            NativeMethods.SetWindowPlacement(hwnd, ref state.Placement);
            _savedStates.Remove(hwnd);
        }

        private void MaximizeWindow(IntPtr hwnd, int windowGap)
        {
            if (!IsResizableWindow(hwnd))
            {
                return;
            }

            SavePreSnapStateIfNeeded(hwnd);

            if (windowGap <= 0)
            {
                NativeMethods.ShowWindow(hwnd, NativeMethods.SW_MAXIMIZE);
                RecordLastSnappedRect(hwnd, GetVisibleRect(hwnd));
                return;
            }

            SnapToRatio(hwnd, 0.0, 0.0, 1.0, 1.0, windowGap);
        }

        private void CenterWindow(IntPtr hwnd, int windowGap)
        {
            SavePreSnapStateIfNeeded(hwnd);

            if (NativeMethods.IsZoomed(hwnd))
            {
                NativeMethods.ShowWindow(hwnd, NativeMethods.SW_RESTORE);
            }

            NativeMethods.RECT workArea = GetMonitorWorkArea(hwnd);
            NativeMethods.RECT vis = GetVisibleRect(hwnd);
            NativeMethods.RECT target = LayoutCalculator.CalculateCenterRect(
                workArea,
                vis.Width,
                vis.Height,
                windowGap);

            ApplyVisibleRect(hwnd, target, IntPtr.Zero, HorizontalSnapEdge.None);
        }

        private bool IsAlreadyAtHorizontalEdge(
            IntPtr hwnd,
            MonitorEntry currentMonitor,
            HorizontalSnapEdge requestedEdge,
            int windowGap)
        {
            if (NativeMethods.IsZoomed(hwnd) || requestedEdge == HorizontalSnapEdge.None)
            {
                return false;
            }

            double expectedX = requestedEdge == HorizontalSnapEdge.RightHalf ? 0.5 : 0.0;
            NativeMethods.RECT expectedRect = LayoutCalculator.CalculateRatioRect(
                currentMonitor.WorkRect,
                expectedX,
                0.0,
                0.5,
                1.0,
                windowGap);

            NativeMethods.RECT currentVisible = GetVisibleRect(hwnd);
            if (!RectDiffers(currentVisible, expectedRect, 12))
            {
                return true;
            }

            SavedWindowState state;
            if (_savedStates.TryGetValue(hwnd, out state) &&
                state.HasLastSnapped &&
                state.LastSnappedMonitor == currentMonitor.Handle &&
                state.LastSnappedEdge == requestedEdge &&
                !RectDiffers(currentVisible, state.LastSnappedVisibleRect, 6))
            {
                return true;
            }

            return false;
        }

        private void SnapToRatio(IntPtr hwnd, double rx, double ry, double rw, double rh, int windowGap)
        {
            HorizontalSnapEdge requestedEdge = LayoutCalculator.GetHorizontalSnapEdge(rx, ry, rw, rh);
            if (requestedEdge != HorizontalSnapEdge.None)
            {
                List<MonitorEntry> monitors = GetMonitorsSorted();
                if (monitors.Count > 0)
                {
                    IntPtr currentHMon = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
                    int currentIdx = 0;
                    for (int i = 0; i < monitors.Count; i++)
                    {
                        if (monitors[i].Handle == currentHMon)
                        {
                            currentIdx = i;
                            break;
                        }
                    }

                    bool alreadyAtEdge = IsAlreadyAtHorizontalEdge(hwnd, monitors[currentIdx], requestedEdge, windowGap);
                    HorizontalSnapPlan plan = LayoutCalculator.ResolveHorizontalSnapStep(
                        currentIdx,
                        monitors.Count,
                        requestedEdge,
                        alreadyAtEdge);

                    if (plan.ShouldStop)
                    {
                        return;
                    }

                    SavePreSnapStateIfNeeded(hwnd);
                    if (NativeMethods.IsZoomed(hwnd))
                    {
                        NativeMethods.ShowWindow(hwnd, NativeMethods.SW_RESTORE);
                    }

                    MonitorEntry targetMon = monitors[plan.TargetMonitorIndex];
                    NativeMethods.RECT targetRect = LayoutCalculator.CalculateRatioRect(
                        targetMon.WorkRect,
                        plan.TargetX,
                        plan.TargetY,
                        plan.TargetWidth,
                        plan.TargetHeight,
                        windowGap);

                    if (plan.IsCrossMonitor)
                    {
                        MoveWithTwoPassDpi(hwnd, targetRect, targetMon.Handle, plan.TargetEdge);
                    }
                    else
                    {
                        ApplyVisibleRect(hwnd, targetRect, targetMon.Handle, plan.TargetEdge);
                    }
                    return;
                }
            }

            SavePreSnapStateIfNeeded(hwnd);

            if (NativeMethods.IsZoomed(hwnd))
            {
                NativeMethods.ShowWindow(hwnd, NativeMethods.SW_RESTORE);
            }

            NativeMethods.RECT workArea = GetMonitorWorkArea(hwnd);
            NativeMethods.RECT target = LayoutCalculator.CalculateRatioRect(workArea, rx, ry, rw, rh, windowGap);
            ApplyVisibleRect(hwnd, target, IntPtr.Zero, HorizontalSnapEdge.None);
        }

        private void MoveToAdjacentDisplay(IntPtr hwnd, int direction, int windowGap)
        {
            List<MonitorEntry> monitors = GetMonitorsSorted();
            if (monitors.Count <= 1)
            {
                return;
            }

            IntPtr currentHMon = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
            int currentIdx = 0;
            for (int i = 0; i < monitors.Count; i++)
            {
                if (monitors[i].Handle == currentHMon)
                {
                    currentIdx = i;
                    break;
                }
            }

            int nextIdx = (currentIdx + direction) % monitors.Count;
            if (nextIdx < 0)
            {
                nextIdx += monitors.Count;
            }

            MonitorEntry src = monitors[currentIdx];
            MonitorEntry dst = monitors[nextIdx];

            SavePreSnapStateIfNeeded(hwnd);

            bool wasZoomed = NativeMethods.IsZoomed(hwnd);
            if (wasZoomed)
            {
                NativeMethods.ShowWindow(hwnd, NativeMethods.SW_RESTORE);
            }

            if (wasZoomed && IsResizableWindow(hwnd))
            {
                if (windowGap <= 0)
                {
                    NativeMethods.RECT centerTarget = LayoutCalculator.CalculateCenterRect(
                        dst.WorkRect,
                        Math.Min(dst.WorkRect.Width, 900),
                        Math.Min(dst.WorkRect.Height, 700),
                        0);
                    NativeMethods.SetWindowPos(
                        hwnd,
                        IntPtr.Zero,
                        centerTarget.Left,
                        centerTarget.Top,
                        centerTarget.Width,
                        centerTarget.Height,
                        NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
                    NativeMethods.ShowWindow(hwnd, NativeMethods.SW_MAXIMIZE);
                    RecordLastSnappedRect(hwnd, GetVisibleRect(hwnd));
                }
                else
                {
                    NativeMethods.RECT paddedFull = LayoutCalculator.CalculateRatioRect(
                        dst.WorkRect,
                        0.0,
                        0.0,
                        1.0,
                        1.0,
                        windowGap);
                    MoveWithTwoPassDpi(hwnd, paddedFull, dst.Handle, HorizontalSnapEdge.None);
                }
                return;
            }

            NativeMethods.RECT vis = GetVisibleRect(hwnd);
            NativeMethods.RECT targetVisible = LayoutCalculator.CalculateCrossMonitorRect(src.WorkRect, dst.WorkRect, vis);
            MoveWithTwoPassDpi(hwnd, targetVisible, dst.Handle, HorizontalSnapEdge.None);
        }

        private void MoveWithTwoPassDpi(
            IntPtr hwnd,
            NativeMethods.RECT targetVisible,
            IntPtr monitorHandle,
            HorizontalSnapEdge edge)
        {
            // First pass moves the window to the target monitor so per-monitor DPI updates.
            NativeMethods.SetWindowPos(
                hwnd,
                IntPtr.Zero,
                targetVisible.Left,
                targetVisible.Top,
                targetVisible.Width,
                targetVisible.Height,
                NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);

            // Second pass re-reads DWM frame insets at the target monitor's DPI for exact placement.
            ApplyVisibleRect(hwnd, targetVisible, monitorHandle, edge);
        }

        private void ApplyVisibleRect(
            IntPtr hwnd,
            NativeMethods.RECT targetVisible,
            IntPtr monitorHandle,
            HorizontalSnapEdge edge)
        {
            int padLeft;
            int padTop;
            int padRight;
            int padBottom;
            GetDwmFrameInsets(hwnd, out padLeft, out padTop, out padRight, out padBottom);

            NativeMethods.RECT raw = LayoutCalculator.ApplyDwmCompensation(
                targetVisible,
                padLeft,
                padTop,
                padRight,
                padBottom);

            NativeMethods.SetWindowPos(
                hwnd,
                IntPtr.Zero,
                raw.Left,
                raw.Top,
                raw.Width,
                raw.Height,
                NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);

            int newLeft;
            int newTop;
            int newRight;
            int newBottom;
            GetDwmFrameInsets(hwnd, out newLeft, out newTop, out newRight, out newBottom);
            if (newLeft != padLeft || newTop != padTop || newRight != padRight || newBottom != padBottom)
            {
                NativeMethods.RECT refined = LayoutCalculator.ApplyDwmCompensation(
                    targetVisible,
                    newLeft,
                    newTop,
                    newRight,
                    newBottom);

                NativeMethods.SetWindowPos(
                    hwnd,
                    IntPtr.Zero,
                    refined.Left,
                    refined.Top,
                    refined.Width,
                    refined.Height,
                    NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
            }

            RecordLastSnappedRect(hwnd, GetVisibleRect(hwnd), monitorHandle, edge);
        }

        private static NativeMethods.RECT GetVisibleRect(IntPtr hwnd)
        {
            NativeMethods.RECT winRect;
            if (NativeMethods.GetWindowRect(hwnd, out winRect))
            {
                int padLeft;
                int padTop;
                int padRight;
                int padBottom;
                GetDwmFrameInsets(hwnd, out padLeft, out padTop, out padRight, out padBottom);

                if (winRect.Width > padLeft + padRight && winRect.Height > padTop + padBottom)
                {
                    return new NativeMethods.RECT(
                        winRect.Left + padLeft,
                        winRect.Top + padTop,
                        winRect.Right - padRight,
                        winRect.Bottom - padBottom);
                }
                return winRect;
            }

            NativeMethods.RECT dwmRect;
            NativeMethods.DwmGetWindowAttribute(
                hwnd,
                NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS,
                out dwmRect,
                Marshal.SizeOf(typeof(NativeMethods.RECT)));
            return dwmRect;
        }

        private static void GetDwmFrameInsets(
            IntPtr hwnd,
            out int left,
            out int top,
            out int right,
            out int bottom)
        {
            left = 0;
            top = 0;
            right = 0;
            bottom = 0;

            NativeMethods.RECT winRect;
            if (!NativeMethods.GetWindowRect(hwnd, out winRect))
            {
                return;
            }

            NativeMethods.RECT dwmRect;
            int hr = NativeMethods.DwmGetWindowAttribute(
                hwnd,
                NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS,
                out dwmRect,
                Marshal.SizeOf(typeof(NativeMethods.RECT)));

            if (hr != 0)
            {
                return;
            }

            bool hasClientRect = false;
            NativeMethods.RECT clientScreenRect = new NativeMethods.RECT();
            NativeMethods.RECT cr;
            if (NativeMethods.GetClientRect(hwnd, out cr) && cr.Width > 0 && cr.Height > 0)
            {
                NativeMethods.POINT tl = new NativeMethods.POINT();
                tl.X = cr.Left;
                tl.Y = cr.Top;
                NativeMethods.POINT br = new NativeMethods.POINT();
                br.X = cr.Right;
                br.Y = cr.Bottom;

                if (NativeMethods.ClientToScreen(hwnd, ref tl) && NativeMethods.ClientToScreen(hwnd, ref br))
                {
                    clientScreenRect = new NativeMethods.RECT(tl.X, tl.Y, br.X, br.Y);
                    hasClientRect = true;
                }
            }

            LayoutCalculator.ComputeEffectiveFrameInsets(
                winRect,
                dwmRect,
                hasClientRect,
                clientScreenRect,
                out left,
                out top,
                out right,
                out bottom);
        }

        private static NativeMethods.RECT GetMonitorWorkArea(IntPtr hwnd)
        {
            IntPtr hMonitor = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
            NativeMethods.MONITORINFOEX mi = new NativeMethods.MONITORINFOEX();
            mi.cbSize = Marshal.SizeOf(typeof(NativeMethods.MONITORINFOEX));
            if (NativeMethods.GetMonitorInfo(hMonitor, ref mi))
            {
                return mi.rcWork;
            }

            return new NativeMethods.RECT(0, 0, 1920, 1040);
        }

        private static List<MonitorEntry> GetMonitorsSorted()
        {
            List<MonitorEntry> list = new List<MonitorEntry>();

            NativeMethods.MonitorEnumDelegate callback = delegate(
                IntPtr hMonitor,
                IntPtr hdcMonitor,
                ref NativeMethods.RECT lprcMonitor,
                IntPtr dwData)
            {
                NativeMethods.MONITORINFOEX mi = new NativeMethods.MONITORINFOEX();
                mi.cbSize = Marshal.SizeOf(typeof(NativeMethods.MONITORINFOEX));
                if (NativeMethods.GetMonitorInfo(hMonitor, ref mi))
                {
                    MonitorEntry entry = new MonitorEntry();
                    entry.Handle = hMonitor;
                    entry.MonitorRect = mi.rcMonitor;
                    entry.WorkRect = mi.rcWork;
                    list.Add(entry);
                }
                return true;
            };

            NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);

            list.Sort(delegate(MonitorEntry a, MonitorEntry b)
            {
                int cmp = a.MonitorRect.Left.CompareTo(b.MonitorRect.Left);
                if (cmp != 0) return cmp;
                return a.MonitorRect.Top.CompareTo(b.MonitorRect.Top);
            });

            return list;
        }

        private static bool RectDiffers(NativeMethods.RECT a, NativeMethods.RECT b, int tolerance)
        {
            return Math.Abs(a.Left - b.Left) > tolerance ||
                   Math.Abs(a.Top - b.Top) > tolerance ||
                   Math.Abs(a.Right - b.Right) > tolerance ||
                   Math.Abs(a.Bottom - b.Bottom) > tolerance;
        }

        private void PruneDeadWindows()
        {
            if (_savedStates.Count == 0)
            {
                return;
            }

            List<IntPtr> dead = null;
            foreach (IntPtr key in _savedStates.Keys)
            {
                if (!NativeMethods.IsWindow(key))
                {
                    if (dead == null) dead = new List<IntPtr>();
                    dead.Add(key);
                }
            }

            if (dead != null)
            {
                for (int i = 0; i < dead.Count; i++)
                {
                    _savedStates.Remove(dead[i]);
                }
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;

            if (_winEventHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWinEvent(_winEventHook);
                _winEventHook = IntPtr.Zero;
            }
        }
    }
}
