using System.Text.Json;
using System.Text.Json.Serialization;
using TextForms.Terminal;

namespace TextForms.Runner.Hook;

/// <summary>Optional reproducible keyboard input for runner smoke tests.</summary>
internal static class InputScript
{
    internal static ScriptedTerminal Load(string path)
    {
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        options.Converters.Add(new JsonStringEnumConverter());
        Step[] steps = JsonSerializer.Deserialize<Step[]>(File.ReadAllText(path), options)
            ?? throw new InvalidDataException("The input script must be a JSON array.");
        var terminal = new ScriptedTerminal();
        foreach (Step step in steps)
        {
            if (step.Text is { } text && step.Key is null && step.Click is null) terminal.Type(text);
            else if (step.Key is { } key && step.Text is null && step.Click is null) terminal.Press(key, step.Modifiers);
            else if (step.Click is { } click && step.Text is null && step.Key is null) terminal.Click(click.X, click.Y);
            else throw new InvalidDataException("Each input step needs exactly one of 'text', 'key' or 'click'.");
        }
        return terminal;
    }

    private sealed record Step(string? Text, ConsoleKey? Key, ConsoleModifiers Modifiers = 0, Point? Click = null);
}
