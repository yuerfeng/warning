using System;
using System.Windows.Forms;

namespace WarningApp
{
    public partial class SettingForm : Form
    {
        private MainForm mainForm = null!;
        // 初始化阶段装填下拉项会触发选中事件，用这个标志屏蔽
        private bool languageGuard = true;

        public SettingForm(MainForm mainForm)
        {
            InitializeComponent();
            this.mainForm = mainForm;
            this.intervalNumericUpDown.Value = mainForm.IntervalMinutes;
            this.restNumericUpDown.Value = Math.Clamp(mainForm.RestSeconds, (int)this.restNumericUpDown.Minimum, (int)this.restNumericUpDown.Maximum);
            this.exitModeComboBox.SelectedIndex = (int)mainForm.ExitMode;
            this.languageComboBox.SelectedIndex = (int)mainForm.Language;
            this.languageGuard = false;
        }

        // 语言下拉一改就立即生效：本窗口文案、托盘菜单、下方配置一起刷新并落盘
        private void languageComboBox_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (languageGuard || mainForm == null)
            {
                return;
            }
            AppLanguage language = (AppLanguage)Math.Max(0, languageComboBox.SelectedIndex);
            if (language == mainForm.Language)
            {
                return;
            }
            mainForm.Language = language;
            UiStrings.Apply(language);
            mainForm.ApplyLanguageTexts();
            mainForm.SaveSettings();
            ApplyLanguageTexts();
        }

        // 原地刷新本窗口所有文案，不关窗也不重启
        private void ApplyLanguageTexts()
        {
            languageGuard = true;
            try
            {
                this.Text = UiStrings.SettingsTitle;
                label1.Text = UiStrings.LabelInterval;
                label2.Text = UiStrings.LabelRest;
                label3.Text = UiStrings.UnitMinutes;
                label4.Text = UiStrings.UnitSeconds;
                label5.Text = UiStrings.LabelExitMode;
                label6.Text = UiStrings.LabelLanguage;
                saveButton.Text = UiStrings.SaveButton;

                int exitIndex = exitModeComboBox.SelectedIndex;
                int languageIndex = languageComboBox.SelectedIndex;

                exitModeComboBox.Items.Clear();
                exitModeComboBox.Items.AddRange(UiStrings.ExitModeItems);
                exitModeComboBox.SelectedIndex = exitIndex;

                languageComboBox.Items.Clear();
                languageComboBox.Items.AddRange(UiStrings.LanguageItems);
                languageComboBox.SelectedIndex = languageIndex;
            }
            finally
            {
                languageGuard = false;
            }
        }

        private void saveButton_Click(object? sender, EventArgs e)
        {
            mainForm.IntervalMinutes = (int)intervalNumericUpDown.Value;
            mainForm.RestSeconds = (int)restNumericUpDown.Value;
            mainForm.ExitMode = (RestExitMode)Math.Max(0, exitModeComboBox.SelectedIndex);
            mainForm.Language = (AppLanguage)Math.Max(0, languageComboBox.SelectedIndex);

            mainForm.SaveSettings();
            mainForm.ResetTimer();
            mainForm.ShowSavedHint();
            this.Close();
        }

