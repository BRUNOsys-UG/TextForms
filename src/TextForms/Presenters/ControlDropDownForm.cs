namespace TextForms.Presenters;

/// <summary>A transient, borderless host positioned against a control in terminal cells.</summary>
internal sealed class ControlDropDownForm(Control anchor, Size cellSize) : Form
{
    internal Control OwnerControl { get; } = anchor;
    internal Size CellSize { get; } = cellSize;

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData is Keys.Escape or Keys.F4 or (Keys.Alt | Keys.Up) or (Keys.Alt | Keys.Down))
        {
            DialogResult = DialogResult.Cancel;
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
