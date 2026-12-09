using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace MagnetPC
{
    public sealed class KeyboardHookManager : IDisposable
    {
        private readonly NativeMethods.LowLevelKeyboardProc _hookProc;
        private readonly SynchronizationContext _syncContext;
        private readonly object _syncLock = new object();
        private readonly Dictionary<ulong, ShortcutBinding> _bindings = new Dictionary<ulong, ShortcutBinding>();
        private readonly HashSet<int> _suppressedKeys = new HashSet<int>();

        private IntPtr _hookId = IntPtr.Zero;
        private volatile bool _paused;
        private volatile bool _blockWindowsArrowSnap;
        private Action<HotkeyModifiers, int> _recordCallback;
        private bool _disposed;

        public event Action<ShortcutBinding> HotkeyTriggered;

        public bool Paused
        {
            get { return _paused; }
            set { _paused = value; }
        }

        public bool BlockWindowsArrowSnap
        {
            get { return _blockWindowsArrowSnap; }
            set { _blockWindowsArrowSnap = value; }
        }

        public KeyboardHookManager(SynchronizationContext syncContext)
        {
            _syncContext = syncContext != null ? syncContext : SynchronizationContext.Current;
            _hookProc = HookCallback;
            InstallHook();
        }

        private void InstallHook()
        {
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
            {
                IntPtr moduleHandle = NativeMethods.GetModuleHandle(curModule.ModuleName);
                _hookId = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _hookProc, moduleHandle, 0);
                if (_hookId == IntPtr.Zero)
                {
                    int err = Marshal.GetLastWin32Error();
                    throw new Win32Exception(err, "Failed to install low-level keyboard hook.");
                }
            }
        }

        public void UpdateBindings(IEnumerable<ShortcutBinding> bindings)
        {
            lock (_syncLock)
            {
                _bindings.Clear();
                if (bindings == null)
                {
                    return;
                }

                foreach (ShortcutBinding b in bindings)
                {
                    if (b == null || !b.Enabled || b.KeyCode <= 0)
                    {
                        continue;
                    }
                    ulong key = MakeBindingKey(b.Modifiers, b.KeyCode);
                    if (!_bindings.ContainsKey(key))
                    {
                        _bindings.Add(key, b.Clone());
                    }
                }
            }
        }

        public void StartRecording(Action<HotkeyModifiers, int> onCaptured)
        {
            lock (_syncLock)
            {
                _recordCallback = onCaptured;
            }
        }

        public void StopRecording()
        {
            lock (_syncLock)
            {
                _recordCallback = null;
            }
        }

        private static ulong MakeBindingKey(HotkeyModifiers mods, int vk)
        {
            return (((ulong)(uint)mods) << 32) | (uint)vk;
        }

        public static bool IsDefaultWinArrowSnap(HotkeyModifiers mods, int vk)
        {
            if (mods != HotkeyModifiers.Win)
            {
                return false;
            }
            return vk == NativeMethods.VK_LEFT ||
                   vk == NativeMethods.VK_UP ||
                   vk == NativeMethods.VK_RIGHT ||
                   vk == NativeMethods.VK_DOWN;
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                NativeMethods.KBDLLHOOKSTRUCT info = (NativeMethods.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(
                    lParam,
                    typeof(NativeMethods.KBDLLHOOKSTRUCT));

                if ((info.flags & NativeMethods.LLKHF_INJECTED) != 0)
                {
                    return NativeMethods.CallNextHookEx(_hookId, nCode, wParam, lParam);
                }

                int vk = (int)info.vkCode;

                if (msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN)
                {
                    if (IsModifierKey(vk))
                    {
                        return NativeMethods.CallNextHookEx(_hookId, nCode, wParam, lParam);
                    }

                    HotkeyModifiers mods = ReadActiveModifiers();

                    Action<HotkeyModifiers, int> recordCb = null;
                    lock (_syncLock)
                    {
                        recordCb = _recordCallback;
                        if (recordCb != null)
                        {
                            if (vk == NativeMethods.VK_ESCAPE && mods == HotkeyModifiers.None)
                            {
                                _recordCallback = null;
                                _suppressedKeys.Add(vk);
                                PostToUi(delegate { recordCb(HotkeyModifiers.None, 0); });
                                return (IntPtr)1;
                            }

                            if (mods != HotkeyModifiers.None)
                            {
                                _recordCallback = null;
                                _suppressedKeys.Add(vk);
                                if ((mods & (HotkeyModifiers.Win | HotkeyModifiers.Alt)) != 0)
                                {
                                    SendMenuMaskKey();
                                }
                                HotkeyModifiers capturedMods = mods;
                                int capturedVk = vk;
                                PostToUi(delegate { recordCb(capturedMods, capturedVk); });
                                return (IntPtr)1;
                            }
                        }
                    }

                    if (!_paused)
                    {
                        ShortcutBinding matched = null;
                        bool shouldBlockDefaultSnap = false;
                        ulong lookupKey = MakeBindingKey(mods, vk);
                        lock (_syncLock)
                        {
                            _bindings.TryGetValue(lookupKey, out matched);
                            if (matched != null)
                            {
                                _suppressedKeys.Add(vk);
                            }
                            else if (_blockWindowsArrowSnap && IsDefaultWinArrowSnap(mods, vk))
                            {
                                shouldBlockDefaultSnap = true;
                                _suppressedKeys.Add(vk);
                            }
                        }

                        if (matched != null)
                        {
                            if ((mods & (HotkeyModifiers.Win | HotkeyModifiers.Alt)) != 0)
                            {
                                SendMenuMaskKey();
                            }

                            ShortcutBinding fired = matched;
                            PostToUi(delegate
                            {
                                Action<ShortcutBinding> handler = HotkeyTriggered;
                                if (handler != null)
                                {
                                    handler(fired);
                                }
                            });
                            return (IntPtr)1;
                        }

                        if (shouldBlockDefaultSnap)
                        {
                            SendMenuMaskKey();
                            return (IntPtr)1;
                        }
                    }
                }
                else if (msg == NativeMethods.WM_KEYUP || msg == NativeMethods.WM_SYSKEYUP)
                {
                    bool suppress = false;
                    lock (_syncLock)
                    {
                        suppress = _suppressedKeys.Remove(vk);
                    }
                    if (suppress)
                    {
                        return (IntPtr)1;
                    }
                }
            }

            return NativeMethods.CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        private void PostToUi(Action action)
        {
            if (_syncContext != null)
            {
                _syncContext.Post(delegate { action(); }, null);
            }
            else
            {
                action();
            }
        }

        private static bool IsModifierKey(int vk)
        {
            return vk == NativeMethods.VK_LWIN ||
                   vk == NativeMethods.VK_RWIN ||
                   vk == NativeMethods.VK_LMENU ||
                   vk == NativeMethods.VK_RMENU ||
                   vk == NativeMethods.VK_LCONTROL ||
                   vk == NativeMethods.VK_RCONTROL ||
                   vk == NativeMethods.VK_LSHIFT ||
                   vk == NativeMethods.VK_RSHIFT ||
                   vk == 0x10 || // VK_SHIFT
                   vk == 0x11 || // VK_CONTROL
                   vk == 0x12;   // VK_MENU
        }

        private static HotkeyModifiers ReadActiveModifiers()
        {
            HotkeyModifiers mods = HotkeyModifiers.None;
            if (IsKeyPressed(NativeMethods.VK_LWIN) || IsKeyPressed(NativeMethods.VK_RWIN))
            {
                mods |= HotkeyModifiers.Win;
            }
            if (IsKeyPressed(NativeMethods.VK_LMENU) || IsKeyPressed(NativeMethods.VK_RMENU))
            {
                mods |= HotkeyModifiers.Alt;
            }
            if (IsKeyPressed(NativeMethods.VK_LCONTROL) || IsKeyPressed(NativeMethods.VK_RCONTROL))
            {
                mods |= HotkeyModifiers.Ctrl;
            }
            if (IsKeyPressed(NativeMethods.VK_LSHIFT) || IsKeyPressed(NativeMethods.VK_RSHIFT))
            {
                mods |= HotkeyModifiers.Shift;
            }
            return mods;
        }

        private static bool IsKeyPressed(int vk)
        {
            return (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;
        }

        private static void SendMenuMaskKey()
        {
            NativeMethods.INPUT[] inputs = new NativeMethods.INPUT[1];
            inputs[0].type = NativeMethods.INPUT_KEYBOARD;
            inputs[0].U.ki.wVk = NativeMethods.VK_MASK_KEY;
            inputs[0].U.ki.wScan = 0;
            inputs[0].U.ki.dwFlags = NativeMethods.KEYEVENTF_KEYUP;
            inputs[0].U.ki.time = 0;
            inputs[0].U.ki.dwExtraInfo = UIntPtr.Zero;

            NativeMethods.SendInput(1, inputs, Marshal.SizeOf(typeof(NativeMethods.INPUT)));
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;

            if (_hookId != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_hookId);
                _hookId = IntPtr.Zero;
            }
        }
    }
}