        private System.ComponentModel.IContainer? components;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.label1 = new System.Windows.Forms.Label();
            this.label2 = new System.Windows.Forms.Label();
            this.intervalNumericUpDown = new System.Windows.Forms.NumericUpDown();
            this.restNumericUpDown = new System.Windows.Forms.NumericUpDown();
            this.saveButton = new System.Windows.Forms.Button();
            this.label3 = new System.Windows.Forms.Label();
            this.label4 = new System.Windows.Forms.Label();
            this.label5 = new System.Windows.Forms.Label();
            this.exitModeComboBox = new System.Windows.Forms.ComboBox();
            this.label6 = new System.Windows.Forms.Label();
            this.languageComboBox = new System.Windows.Forms.ComboBox();
            ((System.ComponentModel.ISupportInitialize)(this.intervalNumericUpDown)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.restNumericUpDown)).BeginInit();
            this.SuspendLayout();
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Location = new System.Drawing.Point(12, 23);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(65, 15);
            this.label1.TabIndex = 0;
            this.label1.Text = UiStrings.LabelInterval;
            // 
            // label2
            // 
            this.label2.AutoSize = true;
            this.label2.Location = new System.Drawing.Point(12, 56);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(65, 15);
            this.label2.TabIndex = 1;
            this.label2.Text = UiStrings.LabelRest;
            // 
            // intervalNumericUpDown
            // 
            this.intervalNumericUpDown.Location = new System.Drawing.Point(100, 21);
            this.intervalNumericUpDown.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.intervalNumericUpDown.Name = "intervalNumericUpDown";
            this.intervalNumericUpDown.Size = new System.Drawing.Size(65, 25);
            this.intervalNumericUpDown.TabIndex = 2;
            this.intervalNumericUpDown.Value = new decimal(new int[] { 60, 0, 0, 0 });
            // 
            // restNumericUpDown
            // 
            this.restNumericUpDown.Location = new System.Drawing.Point(100, 54);
            this.restNumericUpDown.Maximum = new decimal(new int[] { 3600, 0, 0, 0 });
            this.restNumericUpDown.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.restNumericUpDown.Name = "restNumericUpDown";
            this.restNumericUpDown.Size = new System.Drawing.Size(65, 25);
            this.restNumericUpDown.TabIndex = 3;
            this.restNumericUpDown.Value = new decimal(new int[] { 60, 0, 0, 0 });
            // 
            // saveButton
            // 
            this.saveButton.Location = new System.Drawing.Point(121, 160);
            this.saveButton.Name = "saveButton";
            this.saveButton.Size = new System.Drawing.Size(75, 30);
            this.saveButton.TabIndex = 5;
            this.saveButton.Text = UiStrings.SaveButton;
            this.saveButton.UseVisualStyleBackColor = true;
            this.saveButton.Click += new System.EventHandler(this.saveButton_Click);
            // 
            // label3
            // 
            this.label3.AutoSize = true;
            this.label3.Location = new System.Drawing.Point(171, 23);
            this.label3.Name = "label3";
            this.label3.Size = new System.Drawing.Size(23, 15);
            this.label3.TabIndex = 5;
            this.label3.Text = UiStrings.UnitMinutes;
            // 
            // label4
            // 
            this.label4.AutoSize = true;
            this.label4.Location = new System.Drawing.Point(171, 56);
            this.label4.Name = "label4";
            this.label4.Size = new System.Drawing.Size(23, 15);
            this.label4.TabIndex = 6;
            this.label4.Text = UiStrings.UnitSeconds;
            // 
            // label5
            // 
            this.label5.AutoSize = true;
            this.label5.Location = new System.Drawing.Point(12, 90);
            this.label5.Name = "label5";
            this.label5.Size = new System.Drawing.Size(65, 15);
            this.label5.TabIndex = 7;
            this.label5.Text = UiStrings.LabelExitMode;
            // 
            // exitModeComboBox
            // 
            this.exitModeComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.exitModeComboBox.Items.AddRange(UiStrings.ExitModeItems);
            this.exitModeComboBox.Location = new System.Drawing.Point(100, 87);
            this.exitModeComboBox.Name = "exitModeComboBox";
            this.exitModeComboBox.Size = new System.Drawing.Size(205, 23);
            this.exitModeComboBox.TabIndex = 4;
            // 
            // label6
            // 
            this.label6.AutoSize = true;
            this.label6.Location = new System.Drawing.Point(12, 123);
            this.label6.Name = "label6";
            this.label6.Size = new System.Drawing.Size(41, 15);
            this.label6.TabIndex = 8;
            this.label6.Text = UiStrings.LabelLanguage;
            // 
            // languageComboBox
            // 
            this.languageComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.languageComboBox.Items.AddRange(UiStrings.LanguageItems);
            this.languageComboBox.Location = new System.Drawing.Point(100, 120);
            this.languageComboBox.Name = "languageComboBox";
            this.languageComboBox.Size = new System.Drawing.Size(205, 23);
            this.languageComboBox.TabIndex = 5;
            this.languageComboBox.SelectedIndexChanged += new System.EventHandler(this.languageComboBox_SelectedIndexChanged);
            // 
            // SettingForm
            // 
            this.AcceptButton = this.saveButton;
            this.AutoScaleDimensions = new System.Drawing.SizeF(8F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(317, 204);
            this.Controls.Add(this.languageComboBox);
            this.Controls.Add(this.label6);
            this.Controls.Add(this.exitModeComboBox);
            this.Controls.Add(this.label5);
            this.Controls.Add(this.label4);
            this.Controls.Add(this.label3);
            this.Controls.Add(this.saveButton);
            this.Controls.Add(this.restNumericUpDown);
            this.Controls.Add(this.intervalNumericUpDown);
            this.Controls.Add(this.label2);
            this.Controls.Add(this.label1);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "SettingForm";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = UiStrings.SettingsTitle;
            ((System.ComponentModel.ISupportInitialize)(this.intervalNumericUpDown)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.restNumericUpDown)).EndInit();
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        private Label label1 = null!;
        private Label label2 = null!;
        private NumericUpDown intervalNumericUpDown = null!;
        private NumericUpDown restNumericUpDown = null!;
        private Button saveButton = null!;
        private Label label3 = null!;
        private Label label4 = null!;
        private Label label5 = null!;
        private ComboBox exitModeComboBox = null!;
        private Label label6 = null!;
        private ComboBox languageComboBox = null!;
    }
}