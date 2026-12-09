using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace MagnetPC
{
    public sealed class SettingsForm : Form
    {
        private readonly KeyboardHookManager _hookManager;
        private readonly Action<AppConfig, bool, bool> _onSave;

        private AppConfig _workingConfig;
        private CheckBox _startupCheck;
        private CheckBox _enabledCheck;
        private CheckBox _disableWinArrowCheck;
        private NumericUpDown _gapNumeric;
        private ListView _listView;
        private Button _addBtn;
        private Button _editBtn;
        private Button _deleteBtn;
        private Button _resetBtn;
        private Button _saveBtn;
        private Button _cancelBtn;

        private bool _populatingList;
        private bool _suppressCheckFromDoubleClick;

        public SettingsForm(
            AppConfig currentConfig,
            KeyboardHookManager hookManager,
            bool startupEnabled,
            bool shortcutsEnabled,
            Action<AppConfig, bool, bool> onSave)
        {
            _workingConfig = currentConfig != null ? currentConfig.Clone() : ConfigManager.CreateDefaultConfig();
            _hookManager = hookManager;
            _onSave = onSave;

            Text = "MagnetPC Settings";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(760, 540);
            MinimumSize = new Size(660, 440);
            Font = new Font("Segoe UI", 9F, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.Font;
            Icon = IconFactory.CreateTrayIcon(false);

            InitializeControls(startupEnabled, shortcutsEnabled);
            PopulateListView();
        }

        private void InitializeControls(bool startupEnabled, bool shortcutsEnabled)
        {
            Panel topPanel = new Panel();
            topPanel.Dock = DockStyle.Top;
            topPanel.Height = 82;
            topPanel.Padding = new Padding(12, 12, 12, 8);

            _startupCheck = new CheckBox();
            _startupCheck.Text = "Start with Windows";
            _startupCheck.Location = new Point(14, 14);
            _startupCheck.AutoSize = true;
            _startupCheck.Checked = startupEnabled;

            _enabledCheck = new CheckBox();
            _enabledCheck.Text = "Enable Global Shortcuts";
            _enabledCheck.Location = new Point(176, 14);
            _enabledCheck.AutoSize = true;
            _enabledCheck.Checked = shortcutsEnabled;

            _disableWinArrowCheck = new CheckBox();
            _disableWinArrowCheck.Text = "Disable default Win + Arrow snap";
            _disableWinArrowCheck.Location = new Point(14, 44);
            _disableWinArrowCheck.AutoSize = true;
            _disableWinArrowCheck.Checked = _workingConfig.DisableWinArrowSnap;

            Label gapLabel = new Label();
            gapLabel.Text = "Window Gap (px):";
            gapLabel.Location = new Point(540, 16);
            gapLabel.AutoSize = true;
            gapLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            _gapNumeric = new NumericUpDown();
            _gapNumeric.Location = new Point(662, 12);
            _gapNumeric.Size = new Size(76, 23);
            _gapNumeric.Minimum = 0;
            _gapNumeric.Maximum = 48;
            _gapNumeric.Value = ConfigManager.ClampInt(_workingConfig.WindowGap, 0, 48);
            _gapNumeric.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            topPanel.Controls.Add(_startupCheck);
            topPanel.Controls.Add(_enabledCheck);
            topPanel.Controls.Add(_disableWinArrowCheck);
            topPanel.Controls.Add(gapLabel);
            topPanel.Controls.Add(_gapNumeric);

            Panel listHost = new Panel();
            listHost.Dock = DockStyle.Fill;
            listHost.Padding = new Padding(14, 0, 14, 8);

            _listView = new ListView();
            _listView.Dock = DockStyle.Fill;
            _listView.View = View.Details;
            _listView.FullRowSelect = true;
            _listView.GridLines = true;
            _listView.CheckBoxes = true;
            _listView.HideSelection = false;
            _listView.MultiSelect = false;
            _listView.Columns.Add("Action", 190);
            _listView.Columns.Add("Category", 110);
            _listView.Columns.Add("Layout / Ratio", 210);
            _listView.Columns.Add("Shortcut", 195);

            _listView.ItemCheck += OnListItemCheck;
            _listView.MouseDown += OnListMouseDown;
            _listView.DoubleClick += OnListDoubleClick;
            _listView.SelectedIndexChanged += OnListSelectionChanged;

            listHost.Controls.Add(_listView);

            Panel bottomPanel = new Panel();
            bottomPanel.Dock = DockStyle.Bottom;
            bottomPanel.Height = 54;

            _addBtn = new Button();
            _addBtn.Text = "Add Custom...";
            _addBtn.Location = new Point(14, 12);
            _addBtn.Size = new Size(105, 28);
            _addBtn.Click += OnAddClick;

            _editBtn = new Button();
            _editBtn.Text = "Edit...";
            _editBtn.Location = new Point(127, 12);
            _editBtn.Size = new Size(78, 28);
            _editBtn.Click += OnEditClick;

            _deleteBtn = new Button();
            _deleteBtn.Text = "Delete";
            _deleteBtn.Location = new Point(213, 12);
            _deleteBtn.Size = new Size(78, 28);
            _deleteBtn.Click += OnDeleteClick;

            _resetBtn = new Button();
            _resetBtn.Text = "Reset Defaults";
            _resetBtn.Location = new Point(299, 12);
            _resetBtn.Size = new Size(108, 28);
            _resetBtn.Click += OnResetDefaultsClick;

            _saveBtn = new Button();
            _saveBtn.Text = "Save";
            _saveBtn.Location = new Point(574, 12);
            _saveBtn.Size = new Size(82, 28);
            _saveBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _saveBtn.Click += OnSaveClick;

            _cancelBtn = new Button();
            _cancelBtn.Text = "Cancel";
            _cancelBtn.Location = new Point(664, 12);
            _cancelBtn.Size = new Size(82, 28);
            _cancelBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _cancelBtn.DialogResult = DialogResult.Cancel;

            bottomPanel.Controls.Add(_addBtn);
            bottomPanel.Controls.Add(_editBtn);
            bottomPanel.Controls.Add(_deleteBtn);
            bottomPanel.Controls.Add(_resetBtn);
            bottomPanel.Controls.Add(_saveBtn);
            bottomPanel.Controls.Add(_cancelBtn);

            Controls.Add(listHost);
            Controls.Add(topPanel);
            Controls.Add(bottomPanel);

            AcceptButton = _saveBtn;
            CancelButton = _cancelBtn;
        }

        private void PopulateListView()
        {
            _populatingList = true;
            _listView.BeginUpdate();
            try
            {
                _listView.Items.Clear();
                for (int i = 0; i < _workingConfig.Shortcuts.Count; i++)
                {
                    ShortcutBinding b = _workingConfig.Shortcuts[i];
                    ListViewItem item = new ListViewItem(b.Name ?? "");
                    item.Checked = b.Enabled;
                    item.SubItems.Add(b.Category ?? "Custom");
                    item.SubItems.Add(ConfigManager.FormatRatioSummary(b));
                    item.SubItems.Add(ConfigManager.FormatHotkey(b.Modifiers, b.KeyCode));
                    item.Tag = b;
                    _listView.Items.Add(item);
                }
            }
            finally
            {
                _listView.EndUpdate();
                _populatingList = false;
            }

            UpdateActionButtons();
        }

        private void UpdateActionButtons()
        {
            bool hasSelection = _listView.SelectedItems.Count > 0;
            _editBtn.Enabled = hasSelection;
            _deleteBtn.Enabled = hasSelection;
        }

        private void OnListSelectionChanged(object sender, EventArgs e)
        {
            UpdateActionButtons();
        }

        private void OnListMouseDown(object sender, MouseEventArgs e)
        {
            _suppressCheckFromDoubleClick = e.Clicks >= 2;
        }

        private void OnListItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (_populatingList)
            {
                return;
            }
            if (_suppressCheckFromDoubleClick)
            {
                e.NewValue = e.CurrentValue;
                return;
            }
            if (e.Index >= 0 && e.Index < _workingConfig.Shortcuts.Count)
            {
                _workingConfig.Shortcuts[e.Index].Enabled = (e.NewValue == CheckState.Checked);
            }
        }

        private void OnListDoubleClick(object sender, EventArgs e)
        {
            EditSelected();
        }

        private void OnAddClick(object sender, EventArgs e)
        {
            ShortcutBinding template = new ShortcutBinding();
            template.Name = "Custom Layout";
            template.Category = "Custom";
            template.Action = ActionType.CustomRatio;
            template.Modifiers = HotkeyModifiers.Win | HotkeyModifiers.Alt;
            template.X = 0.0;
            template.Y = 0.0;
            template.Width = 0.5;
            template.Height = 1.0;
            template.Enabled = true;

            using (EditShortcutDialog dlg = new EditShortcutDialog(template, _hookManager, true))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _workingConfig.Shortcuts.Add(dlg.ResultBinding);
                    PopulateListView();
                    if (_listView.Items.Count > 0)
                    {
                        _listView.Items[_listView.Items.Count - 1].Selected = true;
                        _listView.EnsureVisible(_listView.Items.Count - 1);
                    }
                }
            }
        }

        private void OnEditClick(object sender, EventArgs e)
        {
            EditSelected();
        }

        private void EditSelected()
        {
            if (_listView.SelectedIndices.Count == 0)
            {
                return;
            }

            int idx = _listView.SelectedIndices[0];
            ShortcutBinding current = _workingConfig.Shortcuts[idx];
            using (EditShortcutDialog dlg = new EditShortcutDialog(current, _hookManager, false))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _workingConfig.Shortcuts[idx] = dlg.ResultBinding;
                    PopulateListView();
                    if (idx < _listView.Items.Count)
                    {
                        _listView.Items[idx].Selected = true;
                        _listView.EnsureVisible(idx);
                    }
                }
            }
        }

        private void OnDeleteClick(object sender, EventArgs e)
        {
            if (_listView.SelectedIndices.Count == 0)
            {
                return;
            }

            int idx = _listView.SelectedIndices[0];
            _workingConfig.Shortcuts.RemoveAt(idx);
            PopulateListView();
        }

        private void OnResetDefaultsClick(object sender, EventArgs e)
        {
            DialogResult confirm = MessageBox.Show(
                this,
                "Reset all shortcuts and window gap to the MagnetPC defaults?",
                "Reset Defaults",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm == DialogResult.Yes)
            {
                _workingConfig = ConfigManager.CreateDefaultConfig();
                _gapNumeric.Value = _workingConfig.WindowGap;
                _disableWinArrowCheck.Checked = _workingConfig.DisableWinArrowSnap;
                PopulateListView();
            }
        }

        private void OnSaveClick(object sender, EventArgs e)
        {
            string conflictMessage = FindDuplicateShortcutMessage();
            if (!string.IsNullOrEmpty(conflictMessage))
            {
                MessageBox.Show(this, conflictMessage, "Duplicate Shortcut", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _workingConfig.WindowGap = (int)_gapNumeric.Value;
            _workingConfig.DisableWinArrowSnap = _disableWinArrowCheck.Checked;

            if (_onSave != null)
            {
                _onSave(_workingConfig.Clone(), _startupCheck.Checked, _enabledCheck.Checked);
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private string FindDuplicateShortcutMessage()
        {
            Dictionary<string, ShortcutBinding> seen = new Dictionary<string, ShortcutBinding>();
            for (int i = 0; i < _workingConfig.Shortcuts.Count; i++)
            {
                ShortcutBinding b = _workingConfig.Shortcuts[i];
                if (!b.Enabled || b.KeyCode <= 0)
                {
                    continue;
                }

                string key = ((int)b.Modifiers).ToString() + ":" + b.KeyCode.ToString();
                ShortcutBinding existing;
                if (seen.TryGetValue(key, out existing))
                {
                    return string.Format(
                        "The shortcut '{0}' is assigned to both '{1}' and '{2}'. Please change or disable one of them.",
                        ConfigManager.FormatHotkey(b.Modifiers, b.KeyCode),
                        existing.Name,
                        b.Name);
                }
                seen[key] = b;
            }
            return null;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && Icon != null)
            {
                Icon.Dispose();
                Icon = null;
            }
            base.Dispose(disposing);
        }
    }
}
