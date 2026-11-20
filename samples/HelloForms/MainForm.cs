namespace HelloForms;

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
        MessageBox.Show("Hello, " + textBox1.Text + "!");
    }
}
