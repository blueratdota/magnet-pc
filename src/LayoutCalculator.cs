using System;

namespace MagnetPC
{
    public enum HorizontalSnapEdge
    {
        None = 0,
        LeftHalf = 1,
        RightHalf = 2
    }

    public struct HorizontalSnapPlan
    {
        public int TargetMonitorIndex;
        public double TargetX;
        public double TargetY;
        public double TargetWidth;
        public double TargetHeight;
        public HorizontalSnapEdge TargetEdge;
        public bool IsCrossMonitor;
        public bool ShouldStop;
    }

    public static class LayoutCalculator
    {
        public static HorizontalSnapEdge GetHorizontalSnapEdge(double rx, double ry, double rw, double rh)
        {
            const double eps = 0.001;
            if (Math.Abs(ry) < eps && Math.Abs(rw - 0.5) < eps && Math.Abs(rh - 1.0) < eps)
            {
                if (Math.Abs(rx) < eps)
                {
                    return HorizontalSnapEdge.LeftHalf;
                }
                if (Math.Abs(rx - 0.5) < eps)
                {
                    return HorizontalSnapEdge.RightHalf;
                }
            }
            return HorizontalSnapEdge.None;
        }

        public static HorizontalSnapPlan ResolveHorizontalSnapStep(
            int currentMonitorIndex,
            int monitorCount,
            HorizontalSnapEdge requestedEdge,
            bool isAlreadyAtRequestedEdge)
        {
            HorizontalSnapPlan plan = new HorizontalSnapPlan();
            if (monitorCount <= 0 || requestedEdge == HorizontalSnapEdge.None)
            {
                plan.ShouldStop = true;
                return plan;
            }

            int safeIdx = ConfigManager.ClampInt(currentMonitorIndex, 0, monitorCount - 1);

            if (!isAlreadyAtRequestedEdge)
            {
                plan.TargetMonitorIndex = safeIdx;
                plan.TargetX = requestedEdge == HorizontalSnapEdge.RightHalf ? 0.5 : 0.0;
                plan.TargetY = 0.0;
                plan.TargetWidth = 0.5;
                plan.TargetHeight = 1.0;
                plan.TargetEdge = requestedEdge;
                plan.IsCrossMonitor = false;
                plan.ShouldStop = false;
                return plan;
            }

            if (requestedEdge == HorizontalSnapEdge.RightHalf)
            {
                if (safeIdx + 1 < monitorCount)
                {
                    plan.TargetMonitorIndex = safeIdx + 1;
                    plan.TargetX = 0.0;
                    plan.TargetY = 0.0;
                    plan.TargetWidth = 0.5;
                    plan.TargetHeight = 1.0;
                    plan.TargetEdge = HorizontalSnapEdge.LeftHalf;
                    plan.IsCrossMonitor = true;
                    plan.ShouldStop = false;
                    return plan;
                }

                plan.ShouldStop = true;
                return plan;
            }

            if (safeIdx - 1 >= 0)
            {
                plan.TargetMonitorIndex = safeIdx - 1;
                plan.TargetX = 0.5;
                plan.TargetY = 0.0;
                plan.TargetWidth = 0.5;
                plan.TargetHeight = 1.0;
                plan.TargetEdge = HorizontalSnapEdge.RightHalf;
                plan.IsCrossMonitor = true;
                plan.ShouldStop = false;
                return plan;
            }

            plan.ShouldStop = true;
            return plan;
        }

        public static NativeMethods.RECT CalculateRatioRect(
            NativeMethods.RECT workArea,
            double rx,
            double ry,
            double rw,
            double rh,
            int gap)
        {
            int waWidth = Math.Max(1, workArea.Width);
            int waHeight = Math.Max(1, workArea.Height);

            int maxGap = Math.Max(0, Math.Min(waWidth, waHeight) / 4);
            int safeGap = ConfigManager.ClampInt(gap, 0, maxGap);

            double x = ClampDouble(rx, 0.0, 1.0);
            double y = ClampDouble(ry, 0.0, 1.0);
            double w = ClampDouble(rw, 0.01, 1.0);
            double h = ClampDouble(rh, 0.01, 1.0);

            if (x + w > 1.0)
            {
                w = Math.Max(0.01, 1.0 - x);
            }
            if (y + h > 1.0)
            {
                h = Math.Max(0.01, 1.0 - y);
            }

            int usableWidth = Math.Max(1, waWidth - safeGap);
            int usableHeight = Math.Max(1, waHeight - safeGap);

            int left = workArea.Left + safeGap + (int)Math.Round(x * usableWidth);
            int right = workArea.Left + (int)Math.Round((x + w) * usableWidth);
            int top = workArea.Top + safeGap + (int)Math.Round(y * usableHeight);
            int bottom = workArea.Top + (int)Math.Round((y + h) * usableHeight);

            int minWidth = Math.Min(100, waWidth);
            int minHeight = Math.Min(100, waHeight);

            if (right - left < minWidth)
            {
                right = Math.Min(workArea.Right, left + minWidth);
                if (right - left < minWidth)
                {
                    left = Math.Max(workArea.Left, right - minWidth);
                }
            }

            if (bottom - top < minHeight)
            {
                bottom = Math.Min(workArea.Bottom, top + minHeight);
                if (bottom - top < minHeight)
                {
                    top = Math.Max(workArea.Top, bottom - minHeight);
                }
            }

            return new NativeMethods.RECT(left, top, right, bottom);
        }

