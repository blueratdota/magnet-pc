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
            TestHotkeyFormatting();
            TestHorizontalEdgeDetection();
            TestHorizontalSnapStepping();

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
                ConfigManager.Save(defaults, tempPath);
                AppConfig reloaded = ConfigManager.Load(tempPath);

                AssertTrue("RoundTrip WindowGap == 12", reloaded.WindowGap == 12, "gap=" + reloaded.WindowGap);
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
    }
}
