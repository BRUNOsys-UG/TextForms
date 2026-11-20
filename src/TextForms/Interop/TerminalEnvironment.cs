using System.Reflection;

namespace TextForms.Interop;

/// <summary>
/// Makes the pixel layout of forms the same on every machine.
/// <para>
/// The terminal layout is derived from the pixel layout that WinForms computes, and that depends
/// on two settings of the machine the process happens to run on: the display scaling (DPI) and
/// the text size from the accessibility settings. Windows applies the text size to the system
/// fonts, and WinForms applies it to a default font the application sets explicitly as well.
/// Controls that size themselves by their font then no longer grow in proportion to the rest of
/// the form, and end up a row higher or lower.
/// </para>
/// <para>
/// In a terminal neither setting means anything: the terminal decides how large a character is.
/// So for terminal mode the process is made DPI-unaware and the default fonts are set to the
/// design font, unscaled. This has to happen before the first form is constructed, because a
/// form scales itself while its designer code runs.
/// </para>
/// </summary>
internal static class TerminalEnvironment
{
    private const string DesignFontFamily = "Segoe UI";
    private const float DesignFontSize = 9f;

    private static readonly object s_gate = new();

    /// <summary>Whether the process has been prepared for terminal mode.</summary>
    public static bool IsPrepared { get; private set; }

    /// <param name="configure">
    /// The application's own configuration, typically <c>ApplicationConfiguration.Initialize</c>.
    /// It runs after the DPI mode is fixed, so its own choice of a DPI mode has no effect, and
    /// before the fonts are normalized, so a default font it sets is respected.
    /// </param>
    public static void Prepare(Action? configure)
    {
        lock (s_gate)
        {
            // Only the first call in a process can set the DPI mode; later ones are ignored by Windows.
            Application.SetHighDpiMode(HighDpiMode.DpiUnaware);
            configure?.Invoke();
            NormalizeFonts();
            IsPrepared = true;
        }
    }

    /// <summary>
    /// Sets the default font of controls and of menu and status bars to the design font at its
    /// nominal size. A font the application chose with Application.SetDefaultFont stays, but
    /// without the scaling to the Windows text size.
    /// </summary>
    internal static void NormalizeFonts()
    {
        FieldInfo applicationFont = Field(typeof(Application), "s_defaultFont");
        FieldInfo applicationFontScaled = Field(typeof(Application), "s_defaultFontScaled");
        FieldInfo controlFont = Field(typeof(Control), "s_defaultFont");
        FieldInfo toolStripFont = Field(typeof(ToolStripManager), "s_defaultFont");

        Font design = applicationFont.GetValue(null) is Font { IsSystemFont: false } chosen
            ? chosen
            : new Font(DesignFontFamily, DesignFontSize);

        // Fonts that were current until now may still be referenced by existing controls,
        // so they are replaced, not disposed.
        applicationFont.SetValue(null, design);
        applicationFontScaled.SetValue(null, null);
        controlFont.SetValue(null, design);
        toolStripFont.SetValue(null, design);
    }

    private static FieldInfo Field(Type type, string name) =>
        type.GetField(name, BindingFlags.Static | BindingFlags.NonPublic)
        ?? throw new PlatformNotSupportedException(
            $"This version of Windows Forms ({typeof(Control).Assembly.GetName().Version}) is not supported by " +
            $"TextForms: the default font field '{type.Name}.{name}' was not found.");
}
