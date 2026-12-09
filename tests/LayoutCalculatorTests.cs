using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace MagnetPC.Tests
{
    internal static class LayoutCalculatorTests
    {
        private static int _passed;
        private static int _failed;

        private static int Main()
        {
            TestZeroGapHalvesAndQuarters();
            TestGapHalvesAndThirds();
            TestCenterCalculation();
            TestCrossMonitorProjection();
            TestDwmCompensation();
            TestInputStructSize();
            TestDefaultConfigAndRoundTrip();
            TestLegacyConfigDefaultsDisableWinArrowSnap();
            TestDefaultWinArrowSnapDetection();
            TestHotkeyFormatting();
            TestHorizontalEdgeDetection();
            TestHorizontalSnapStepping();
            TestEffectiveFrameInsets();

            Console.WriteLine();
            Console.WriteLine(string.Format("Summary: {0} passed, {1} failed", _passed, _failed));
            return _failed == 0 ? 0 : 1;
        }

        private static void AssertTrue(string name, bool condition, string detail)
        {
            if (condition)
            {
                _passed++;
                Console.WriteLine("PASS: " + name);
            }
            else
            {
                _failed++;
                Console.WriteLine("FAIL: " + name + " -> " + detail);
            }
        }

        private static void AssertRectEquals(string name, NativeMethods.RECT actual, int l, int t, int r, int b)
        {
            bool ok = actual.Left == l && actual.Top == t && actual.Right == r && actual.Bottom == b;
            AssertTrue(
                name,
                ok,
                string.Format("expected ({0},{1},{2},{3}), got ({4},{5},{6},{7})",
                    l, t, r, b, actual.Left, actual.Top, actual.Right, actual.Bottom));
        }

        private static void TestZeroGapHalvesAndQuarters()
        {
            NativeMethods.RECT wa = new NativeMethods.RECT(0, 0, 1920, 1040);

            AssertRectEquals("ZeroGap Left Half",
                LayoutCalculator.CalculateRatioRect(wa, 0.0, 0.0, 0.5, 1.0, 0),
                0, 0, 960, 1040);

            AssertRectEquals("ZeroGap Right Half",
                LayoutCalculator.CalculateRatioRect(wa, 0.5, 0.0, 0.5, 1.0, 0),
                960, 0, 1920, 1040);

            AssertRectEquals("ZeroGap Bottom Right Quarter",
                LayoutCalculator.CalculateRatioRect(wa, 0.5, 0.5, 0.5, 0.5, 0),
                960, 520, 1920, 1040);
        }

        private static void TestGapHalvesAndThirds()
        {
            NativeMethods.RECT wa = new NativeMethods.RECT(0, 0, 1920, 1040);
            int gap = 10;

            NativeMethods.RECT leftHalf = LayoutCalculator.CalculateRatioRect(wa, 0.0, 0.0, 0.5, 1.0, gap);
            NativeMethods.RECT rightHalf = LayoutCalculator.CalculateRatioRect(wa, 0.5, 0.0, 0.5, 1.0, gap);

            AssertTrue("Gap Left Margin == 10", leftHalf.Left == 10, "left=" + leftHalf.Left);
            AssertTrue("Gap Top Margin == 10", leftHalf.Top == 10, "top=" + leftHalf.Top);
            AssertTrue("Gap Bottom Margin == 10", wa.Bottom - leftHalf.Bottom == 10, "bottom=" + leftHalf.Bottom);
            AssertTrue("Gap Right Margin == 10", wa.Right - rightHalf.Right == 10, "right=" + rightHalf.Right);
            AssertTrue("Gap Between Halves == 10", rightHalf.Left - leftHalf.Right == 10,
                string.Format("left.Right={0}, right.Left={1}", leftHalf.Right, rightHalf.Left));
            AssertTrue("Gap Halves Equal Width", leftHalf.Width == rightHalf.Width,
                string.Format("leftW={0}, rightW={1}", leftHalf.Width, rightHalf.Width));

            double oneThird = 1.0 / 3.0;
            double twoThirds = 2.0 / 3.0;
            NativeMethods.RECT t1 = LayoutCalculator.CalculateRatioRect(wa, 0.0, 0.0, oneThird, 1.0, gap);
            NativeMethods.RECT t2 = LayoutCalculator.CalculateRatioRect(wa, oneThird, 0.0, oneThird, 1.0, gap);
            NativeMethods.RECT t3 = LayoutCalculator.CalculateRatioRect(wa, twoThirds, 0.0, oneThird, 1.0, gap);
            NativeMethods.RECT firstTwoThirds = LayoutCalculator.CalculateRatioRect(wa, 0.0, 0.0, twoThirds, 1.0, gap);

            AssertTrue("Gap Thirds Inner Gap 1 == 10", t2.Left - t1.Right == 10, (t2.Left - t1.Right).ToString());
            AssertTrue("Gap Thirds Inner Gap 2 == 10", t3.Left - t2.Right == 10, (t3.Left - t2.Right).ToString());
            AssertTrue("Gap Thirds Outer Right == 10", wa.Right - t3.Right == 10, (wa.Right - t3.Right).ToString());
            AssertTrue("First Two-Thirds aligns with Center Third", firstTwoThirds.Right == t2.Right,
                string.Format("2/3.Right={0}, t2.Right={1}", firstTwoThirds.Right, t2.Right));
        }

        private static void TestCenterCalculation()
        {
            NativeMethods.RECT wa = new NativeMethods.RECT(100, 50, 1100, 850); // 1000 x 800
            NativeMethods.RECT centered = LayoutCalculator.CalculateCenterRect(wa, 600, 400, 10);
            AssertRectEquals("Center Normal", centered, 300, 250, 900, 650);

            NativeMethods.RECT oversized = LayoutCalculator.CalculateCenterRect(wa, 1500, 1200, 10);
            AssertRectEquals("Center Clamped With Gap", oversized, 110, 60, 1090, 840);
        }

        private static void TestCrossMonitorProjection()
        {
            NativeMethods.RECT src = new NativeMethods.RECT(0, 0, 1920, 1040);
            NativeMethods.RECT dst = new NativeMethods.RECT(1920, 0, 4480, 1400); // 2560 x 1400
            NativeMethods.RECT cur = new NativeMethods.RECT(960, 0, 1920, 1040); // Right half on src

            NativeMethods.RECT projected = LayoutCalculator.CalculateCrossMonitorRect(src, dst, cur);
            AssertRectEquals("Cross Monitor Right Half", projected, 3200, 0, 4480, 1400);
        }

        private static void TestDwmCompensation()
        {
            NativeMethods.RECT target = new NativeMethods.RECT(0, 0, 960, 1040);
            NativeMethods.RECT raw = LayoutCalculator.ApplyDwmCompensation(target, 7, 0, 7, 7);
            AssertRectEquals("DWM Compensation", raw, -7, 0, 967, 1047);
        }

        private static void TestInputStructSize()
        {
            int size = Marshal.SizeOf(typeof(NativeMethods.INPUT));
            int expected = IntPtr.Size == 8 ? 40 : 28;
            AssertTrue("NativeMethods.INPUT Struct Size", size == expected,
                string.Format("expected {0} bytes on {1}-bit, got {2}", expected, IntPtr.Size * 8, size));
        }

        private static void TestDefaultConfigAndRoundTrip()
        {
            AppConfig defaults = ConfigManager.CreateDefaultConfig();
            AssertTrue("Default Shortcut Count == 18", defaults.Shortcuts.Count == 18, "count=" + defaults.Shortcuts.Count);
            AssertTrue("Default DisableWinArrowSnap == true", defaults.DisableWinArrowSnap, "expected true");

            HashSet<string> keys = new HashSet<string>();
            bool hasDuplicates = false;
            for (int i = 0; i < defaults.Shortcuts.Count; i++)
            {
                ShortcutBinding b = defaults.Shortcuts[i];
                string k = ((int)b.Modifiers).ToString() + ":" + b.KeyCode.ToString();
                if (!keys.Add(k))
                {
                    hasDuplicates = true;
                }
            }
            AssertTrue("Default Shortcuts Unique", !hasDuplicates, "duplicate found in default shortcuts");

            string tempPath = Path.Combine(Path.GetTempPath(), "magnetpc_test_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                defaults.WindowGap = 12;
                defaults.DisableWinArrowSnap = false;
                ConfigManager.Save(defaults, tempPath);
                AppConfig reloaded = ConfigManager.Load(tempPath);

                AssertTrue("RoundTrip WindowGap == 12", reloaded.WindowGap == 12, "gap=" + reloaded.WindowGap);
                AssertTrue("RoundTrip DisableWinArrowSnap == false", !reloaded.DisableWinArrowSnap, "expected false");
                AssertTrue("RoundTrip Count == 18", reloaded.Shortcuts.Count == 18, "count=" + reloaded.Shortcuts.Count);
                AssertTrue("RoundTrip First Id", reloaded.Shortcuts[0].Id == "left-half", "id=" + reloaded.Shortcuts[0].Id);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
        }

        private static void TestLegacyConfigDefaultsDisableWinArrowSnap()
        {
            string tempPath = Path.Combine(Path.GetTempPath(), "magnetpc_legacy_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                string legacyJson = "{\"WindowGap\":4,\"Shortcuts\":[{\"Id\":\"left-half\",\"Name\":\"Left Half\",\"Category\":\"Halves\",\"Action\":0,\"Modifiers\":9,\"KeyCode\":37,\"X\":0,\"Y\":0,\"Width\":0.5,\"Height\":1,\"Enabled\":true}]}";
                File.WriteAllText(tempPath, legacyJson);
                AppConfig loaded = ConfigManager.Load(tempPath);

                AssertTrue("Legacy Config WindowGap == 4", loaded.WindowGap == 4, "gap=" + loaded.WindowGap);
                AssertTrue("Legacy Config DisableWinArrowSnap == true", loaded.DisableWinArrowSnap, "expected true");
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
        }

        private static void TestDefaultWinArrowSnapDetection()
        {
            AssertTrue("Win+Left detected", KeyboardHookManager.IsDefaultWinArrowSnap(HotkeyModifiers.Win, NativeMethods.VK_LEFT), "expected true");
            AssertTrue("Win+Up detected", KeyboardHookManager.IsDefaultWinArrowSnap(HotkeyModifiers.Win, NativeMethods.VK_UP), "expected true");
            AssertTrue("Win+Right detected", KeyboardHookManager.IsDefaultWinArrowSnap(HotkeyModifiers.Win, NativeMethods.VK_RIGHT), "expected true");
            AssertTrue("Win+Down detected", KeyboardHookManager.IsDefaultWinArrowSnap(HotkeyModifiers.Win, NativeMethods.VK_DOWN), "expected true");

            AssertTrue("Win+Alt+Left ignored", !KeyboardHookManager.IsDefaultWinArrowSnap(HotkeyModifiers.Win | HotkeyModifiers.Alt, NativeMethods.VK_LEFT), "expected false");
            AssertTrue("Win+Ctrl+Left ignored", !KeyboardHookManager.IsDefaultWinArrowSnap(HotkeyModifiers.Win | HotkeyModifiers.Ctrl, NativeMethods.VK_LEFT), "expected false");
            AssertTrue("Win+Shift+Right ignored", !KeyboardHookManager.IsDefaultWinArrowSnap(HotkeyModifiers.Win | HotkeyModifiers.Shift, NativeMethods.VK_RIGHT), "expected false");
            AssertTrue("None+Left ignored", !KeyboardHookManager.IsDefaultWinArrowSnap(HotkeyModifiers.None, NativeMethods.VK_LEFT), "expected false");
            AssertTrue("Win+D ignored", !KeyboardHookManager.IsDefaultWinArrowSnap(HotkeyModifiers.Win, (int)'D'), "expected false");
            AssertTrue("Win+Enter ignored", !KeyboardHookManager.IsDefaultWinArrowSnap(HotkeyModifiers.Win, 0x0D), "expected false");
        }

        private static void TestHotkeyFormatting()
        {
            string s1 = ConfigManager.FormatHotkey(HotkeyModifiers.Win | HotkeyModifiers.Alt, 0x25);
            AssertTrue("Format Win+Alt+Left", s1 == "Win + Alt + Left", s1);

            string s2 = ConfigManager.FormatHotkey(HotkeyModifiers.Win | HotkeyModifiers.Alt | HotkeyModifiers.Shift, 0x27);
            AssertTrue("Format Win+Alt+Shift+Right", s2 == "Win + Alt + Shift + Right", s2);

            string s3 = ConfigManager.FormatHotkey(HotkeyModifiers.None, 0);
            AssertTrue("Format None", s3 == "None", s3);
        }

        private static void TestHorizontalEdgeDetection()
        {
            AssertTrue("Detect LeftHalf",
                LayoutCalculator.GetHorizontalSnapEdge(0.0, 0.0, 0.5, 1.0) == HorizontalSnapEdge.LeftHalf,
                "expected LeftHalf");
            AssertTrue("Detect RightHalf",
                LayoutCalculator.GetHorizontalSnapEdge(0.5, 0.0, 0.5, 1.0) == HorizontalSnapEdge.RightHalf,
                "expected RightHalf");
            AssertTrue("Detect TopHalf -> None",
                LayoutCalculator.GetHorizontalSnapEdge(0.0, 0.0, 1.0, 0.5) == HorizontalSnapEdge.None,
                "expected None");
            AssertTrue("Detect LeftThird -> None",
                LayoutCalculator.GetHorizontalSnapEdge(0.0, 0.0, 1.0 / 3.0, 1.0) == HorizontalSnapEdge.None,
                "expected None");
        }

        private static void TestHorizontalSnapStepping()
        {
            // 3-monitor setup stepping Right
            HorizontalSnapPlan p1 = LayoutCalculator.ResolveHorizontalSnapStep(0, 3, HorizontalSnapEdge.RightHalf, false);
            AssertTrue("StepRight Mon0 arbitrary -> Mon0 RightHalf",
                !p1.ShouldStop && !p1.IsCrossMonitor && p1.TargetMonitorIndex == 0 && p1.TargetEdge == HorizontalSnapEdge.RightHalf,
                "mon=" + p1.TargetMonitorIndex);

            HorizontalSnapPlan p2 = LayoutCalculator.ResolveHorizontalSnapStep(0, 3, HorizontalSnapEdge.RightHalf, true);
            AssertTrue("StepRight Mon0 RightHalf -> Mon1 LeftHalf",
                !p2.ShouldStop && p2.IsCrossMonitor && p2.TargetMonitorIndex == 1 && p2.TargetEdge == HorizontalSnapEdge.LeftHalf,
                "mon=" + p2.TargetMonitorIndex);

            HorizontalSnapPlan p3 = LayoutCalculator.ResolveHorizontalSnapStep(1, 3, HorizontalSnapEdge.RightHalf, false);
            AssertTrue("StepRight Mon1 LeftHalf -> Mon1 RightHalf",
                !p3.ShouldStop && !p3.IsCrossMonitor && p3.TargetMonitorIndex == 1 && p3.TargetEdge == HorizontalSnapEdge.RightHalf,
                "mon=" + p3.TargetMonitorIndex);

            HorizontalSnapPlan p4 = LayoutCalculator.ResolveHorizontalSnapStep(1, 3, HorizontalSnapEdge.RightHalf, true);
            AssertTrue("StepRight Mon1 RightHalf -> Mon2 LeftHalf",
                !p4.ShouldStop && p4.IsCrossMonitor && p4.TargetMonitorIndex == 2 && p4.TargetEdge == HorizontalSnapEdge.LeftHalf,
                "mon=" + p4.TargetMonitorIndex);

            HorizontalSnapPlan p5 = LayoutCalculator.ResolveHorizontalSnapStep(2, 3, HorizontalSnapEdge.RightHalf, true);
            AssertTrue("StepRight Mon2 RightHalf -> Stop at end",
                p5.ShouldStop,
                "expected ShouldStop=true");

            // 3-monitor setup stepping Left
            HorizontalSnapPlan l1 = LayoutCalculator.ResolveHorizontalSnapStep(2, 3, HorizontalSnapEdge.LeftHalf, false);
            AssertTrue("StepLeft Mon2 arbitrary -> Mon2 LeftHalf",
                !l1.ShouldStop && !l1.IsCrossMonitor && l1.TargetMonitorIndex == 2 && l1.TargetEdge == HorizontalSnapEdge.LeftHalf,
                "mon=" + l1.TargetMonitorIndex);

            HorizontalSnapPlan l2 = LayoutCalculator.ResolveHorizontalSnapStep(2, 3, HorizontalSnapEdge.LeftHalf, true);
            AssertTrue("StepLeft Mon2 LeftHalf -> Mon1 RightHalf",
                !l2.ShouldStop && l2.IsCrossMonitor && l2.TargetMonitorIndex == 1 && l2.TargetEdge == HorizontalSnapEdge.RightHalf,
                "mon=" + l2.TargetMonitorIndex);

            HorizontalSnapPlan l3 = LayoutCalculator.ResolveHorizontalSnapStep(0, 3, HorizontalSnapEdge.LeftHalf, true);
            AssertTrue("StepLeft Mon0 LeftHalf -> Stop at end",
                l3.ShouldStop,
                "expected ShouldStop=true");

            // Single monitor stops at either outer edge
            HorizontalSnapPlan sLeft = LayoutCalculator.ResolveHorizontalSnapStep(0, 1, HorizontalSnapEdge.LeftHalf, true);
            HorizontalSnapPlan sRight = LayoutCalculator.ResolveHorizontalSnapStep(0, 1, HorizontalSnapEdge.RightHalf, true);
            AssertTrue("SingleMonitor LeftHalf -> Stop", sLeft.ShouldStop, "expected ShouldStop=true");
            AssertTrue("SingleMonitor RightHalf -> Stop", sRight.ShouldStop, "expected ShouldStop=true");
        }

        private static void TestEffectiveFrameInsets()
        {
            int l, t, r, b;

            // Standard Win10 100% DPI window: DWM reports 7px, ClientRect inset is 8px
            LayoutCalculator.ComputeEffectiveFrameInsets(
                new NativeMethods.RECT(100, 100, 600, 500),
                new NativeMethods.RECT(107, 100, 593, 493),
                true,
                new NativeMethods.RECT(108, 131, 592, 492),
                out l, out t, out r, out b);
            AssertTrue("Insets Standard Win10 100% DPI == (8,0,8,8)",
                l == 8 && t == 0 && r == 8 && b == 8,
                string.Format("got ({0},{1},{2},{3})", l, t, r, b));

            // Custom-chrome window (Electron/Chromium/Terminal) where client fills entire window
            LayoutCalculator.ComputeEffectiveFrameInsets(
                new NativeMethods.RECT(0, 0, 1720, 1400),
                new NativeMethods.RECT(7, 0, 1713, 1393),
                true,
                new NativeMethods.RECT(0, 0, 1720, 1400),
                out l, out t, out r, out b);
            AssertTrue("Insets Custom Chrome 100% DPI == (8,0,8,8)",
                l == 8 && t == 0 && r == 8 && b == 8,
                string.Format("got ({0},{1},{2},{3})", l, t, r, b));

            // 200% DPI window: DWM reports 14px, ClientRect inset is 16px
            LayoutCalculator.ComputeEffectiveFrameInsets(
                new NativeMethods.RECT(0, 0, 1000, 800),
                new NativeMethods.RECT(14, 0, 986, 786),
                true,
                new NativeMethods.RECT(16, 62, 984, 784),
                out l, out t, out r, out b);
            AssertTrue("Insets 200% DPI == (16,0,16,16)",
                l == 16 && t == 0 && r == 16 && b == 16,
                string.Format("got ({0},{1},{2},{3})", l, t, r, b));

            // Truly borderless window
            LayoutCalculator.ComputeEffectiveFrameInsets(
                new NativeMethods.RECT(0, 0, 1000, 800),
                new NativeMethods.RECT(0, 0, 1000, 800),
                true,
                new NativeMethods.RECT(0, 0, 1000, 800),
                out l, out t, out r, out b);
            AssertTrue("Insets Borderless == (0,0,0,0)",
                l == 0 && t == 0 && r == 0 && b == 0,
                string.Format("got ({0},{1},{2},{3})", l, t, r, b));
        }
    }
}
