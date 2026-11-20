using System.Globalization;

namespace TextForms;

/// <summary>
/// What <see cref="MessageBox.Show(string)"/> displays in a terminal session. The native message
/// box is a window of the operating system, so it is replaced by an ordinary form that the
/// session renders like any other.
/// </summary>
internal static class TextMessageBox
{
    public static DialogResult Show(
        TerminalSession session,
        string? text,
        string? caption,
        MessageBoxButtons buttons,
        MessageBoxDefaultButton defaultButton)
    {
        using var form = new MessageBoxForm(text ?? string.Empty, caption ?? string.Empty, buttons, defaultButton, session.Options.CellScale);
        return session.ShowDialog(form);
    }

    private sealed class MessageBoxForm : Form
    {
        private const int MaxTextWidth = 60;
        private const int ButtonGap = 2;

        private readonly bool _hasCancel;
        private readonly DialogResult _onlyResult;

        public MessageBoxForm(string text, string caption, MessageBoxButtons buttons, MessageBoxDefaultButton defaultButton, SizeF cellScale)
        {
            // Laid out directly in cells: without auto scaling the cell size is a known constant.
            AutoScaleMode = AutoScaleMode.None;
            CellMetrics metrics = CellMetrics.Create(this, cellScale, roomy: false);

            DialogResult[] results = GetResults(buttons);
            _hasCancel = Array.IndexOf(results, DialogResult.Cancel) >= 0;
            _onlyResult = results.Length == 1 ? results[0] : DialogResult.None;

            List<string> lines = Wrap(text, MaxTextWidth);
            string[] captions = Array.ConvertAll(results, GetCaption);
            int buttonWidth = Math.Max(10, captions.Max(c => c.Replace("&", string.Empty).Length) + 4);
            int buttonsWidth = results.Length * buttonWidth + (results.Length - 1) * ButtonGap;
            int contentWidth = Math.Max(Math.Max(buttonsWidth, lines.Max(line => line.Length)), caption.Length + 4);

            SuspendLayout();
            Text = caption;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(metrics.ToPixelsX(contentWidth + 4), metrics.ToPixelsY(lines.Count + 4));

            Controls.Add(new Label
            {
                AutoSize = true,
                UseMnemonic = false,
                Text = string.Join(Environment.NewLine, lines),
                Location = new Point(metrics.ToPixelsX(2), metrics.ToPixelsY(1)),
            });

            int left = 2 + (contentWidth - buttonsWidth) / 2;
            int defaultIndex = Math.Min(results.Length - 1, defaultButton switch
            {
                MessageBoxDefaultButton.Button2 => 1,
                MessageBoxDefaultButton.Button3 => 2,
                MessageBoxDefaultButton.Button4 => 3,
                _ => 0,
            });
            for (int i = 0; i < results.Length; i++)
            {
                var button = new Button
                {
                    Text = captions[i],
                    DialogResult = results[i],
                    TabIndex = i,
                    Location = new Point(metrics.ToPixelsX(left + i * (buttonWidth + ButtonGap)), metrics.ToPixelsY(lines.Count + 2)),
                    Size = new Size(metrics.ToPixelsX(buttonWidth), metrics.ToPixelsY(1)),
                };
                Controls.Add(button);
                if (i == defaultIndex)
                {
                    AcceptButton = button;
                    ActiveControl = button;
                }

                if (results[i] == DialogResult.Cancel || results.Length == 1)
                {
                    CancelButton = button;
                }
            }

            ResumeLayout(performLayout: false);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // A message box without a Cancel button cannot be dismissed; one with a single
            // button answers with that button.
            if (DialogResult == DialogResult.Cancel && !_hasCancel)
            {
                if (_onlyResult != DialogResult.None)
                {
                    DialogResult = _onlyResult;
                }
                else
                {
                    e.Cancel = true;
                }
            }

            base.OnFormClosing(e);
        }

        private static DialogResult[] GetResults(MessageBoxButtons buttons) => buttons switch
        {
            MessageBoxButtons.OKCancel => [DialogResult.OK, DialogResult.Cancel],
            MessageBoxButtons.AbortRetryIgnore => [DialogResult.Abort, DialogResult.Retry, DialogResult.Ignore],
            MessageBoxButtons.YesNoCancel => [DialogResult.Yes, DialogResult.No, DialogResult.Cancel],
            MessageBoxButtons.YesNo => [DialogResult.Yes, DialogResult.No],
            MessageBoxButtons.RetryCancel => [DialogResult.Retry, DialogResult.Cancel],
            MessageBoxButtons.CancelTryContinue => [DialogResult.Cancel, DialogResult.TryAgain, DialogResult.Continue],
            _ => [DialogResult.OK],
        };

        private static string GetCaption(DialogResult result)
        {
            bool german = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de";
            return result switch
            {
                DialogResult.OK => "OK",
                DialogResult.Cancel => german ? "Abbrechen" : "Cancel",
                DialogResult.Yes => german ? "&Ja" : "&Yes",
                DialogResult.No => german ? "&Nein" : "&No",
                DialogResult.Abort => german ? "&Abbrechen" : "&Abort",
                DialogResult.Retry => german ? "&Wiederholen" : "&Retry",
                DialogResult.Ignore => german ? "&Ignorieren" : "&Ignore",
                DialogResult.TryAgain => german ? "&Wiederholen" : "&Try Again",
                DialogResult.Continue => german ? "W&eiter" : "&Continue",
                _ => result.ToString(),
            };
        }

        private static List<string> Wrap(string text, int width)
        {
            var lines = new List<string>();
            foreach (string paragraph in text.ReplaceLineEndings("\n").Split('\n'))
            {
                string rest = paragraph;
                while (rest.Length > width)
                {
                    int split = rest.LastIndexOf(' ', width);
                    if (split <= 0)
                    {
                        split = width;
                    }

                    lines.Add(rest[..split].TrimEnd());
                    rest = rest[split..].TrimStart();
                }

                lines.Add(rest);
            }

            return lines;
        }
    }
}
