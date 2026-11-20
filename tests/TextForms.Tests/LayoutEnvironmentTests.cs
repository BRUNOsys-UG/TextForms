using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace TextForms.Tests;

/// <summary>
/// The tests that compare whole screens against expected text assume the pixel layout that
/// WinForms produces at 96 DPI with the standard font. If a machine deviates, those tests fail
/// by a row or a column, which says little about the cause. This test states the assumptions
/// and reports what it measured instead.
/// </summary>
public sealed class LayoutEnvironmentTests(ITestOutputHelper output)
{
    [Fact]
    public void MachineProducesTheLayoutTheExpectedScreensWereWrittenFor()
    {
        using var form = new HelloForms.MainForm();
        using var textBox = new TextBox();
        using var radioButton = new RadioButton { AutoSize = true, Text = "Schnell" };
        using var comboBox = new ComboBox();
        Font font = Control.DefaultFont;
        Control label = form.Controls["label1"]!;
        Control fixtureTextBox = form.Controls["textBox1"]!;

        string measured = string.Join(
            Environment.NewLine,
            $"OS: {Environment.OSVersion.VersionString}, .NET {Environment.Version}",
            $"Session: {Process.GetCurrentProcess().SessionId}, interactive: {Environment.UserInteractive}, user: {Environment.UserName}",
            $"High-DPI mode: {Application.HighDpiMode}, form.DeviceDpi: {form.DeviceDpi}",
            $"Control.DefaultFont: {font.Name} {font.SizeInPoints}pt, unit {font.Unit}, height {font.Height}px",
            $"SystemFonts.MessageBoxFont: {SystemFonts.MessageBoxFont?.Name} {SystemFonts.MessageBoxFont?.SizeInPoints}pt",
            $"Fixture form: AutoScaleMode {form.AutoScaleMode}, AutoScaleDimensions {form.AutoScaleDimensions}, ClientSize {form.ClientSize}",
            $"Fixture label1: {label.Bounds}, textBox1: {fixtureTextBox.Bounds}, button1: {form.Controls["button1"]!.Bounds}",
            $"TextBox.PreferredHeight: {textBox.PreferredHeight}, ComboBox.PreferredHeight: {comboBox.PreferredHeight}, RadioButton.PreferredSize: {radioButton.PreferredSize}");
        output.WriteLine(measured);

        // The values the expected screens were written against: 96 DPI, standard font.
        string failure = "This machine lays forms out differently than the expected screens assume:" + Environment.NewLine + measured;
        Assert.True(form.DeviceDpi == 96, failure);
        Assert.True(font.Name == "Segoe UI" && Math.Abs(font.SizeInPoints - 9f) < 0.01f, failure);
        Assert.True(form.AutoScaleDimensions == new SizeF(7f, 15f), failure);
        Assert.True(label.Bounds == new Rectangle(12, 15, 37, 21), failure);
        Assert.True(fixtureTextBox.Bounds == new Rectangle(12, 41, 260, 23), failure);
        Assert.True(textBox.PreferredHeight == 23, failure);
        Assert.True(radioButton.PreferredSize.Height == 22, failure);
    }
}
