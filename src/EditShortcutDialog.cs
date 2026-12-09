using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MagnetPC
{
    public sealed class EditShortcutDialog : Form
    {
        private sealed class ActionItem
        {
            public ActionType Value;
            public string Label;

            public ActionItem(ActionType value, string label)
            {
                Value = value;
                Label = label;
            }

            public override string ToString()
            {
                return Label;
            }
        }

        private readonly KeyboardHookManager _hookManager;
        private readonly ShortcutBinding _working;

        private TextBox _nameBox;
        private ComboBox _categoryCombo;
        private ComboBox _actionCombo;
        private GroupBox _ratioGroup;
        private NumericUpDown _numX;
        private NumericUpDown _numY;
        private NumericUpDown _numW;
        private NumericUpDown _numH;
        private Panel _previewPanel;
        private TextBox _hotkeyBox;
        private Button _recordBtn;
        private Button _clearBtn;
        private CheckBox _enabledCheck;
        private Button _okBtn;
        private Button _cancelBtn;

        private bool _recording;
        private bool _updatingControls;

        public ShortcutBinding ResultBinding
        {
            get { return _working; }
        }

        public EditShortcutDialog(ShortcutBinding source, KeyboardHookManager hookManager, bool isNew)
        {
            _hookManager = hookManager;
            _working = source != null ? source.Clone() : new ShortcutBinding();

            Text = isNew ? "Add Custom Shortcut" : "Edit Shortcut";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(490, 445);
            Font = new Font("Segoe UI", 9F, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.Font;

            InitializeControls();
            LoadFromModel();
        }

        private void InitializeControls()
        {
            Label nameLabel = new Label();
            nameLabel.Text = "Name:";
            nameLabel.Location = new Point(16, 18);
            nameLabel.AutoSize = true;

            _nameBox = new TextBox();
            _nameBox.Location = new Point(100, 15);
            _nameBox.Size = new Size(372, 23);

            Label categoryLabel = new Label();
            categoryLabel.Text = "Category:";
            categoryLabel.Location = new Point(16, 50);
            categoryLabel.AutoSize = true;

            _categoryCombo = new ComboBox();
            _categoryCombo.Location = new Point(100, 47);
            _categoryCombo.Size = new Size(165, 23);
            _categoryCombo.Items.AddRange(new object[]
            {
                "Halves", "Quarters", "Thirds", "Two-Thirds", "Actions", "Display", "Custom"
            });

            Label actionLabel = new Label();
            actionLabel.Text = "Action:";
            actionLabel.Location = new Point(280, 50);
            actionLabel.AutoSize = true;

            _actionCombo = new ComboBox();
            _actionCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _actionCombo.Location = new Point(330, 47);
            _actionCombo.Size = new Size(142, 23);
            _actionCombo.Items.Add(new ActionItem(ActionType.CustomRatio, "Custom Ratio"));
            _actionCombo.Items.Add(new ActionItem(ActionType.Maximize, "Maximize"));
            _actionCombo.Items.Add(new ActionItem(ActionType.Center, "Center"));
            _actionCombo.Items.Add(new ActionItem(ActionType.Restore, "Restore"));
            _actionCombo.Items.Add(new ActionItem(ActionType.NextDisplay, "Next Display"));
            _actionCombo.Items.Add(new ActionItem(ActionType.PrevDisplay, "Previous Display"));
            _actionCombo.SelectedIndexChanged += OnActionChanged;

            _ratioGroup = new GroupBox();
            _ratioGroup.Text = "Screen Ratio & Preview";
            _ratioGroup.Location = new Point(16, 84);
            _ratioGroup.Size = new Size(456, 178);

            _numX = CreatePercentNumeric(102, 28);
            _numY = CreatePercentNumeric(102, 60);
            _numW = CreatePercentNumeric(102, 92);
            _numH = CreatePercentNumeric(102, 124);

            AddGroupLabel(_ratioGroup, "X (%):", 16, 31);
            AddGroupLabel(_ratioGroup, "Y (%):", 16, 63);
            AddGroupLabel(_ratioGroup, "Width (%):", 16, 95);
            AddGroupLabel(_ratioGroup, "Height (%):", 16, 127);

            _ratioGroup.Controls.Add(_numX);
            _ratioGroup.Controls.Add(_numY);
            _ratioGroup.Controls.Add(_numW);
            _ratioGroup.Controls.Add(_numH);

            _previewPanel = new Panel();
            _previewPanel.Location = new Point(214, 24);
            _previewPanel.Size = new Size(224, 136);
            _previewPanel.BackColor = Color.FromArgb(24, 30, 40);
            _previewPanel.Paint += OnPreviewPaint;
            _ratioGroup.Controls.Add(_previewPanel);

            GroupBox keyGroup = new GroupBox();
            keyGroup.Text = "Keyboard Shortcut";
            keyGroup.Location = new Point(16, 272);
            keyGroup.Size = new Size(456, 86);

            _hotkeyBox = new TextBox();
            _hotkeyBox.Location = new Point(16, 32);
            _hotkeyBox.Size = new Size(220, 23);
            _hotkeyBox.ReadOnly = true;
            _hotkeyBox.BackColor = Color.White;

            _recordBtn = new Button();
            _recordBtn.Text = "Record Shortcut";
            _recordBtn.Location = new Point(246, 30);
            _recordBtn.Size = new Size(134, 27);
            _recordBtn.Click += OnRecordClick;

            _clearBtn = new Button();
            _clearBtn.Text = "Clear";
            _clearBtn.Location = new Point(386, 30);
            _clearBtn.Size = new Size(56, 27);
            _clearBtn.Click += OnClearClick;

            keyGroup.Controls.Add(_hotkeyBox);
            keyGroup.Controls.Add(_recordBtn);
            keyGroup.Controls.Add(_clearBtn);

            _enabledCheck = new CheckBox();
            _enabledCheck.Text = "Shortcut Enabled";
            _enabledCheck.Location = new Point(16, 370);
            _enabledCheck.AutoSize = true;

            _okBtn = new Button();
            _okBtn.Text = "OK";
            _okBtn.Location = new Point(308, 402);
            _okBtn.Size = new Size(78, 28);
            _okBtn.Click += OnOkClick;

            _cancelBtn = new Button();
            _cancelBtn.Text = "Cancel";
            _cancelBtn.Location = new Point(394, 402);
            _cancelBtn.Size = new Size(78, 28);
            _cancelBtn.DialogResult = DialogResult.Cancel;

            Controls.Add(nameLabel);
            Controls.Add(_nameBox);
            Controls.Add(categoryLabel);
            Controls.Add(_categoryCombo);
            Controls.Add(actionLabel);
            Controls.Add(_actionCombo);
            Controls.Add(_ratioGroup);
            Controls.Add(keyGroup);
            Controls.Add(_enabledCheck);
            Controls.Add(_okBtn);
            Controls.Add(_cancelBtn);

            AcceptButton = _okBtn;
            CancelButton = _cancelBtn;
        }

        private NumericUpDown CreatePercentNumeric(int x, int y)
        {
            NumericUpDown num = new NumericUpDown();
            num.Location = new Point(x, y);
            num.Size = new Size(88, 23);
            num.DecimalPlaces = 2;
            num.Minimum = 0;
            num.Maximum = 100;
            num.Increment = 5;
            num.ValueChanged += OnRatioValueChanged;
            return num;
        }

        private static void AddGroupLabel(Control parent, string text, int x, int y)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Location = new Point(x, y);
            lbl.AutoSize = true;
            parent.Controls.Add(lbl);
        }

        private void LoadFromModel()
        {
            _updatingControls = true;
            try
            {
                _nameBox.Text = _working.Name ?? "";
                _categoryCombo.Text = string.IsNullOrEmpty(_working.Category) ? "Custom" : _working.Category;

                for (int i = 0; i < _actionCombo.Items.Count; i++)
                {
                    ActionItem item = _actionCombo.Items[i] as ActionItem;
                    if (item != null && item.Value == _working.Action)
                    {
                        _actionCombo.SelectedIndex = i;
                        break;
                    }
                }
                if (_actionCombo.SelectedIndex < 0 && _actionCombo.Items.Count > 0)
                {
                    _actionCombo.SelectedIndex = 0;
                }

                _numX.Value = ClampPercent((decimal)(_working.X * 100.0));
                _numY.Value = ClampPercent((decimal)(_working.Y * 100.0));
                _numW.Value = ClampPercent((decimal)(_working.Width * 100.0));
                _numH.Value = ClampPercent((decimal)(_working.Height * 100.0));

                _enabledCheck.Checked = _working.Enabled;
                RefreshHotkeyDisplay();
                UpdateRatioControlsState();
            }
            finally
            {
                _updatingControls = false;
            }
            _previewPanel.Invalidate();
        }

        private static decimal ClampPercent(decimal val)
        {
            if (val < 0m) return 0m;
            if (val > 100m) return 100m;
            return Math.Round(val, 2);
        }

        private void OnActionChanged(object sender, EventArgs e)
        {
            if (_updatingControls) return;
            UpdateRatioControlsState();
            _previewPanel.Invalidate();
        }

        private void OnRatioValueChanged(object sender, EventArgs e)
        {
            if (_updatingControls) return;
            _previewPanel.Invalidate();
        }

        private ActionType GetSelectedAction()
        {
            ActionItem item = _actionCombo.SelectedItem as ActionItem;
            return item != null ? item.Value : ActionType.CustomRatio;
        }

        private void UpdateRatioControlsState()
        {
            bool isRatio = GetSelectedAction() == ActionType.CustomRatio;
            _numX.Enabled = isRatio;
            _numY.Enabled = isRatio;
            _numW.Enabled = isRatio;
            _numH.Enabled = isRatio;
        }

        private void OnPreviewPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle bounds = _previewPanel.ClientRectangle;
            Rectangle monitor = new Rectangle(10, 10, bounds.Width - 20, bounds.Height - 20);

            using (SolidBrush screenBg = new SolidBrush(Color.FromArgb(34, 42, 56)))
            using (Pen screenBorder = new Pen(Color.FromArgb(95, 110, 135), 1.5f))
            {
                g.FillRectangle(screenBg, monitor);
                g.DrawRectangle(screenBorder, monitor);
            }

            ActionType action = GetSelectedAction();
            Rectangle target = Rectangle.Empty;

            if (action == ActionType.CustomRatio)
            {
                double rx = (double)_numX.Value / 100.0;
                double ry = (double)_numY.Value / 100.0;
                double rw = (double)_numW.Value / 100.0;
                double rh = (double)_numH.Value / 100.0;

                int x = monitor.Left + (int)Math.Round(rx * monitor.Width);
                int y = monitor.Top + (int)Math.Round(ry * monitor.Height);
                int w = Math.Max(4, (int)Math.Round(rw * monitor.Width));
                int h = Math.Max(4, (int)Math.Round(rh * monitor.Height));
                target = Rectangle.Intersect(monitor, new Rectangle(x, y, w, h));
            }
            else if (action == ActionType.Maximize)
            {
                target = monitor;
            }
            else if (action == ActionType.Center)
            {
                int w = (int)(monitor.Width * 0.56);
                int h = (int)(monitor.Height * 0.56);
                target = new Rectangle(
                    monitor.Left + (monitor.Width - w) / 2,
                    monitor.Top + (monitor.Height - h) / 2,
                    w,
                    h);
            }

            if (!target.IsEmpty && target.Width > 0 && target.Height > 0)
            {
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(170, 64, 169, 255)))
                using (Pen outline = new Pen(Color.FromArgb(145, 215, 255), 1.5f))
                {
                    g.FillRectangle(fill, target);
                    g.DrawRectangle(outline, target);
                }
            }
            else
            {
                using (StringFormat sf = new StringFormat())
                using (SolidBrush textBrush = new SolidBrush(Color.FromArgb(190, 205, 225)))
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(ConfigManager.FormatActionLabel(action), Font, textBrush, monitor, sf);
                }
            }
        }

        private void OnRecordClick(object sender, EventArgs e)
        {
            if (_recording)
            {
                StopRecordingUi();
                return;
            }

            if (_hookManager == null)
            {
                return;
            }

            _recording = true;
            _recordBtn.Text = "Press keys... (Esc cancels)";
            _hotkeyBox.Text = "Waiting for shortcut...";

            _hookManager.StartRecording(delegate(HotkeyModifiers mods, int vk)
            {
                if (IsDisposed) return;

                if (vk != 0 && mods != HotkeyModifiers.None)
                {
                    _working.Modifiers = mods;
                    _working.KeyCode = vk;
                }
                StopRecordingUi();
            });
        }

        private void StopRecordingUi()
        {
            if (_hookManager != null)
            {
                _hookManager.StopRecording();
            }
            _recording = false;
            _recordBtn.Text = "Record Shortcut";
            RefreshHotkeyDisplay();
        }

        private void OnClearClick(object sender, EventArgs e)
        {
            if (_recording)
            {
                StopRecordingUi();
            }
            _working.Modifiers = HotkeyModifiers.None;
            _working.KeyCode = 0;
            RefreshHotkeyDisplay();
        }

        private void RefreshHotkeyDisplay()
        {
            _hotkeyBox.Text = ConfigManager.FormatHotkey(_working.Modifiers, _working.KeyCode);
        }

        private void OnOkClick(object sender, EventArgs e)
        {
            if (_recording)
            {
                StopRecordingUi();
            }

            string name = _nameBox.Text.Trim();
            if (string.IsNullOrEmpty(name))
            {
                MessageBox.Show(this, "Please enter a shortcut name.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _nameBox.Focus();
                return;
            }

            ActionType action = GetSelectedAction();
            if (action == ActionType.CustomRatio)
            {
                double x = (double)_numX.Value;
                double y = (double)_numY.Value;
                double w = (double)_numW.Value;
                double h = (double)_numH.Value;

                if (w <= 0.0 || h <= 0.0)
                {
                    MessageBox.Show(this, "Width and Height must be greater than 0%.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (x + w > 100.05 || y + h > 100.05)
                {
                    MessageBox.Show(this, "X + Width and Y + Height cannot exceed 100%.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                _working.X = x / 100.0;
                _working.Y = y / 100.0;
                _working.Width = w / 100.0;
                _working.Height = h / 100.0;
            }
            else
            {
                _working.X = 0.0;
                _working.Y = 0.0;
                _working.Width = 0.0;
                _working.Height = 0.0;
            }

            _working.Name = name;
            _working.Category = string.IsNullOrWhiteSpace(_categoryCombo.Text) ? "Custom" : _categoryCombo.Text.Trim();
            _working.Action = action;
            _working.Enabled = _enabledCheck.Checked;

            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_hookManager != null)
            {
                _hookManager.StopRecording();
            }
            base.OnFormClosing(e);
        }
    }
}
