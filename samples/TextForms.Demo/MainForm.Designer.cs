namespace TextForms.Demo;

partial class MainForm
{
    private Label nameLabel = null!;
    private TextBox nameTextBox = null!;
    private Label modeLabel = null!;
    private ComboBox modeComboBox = null!;
    private Button saveButton = null!;
    private Button aboutButton = null!;
    private Label resultLabel = null!;
    private CheckBox enabledCheckBox = null!;
    private CheckBox preventCloseCheckBox = null!;
    private GroupBox optionsGroup = null!;
    private ProgressBar progressBar = null!;

    private void InitializeComponent()
    {
        nameLabel = new Label();
        nameTextBox = new TextBox();
        modeLabel = new Label();
        modeComboBox = new ComboBox();
        saveButton = new Button();
        aboutButton = new Button();
        resultLabel = new Label();
        enabledCheckBox = new CheckBox();
        preventCloseCheckBox = new CheckBox();
        optionsGroup = new GroupBox();
        progressBar = new ProgressBar();
        optionsGroup.SuspendLayout();
        SuspendLayout();

        nameLabel.AutoSize = true;
        nameLabel.Location = new Point(24, 28);
        nameLabel.Name = "nameLabel";
        nameLabel.Size = new Size(50, 15);
        nameLabel.TabIndex = 0;
        nameLabel.Text = "Name:";

        nameTextBox.Location = new Point(130, 24);
        nameTextBox.Name = "nameTextBox";
        nameTextBox.Size = new Size(290, 23);
        nameTextBox.TabIndex = 1;
        nameTextBox.Text = "Benedikt";

        modeLabel.AutoSize = true;
        modeLabel.Location = new Point(24, 62);
        modeLabel.Name = "modeLabel";
        modeLabel.Size = new Size(50, 15);
        modeLabel.TabIndex = 2;
        modeLabel.Text = "Modus:";

        modeComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        modeComboBox.FormattingEnabled = true;
        modeComboBox.Items.AddRange(new object[] { "GUI", "TUI", "Web (später)" });
        modeComboBox.Location = new Point(130, 58);
        modeComboBox.Name = "modeComboBox";
        modeComboBox.Size = new Size(290, 23);
        modeComboBox.TabIndex = 3;
        modeComboBox.SelectedIndex = 1;

        optionsGroup.Controls.Add(enabledCheckBox);
        optionsGroup.Controls.Add(preventCloseCheckBox);
        optionsGroup.Location = new Point(24, 103);
        optionsGroup.Name = "optionsGroup";
        optionsGroup.Size = new Size(396, 93);
        optionsGroup.TabIndex = 4;
        optionsGroup.TabStop = false;
        optionsGroup.Text = "Optionen";

        enabledCheckBox.AutoSize = true;
        enabledCheckBox.Location = new Point(15, 24);
        enabledCheckBox.Name = "enabledCheckBox";
        enabledCheckBox.Size = new Size(152, 19);
        enabledCheckBox.TabIndex = 0;
        enabledCheckBox.Text = "Option aktivieren";
        enabledCheckBox.CheckedChanged += enabledCheckBox_CheckedChanged;

        preventCloseCheckBox.AutoSize = true;
        preventCloseCheckBox.Location = new Point(15, 55);
        preventCloseCheckBox.Name = "preventCloseCheckBox";
        preventCloseCheckBox.Size = new Size(192, 19);
        preventCloseCheckBox.TabIndex = 1;
        preventCloseCheckBox.Text = "Schließen verhindern";

        progressBar.Location = new Point(24, 210);
        progressBar.Name = "progressBar";
        progressBar.Size = new Size(396, 19);
        progressBar.TabIndex = 5;
        progressBar.Minimum = 0;
        progressBar.Maximum = 100;

        resultLabel.Location = new Point(24, 243);
        resultLabel.Name = "resultLabel";
        resultLabel.Size = new Size(396, 24);
        resultLabel.TabIndex = 6;
        resultLabel.Text = "Bereit";

        saveButton.Location = new Point(225, 276);
        saveButton.Name = "saveButton";
        saveButton.Size = new Size(94, 27);
        saveButton.TabIndex = 7;
        saveButton.Text = "Speichern";
        saveButton.UseVisualStyleBackColor = true;
        saveButton.Click += saveButton_Click;

        aboutButton.Location = new Point(327, 276);
        aboutButton.Name = "aboutButton";
        aboutButton.Size = new Size(93, 27);
        aboutButton.TabIndex = 8;
        aboutButton.Text = "Info...";
        aboutButton.UseVisualStyleBackColor = true;
        aboutButton.Click += aboutButton_Click;

        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(450, 326);
        Controls.Add(nameLabel);
        Controls.Add(nameTextBox);
        Controls.Add(modeLabel);
        Controls.Add(modeComboBox);
        Controls.Add(optionsGroup);
        Controls.Add(progressBar);
        Controls.Add(resultLabel);
        Controls.Add(saveButton);
        Controls.Add(aboutButton);
        Name = "MainForm";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "TextForms – WinForms PoC";
        FormClosing += MainForm_FormClosing;
        optionsGroup.ResumeLayout(false);
        optionsGroup.PerformLayout();
        ResumeLayout(false);
        PerformLayout();
    }
}