        public static NativeMethods.RECT CalculateCenterRect(
            NativeMethods.RECT workArea,
            int currentVisibleWidth,
            int currentVisibleHeight,
            int gap)
        {
            int waWidth = Math.Max(1, workArea.Width);
            int waHeight = Math.Max(1, workArea.Height);
            int maxGap = Math.Max(0, Math.Min(waWidth, waHeight) / 4);
            int safeGap = ConfigManager.ClampInt(gap, 0, maxGap);

            int maxWidth = Math.Max(1, waWidth - (2 * safeGap));
            int maxHeight = Math.Max(1, waHeight - (2 * safeGap));

            int width = currentVisibleWidth > 0 ? Math.Min(currentVisibleWidth, maxWidth) : maxWidth;
            int height = currentVisibleHeight > 0 ? Math.Min(currentVisibleHeight, maxHeight) : maxHeight;

            int left = workArea.Left + (waWidth - width) / 2;
            int top = workArea.Top + (waHeight - height) / 2;

            return new NativeMethods.RECT(left, top, left + width, top + height);
        }

        public static NativeMethods.RECT CalculateCrossMonitorRect(
            NativeMethods.RECT srcWorkArea,
            NativeMethods.RECT dstWorkArea,
            NativeMethods.RECT currentVisibleRect)
        {
            int srcW = Math.Max(1, srcWorkArea.Width);
            int srcH = Math.Max(1, srcWorkArea.Height);
            int dstW = Math.Max(1, dstWorkArea.Width);
            int dstH = Math.Max(1, dstWorkArea.Height);

            double relX = (double)(currentVisibleRect.Left - srcWorkArea.Left) / (double)srcW;
            double relY = (double)(currentVisibleRect.Top - srcWorkArea.Top) / (double)srcH;
            double relW = (double)Math.Max(1, currentVisibleRect.Width) / (double)srcW;
            double relH = (double)Math.Max(1, currentVisibleRect.Height) / (double)srcH;

            int targetW = (int)Math.Round(relW * dstW);
            int targetH = (int)Math.Round(relH * dstH);

            targetW = ConfigManager.ClampInt(targetW, Math.Min(100, dstW), dstW);
            targetH = ConfigManager.ClampInt(targetH, Math.Min(100, dstH), dstH);

            int targetX = dstWorkArea.Left + (int)Math.Round(relX * dstW);
            int targetY = dstWorkArea.Top + (int)Math.Round(relY * dstH);

            if (targetX < dstWorkArea.Left)
            {
                targetX = dstWorkArea.Left;
            }
            if (targetY < dstWorkArea.Top)
            {
                targetY = dstWorkArea.Top;
            }
            if (targetX + targetW > dstWorkArea.Right)
            {
                targetX = Math.Max(dstWorkArea.Left, dstWorkArea.Right - targetW);
            }
            if (targetY + targetH > dstWorkArea.Bottom)
            {
                targetY = Math.Max(dstWorkArea.Top, dstWorkArea.Bottom - targetH);
            }

            return new NativeMethods.RECT(targetX, targetY, targetX + targetW, targetY + targetH);
        }

        public static NativeMethods.RECT ApplyDwmCompensation(
            NativeMethods.RECT targetVisible,
            int padLeft,
            int padTop,
            int padRight,
            int padBottom)
        {
            return new NativeMethods.RECT(
                targetVisible.Left - padLeft,
                targetVisible.Top - padTop,
                targetVisible.Right + padRight,
                targetVisible.Bottom + padBottom);
        }

        public static void ComputeEffectiveFrameInsets(
            NativeMethods.RECT winRect,
            NativeMethods.RECT dwmRect,
            bool hasClientRect,
            NativeMethods.RECT clientScreenRect,
            out int padLeft,
            out int padTop,
            out int padRight,
            out int padBottom)
        {
            int dwmLeft = ConfigManager.ClampInt(dwmRect.Left - winRect.Left, 0, 32);
            int dwmTop = ConfigManager.ClampInt(dwmRect.Top - winRect.Top, 0, 32);
            int dwmRight = ConfigManager.ClampInt(winRect.Right - dwmRect.Right, 0, 32);
            int dwmBottom = ConfigManager.ClampInt(winRect.Bottom - dwmRect.Bottom, 0, 32);

            padLeft = ResolveOuterSideInset(dwmLeft, hasClientRect, clientScreenRect.Left - winRect.Left);
            padRight = ResolveOuterSideInset(dwmRight, hasClientRect, winRect.Right - clientScreenRect.Right);
            padBottom = ResolveOuterSideInset(dwmBottom, hasClientRect, winRect.Bottom - clientScreenRect.Bottom);
            padTop = dwmTop > 0 ? ConfigManager.ClampInt(dwmTop + 1, 0, 32) : 0;
        }

        private static int ResolveOuterSideInset(int dwmSide, bool hasClientRect, int clientSide)
        {
            if (dwmSide <= 0)
            {
                return 0;
            }

            if (hasClientRect && clientSide > dwmSide && (clientSide - dwmSide) <= 2)
            {
                return ConfigManager.ClampInt(clientSide, 0, 32);
            }

            return ConfigManager.ClampInt(dwmSide + 1, 0, 32);
        }

        private static double ClampDouble(double val, double min, double max)
        {
            if (val < min) return min;
            if (val > max) return max;
            return val;
        }
    }
}
