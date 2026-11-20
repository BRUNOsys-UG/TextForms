namespace HelloForms;

// The form from IDEA.md §12, exactly as a WinForms project would contain it:
// this file plus the designer-generated MainForm.Designer.cs next to it.
public partial class MainForm : Form
{
    public MainForm()
    {
        InitializeComponent();
    }

    private void button1_Click(
        object sender,
        EventArgs e)
    {
        label1.Text = textBox1.Text;
    }
}
