using System.Runtime.CompilerServices;

namespace TextForms.Presenters;

internal static class ControlInvalidation
{
    private sealed class Revision { public int Value; }
    private static readonly ConditionalWeakTable<Control, Revision> revisions = new();
    internal static void Touch(Control control) => revisions.GetOrCreateValue(control).Value++;
    internal static int Version(Control control) => revisions.GetOrCreateValue(control).Value;
}
