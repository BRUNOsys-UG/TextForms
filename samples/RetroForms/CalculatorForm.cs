using System.Globalization;

namespace RetroForms;

internal sealed class CalculatorForm : SampleForm
{
    private readonly TextBox _display;
    private decimal _left;
    private string? _operation;
    private bool _fresh = true;

    public CalculatorForm() : base("Taschenrechner", 330, 340)
    {
        _display = AddText(16, 16, 296);
        _display.ReadOnly = true;
        _display.TextAlign = HorizontalAlignment.Right;
        _display.Text = "0";
        string[] keys = ["C", "CE", "Back", "/", "7", "8", "9", "*", "4", "5", "6", "-", "1", "2", "3", "+", "+/-", "0", ".", "="];
        for (int i = 0; i < keys.Length; i++)
        {
            string key = keys[i];
            AddButton(key, 16 + i % 4 * 76, 64 + i / 4 * 48, 68, () => Input(key));
        }
        KeyPreview = true;
        KeyPress += (_, e) =>
        {
            if ("0123456789.+-*/=".Contains(e.KeyChar) || e.KeyChar is '\r' or '\b' or '\u001b' or ',')
            {
                Input(e.KeyChar switch { '\r' => "=", '\b' => "Back", '\u001b' => "C", ',' => ".", _ => e.KeyChar.ToString() });
                e.Handled = true;
            }
        };
        var edit = new ToolStripMenuItem("&Bearbeiten");
        edit.DropDownItems.AddRange([
            Command("&Alles loeschen", () => Input("C"), Keys.Control | Keys.L),
            Command("&Eingabe loeschen", () => Input("CE")),
            Command("&Letzte Ziffer loeschen", () => Input("Back")),
        ]);
        AddMenuBar(true, FileMenu(), edit);
    }

    internal string Display => _display.Text;

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData is Keys.Enter or Keys.Escape)
        {
            Input(keyData == Keys.Enter ? "=" : "C");
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    internal void Input(string key)
    {
        if (key == "C") { _left = 0; _operation = null; _fresh = true; _display.Text = "0"; return; }
        if (key == "CE") { _display.Text = "0"; _fresh = true; return; }
        if (key == "Back") { if (!_fresh) _display.Text = _display.Text.Length > 1 ? _display.Text[..^1] : "0"; if (_display.Text == "-") _display.Text = "0"; return; }
        if (key is "+" or "-" or "*" or "/" or "=")
        {
            if (!decimal.TryParse(_display.Text, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value)) return;
            try
            {
                if (_operation is not null && !_fresh)
                    value = _operation switch { "+" => _left + value, "-" => _left - value, "*" => _left * value, "/" => _left / value, _ => value };
                _display.Text = value.ToString(CultureInfo.InvariantCulture);
                _left = value;
                _operation = key == "=" ? null : key;
                _fresh = true;
            }
            catch (ArithmeticException) { _display.Text = "Fehler"; _operation = null; _fresh = true; }
            return;
        }
        if (key == "+/-")
        {
            if (decimal.TryParse(_display.Text, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value)) _display.Text = (-value).ToString(CultureInfo.InvariantCulture);
            return;
        }
        if (key != "." && (key.Length != 1 || !char.IsAsciiDigit(key[0]))) return;
        string next = _fresh ? "0" : _display.Text;
        if (key == ".") { if (!next.Contains('.')) next += "."; }
        else next = next == "0" ? key : next + key;
        if (decimal.TryParse(next, NumberStyles.Number, CultureInfo.InvariantCulture, out _)) { _display.Text = next; _fresh = false; }
    }
}
