namespace TextForms.Terminal;

/// <summary>
/// Advertised terminal features, not a guarantee of what the user sees or hears.
/// Null means unknown. A transport can supply a profile negotiated with its client.
/// </summary>
public sealed record TerminalCapabilities
{
    public TerminalColorDepth? ColorDepth { get; init; }
    public bool? Bell { get; init; }
    public bool? VirtualTerminal { get; init; }
    public bool? Mouse { get; init; }
    public bool IsRemote { get; init; }
    public string Evidence { get; init; } = "Unknown terminal";

    /// <summary>
    /// Reads environment hints only; does not send queries or consume user input.
    /// Remote sessions never inherit local Windows console capabilities.
    /// </summary>
    public static TerminalCapabilities Detect(Func<string, string?> getEnvironmentVariable, bool isWindows)
    {
        ArgumentNullException.ThrowIfNull(getEnvironmentVariable);
        string term = getEnvironmentVariable("TERM")?.Trim().ToLowerInvariant() ?? "";
        string colorTerm = getEnvironmentVariable("COLORTERM")?.Trim().ToLowerInvariant() ?? "";
        bool remote = !string.IsNullOrEmpty(getEnvironmentVariable("SSH_CONNECTION"))
            || !string.IsNullOrEmpty(getEnvironmentVariable("SSH_CLIENT"))
            || !string.IsNullOrEmpty(getEnvironmentVariable("SSH_TTY"));
        var result = new TerminalCapabilities { IsRemote = remote };
        if (term == "dumb")
            return result with { ColorDepth = TerminalColorDepth.Monochrome, VirtualTerminal = false, Evidence = "TERM=dumb" };

        // A multiplexer is itself the terminal we must target. Outer-terminal hints can be stale.
        bool multiplexer = term.StartsWith("screen", StringComparison.Ordinal)
            || term.StartsWith("tmux", StringComparison.Ordinal);
        if (!multiplexer && colorTerm is "truecolor" or "24bit")
            return result with { ColorDepth = TerminalColorDepth.TrueColor, VirtualTerminal = true, Evidence = $"COLORTERM={colorTerm}" };
        if (term.EndsWith("-direct", StringComparison.Ordinal))
            return result with { ColorDepth = TerminalColorDepth.TrueColor, VirtualTerminal = true, Evidence = $"TERM={term}" };
        if (term.EndsWith("-256color", StringComparison.Ordinal))
            return result with { ColorDepth = TerminalColorDepth.Ansi256, VirtualTerminal = true, Evidence = $"TERM={term}" };
        if (term is "xterm" or "screen" or "tmux" or "vt100" or "vt220" or "ansi" or "linux")
            return result with
            {
                ColorDepth = term is "vt100" or "vt220" ? TerminalColorDepth.Monochrome : TerminalColorDepth.Ansi8,
                VirtualTerminal = true,
                Evidence = $"TERM={term}",
            };
        if (isWindows && !remote && term.Length == 0)
            return result with
            {
                ColorDepth = string.IsNullOrEmpty(getEnvironmentVariable("WT_SESSION"))
                    ? TerminalColorDepth.Ansi16 : TerminalColorDepth.TrueColor,
                Evidence = "Local Windows console environment (not probed)",
            };
        return result;
    }
}
