namespace TextForms.Demo;

public partial class MainForm : Form
{
    public MainForm()
    {
        InitializeComponent();
    }

    private void saveButton_Click(object? sender, EventArgs e)
    {
        resultLabel.Text = $"Gespeichert: {nameTextBox.Text} / {modeComboBox.Text}";
        progressBar.Value = 100;
    }

    private void enabledCheckBox_CheckedChanged(object? sender, EventArgs e)
    {
        resultLabel.Text = enabledCheckBox.Checked ? "Option aktiviert" : "Option deaktiviert";
    }

    private void aboutButton_Click(object? sender, EventArgs e)
    {
        Form about = new()
        {
            Text = "Über TextForms",
            ClientSize = new System.Drawing.Size(360, 100),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false
        };
        about.Controls.Add(new Label
        {
            Text = "Ein WinForms-Build – GUI oder TUI.",
            Left = 18, Top = 14, Width = 315, Height = 25
        });
        Button close = new()
        {
            Text = "Schließen",
            Left = 235, Top = 55, Width = 100, Height = 26
        };
        close.Click += (_, _) =>
        {
            about.Close();
        };
        about.Controls.Add(close);


            using (about)
                about.ShowDialog(this);
        
    }

    private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        // Tests that the virtual system menu's Close respects FormClosing.Cancel.
        if (preventCloseCheckBox.Checked)
        {
            e.Cancel = true;
            resultLabel.Text = "Schließen blockiert – Häkchen entfernen!";
        }
    }
}
