using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace MagnetPC
{
    public sealed class TrayApplicationContext : ApplicationContext
    {
        private readonly Icon _activeIcon;
        private readonly Icon _pausedIcon;
        private readonly NotifyIcon _notifyIcon;
        private readonly ContextMenuStrip _menu;
        private readonly WindowManager _windowManager;
        private readonly KeyboardHookManager _hookManager;

        private AppConfig _config;
        private SettingsForm _settingsForm;
        private ToolStripMenuItem _pauseItem;
        private ToolStripMenuItem _startupItem;
        private ToolStripMenuItem _disableWinArrowItem;
        private bool _cleanedUp;

        public TrayApplicationContext()
        {
            if (SynchronizationContext.Current == null)
            {
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            }

            _config = ConfigManager.Load();
            _activeIcon = IconFactory.CreateTrayIcon(false);
            _pausedIcon = IconFactory.CreateTrayIcon(true);

            _windowManager = new WindowManager();
            _hookManager = new KeyboardHookManager(SynchronizationContext.Current);
            _hookManager.UpdateBindings(_config.Shortcuts);
            _hookManager.BlockWindowsArrowSnap = _config.DisableWinArrowSnap;
            _hookManager.HotkeyTriggered += OnHotkeyTriggered;

            _menu = new ContextMenuStrip();
            _notifyIcon = new NotifyIcon();
            _notifyIcon.Icon = _activeIcon;
            _notifyIcon.Text = "MagnetPC";
            _notifyIcon.ContextMenuStrip = _menu;
            _notifyIcon.Visible = true;
            _notifyIcon.DoubleClick += OnTrayDoubleClick;

            RebuildTrayMenu();

            _notifyIcon.ShowBalloonTip(
                2500,
                "MagnetPC",
                "Running in the background. Use Win+Alt+Arrows/Keys to snap windows.",
                ToolTipIcon.Info);
        }

        private void OnHotkeyTriggered(ShortcutBinding binding)
        {
            if (_hookManager.Paused)
            {
                return;
            }
            _windowManager.ExecuteBinding(binding, _config.WindowGap);
        }

        private void RebuildTrayMenu()
        {
            _menu.Items.Clear();

            string lastCategory = null;
            for (int i = 0; i < _config.Shortcuts.Count; i++)
            {
                ShortcutBinding binding = _config.Shortcuts[i];
                if (!binding.Enabled)
                {
                    continue;
                }

                string cat = string.IsNullOrEmpty(binding.Category) ? "Custom" : binding.Category;
                if (lastCategory != null && !string.Equals(lastCategory, cat, StringComparison.OrdinalIgnoreCase))
                {
                    _menu.Items.Add(new ToolStripSeparator());
                }
                lastCategory = cat;

                ToolStripMenuItem item = new ToolStripMenuItem(binding.Name);
                string shortcutText = ConfigManager.FormatHotkey(binding.Modifiers, binding.KeyCode);
                if (!string.Equals(shortcutText, "None", StringComparison.Ordinal))
                {
                    item.ShortcutKeyDisplayString = shortcutText;
                }

                ShortcutBinding captured = binding.Clone();
                item.Click += delegate
                {
                    _windowManager.ExecuteBinding(captured, _config.WindowGap);
                };
                _menu.Items.Add(item);
            }

            if (_menu.Items.Count > 0)
            {
                _menu.Items.Add(new ToolStripSeparator());
            }

            _pauseItem = new ToolStripMenuItem("Pause Shortcuts");
            _pauseItem.Checked = _hookManager.Paused;
            _pauseItem.Click += OnTogglePause;
            _menu.Items.Add(_pauseItem);

            _startupItem = new ToolStripMenuItem("Start with Windows");
            _startupItem.Checked = StartupManager.IsEnabled();
            _startupItem.Click += OnToggleStartup;
            _menu.Items.Add(_startupItem);

            _disableWinArrowItem = new ToolStripMenuItem("Disable Win+Arrow Snap");
            _disableWinArrowItem.Checked = _config.DisableWinArrowSnap;
            _disableWinArrowItem.Click += OnToggleDisableWinArrowSnap;
            _menu.Items.Add(_disableWinArrowItem);

            _menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem settingsItem = new ToolStripMenuItem("Settings...");
            settingsItem.Font = new Font(_menu.Font, FontStyle.Bold);
            settingsItem.Click += OnOpenSettings;
            _menu.Items.Add(settingsItem);

            ToolStripMenuItem quitItem = new ToolStripMenuItem("Quit");
            quitItem.Click += OnQuit;
            _menu.Items.Add(quitItem);
        }

        private void OnTogglePause(object sender, EventArgs e)
        {
            SetPaused(!_hookManager.Paused);
        }

        private void SetPaused(bool paused)
        {
            _hookManager.Paused = paused;
            _notifyIcon.Icon = paused ? _pausedIcon : _activeIcon;
            _notifyIcon.Text = paused ? "MagnetPC (Paused)" : "MagnetPC";
            if (_pauseItem != null)
            {
                _pauseItem.Checked = paused;
            }
        }

        private void OnToggleStartup(object sender, EventArgs e)
        {
            bool next = !StartupManager.IsEnabled();
            try
            {
                StartupManager.SetEnabled(next);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Could not update startup setting: " + ex.Message,
                    "MagnetPC",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }

            if (_startupItem != null)
            {
                _startupItem.Checked = StartupManager.IsEnabled();
            }
        }

        private void OnToggleDisableWinArrowSnap(object sender, EventArgs e)
        {
            _config.DisableWinArrowSnap = !_config.DisableWinArrowSnap;
            _hookManager.BlockWindowsArrowSnap = _config.DisableWinArrowSnap;
            ConfigManager.Save(_config);
            if (_disableWinArrowItem != null)
            {
                _disableWinArrowItem.Checked = _config.DisableWinArrowSnap;
            }
        }

        private void OnTrayDoubleClick(object sender, EventArgs e)
        {
            OpenSettings();
        }

        private void OnOpenSettings(object sender, EventArgs e)
        {
            OpenSettings();
        }

        private void OpenSettings()
        {
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                if (_settingsForm.WindowState == FormWindowState.Minimized)
                {
                    _settingsForm.WindowState = FormWindowState.Normal;
                }
                _settingsForm.Activate();
                return;
            }

            _settingsForm = new SettingsForm(
                _config,
                _hookManager,
                StartupManager.IsEnabled(),
                !_hookManager.Paused,
                OnSettingsSaved);

            _settingsForm.FormClosed += delegate
            {
                _settingsForm = null;
            };
            _settingsForm.Show();
            _settingsForm.Activate();
        }

        private void OnSettingsSaved(AppConfig newConfig, bool startupEnabled, bool shortcutsEnabled)
        {
            _config = newConfig;
            ConfigManager.Save(_config);
            _hookManager.UpdateBindings(_config.Shortcuts);
            _hookManager.BlockWindowsArrowSnap = _config.DisableWinArrowSnap;
            SetPaused(!shortcutsEnabled);

            try
            {
                StartupManager.SetEnabled(startupEnabled);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Settings saved, but could not update Windows startup entry: " + ex.Message,
                    "MagnetPC",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }

            RebuildTrayMenu();
        }

        private void OnQuit(object sender, EventArgs e)
        {
            ExitThread();
        }

        protected override void ExitThreadCore()
        {
            Cleanup();
            base.ExitThreadCore();
        }

        private void Cleanup()
        {
            if (_cleanedUp)
            {
                return;
            }
            _cleanedUp = true;

            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.Close();
            }

            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _menu.Dispose();
            _hookManager.Dispose();
            _windowManager.Dispose();
            _activeIcon.Dispose();
            _pausedIcon.Dispose();
        }
    }
}
