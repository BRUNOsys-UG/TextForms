namespace TextForms;

/// <summary>Readable content for owner-drawn controls, independent of their graphical painting.</summary>
public interface ITextFormsContent
{
    string TerminalText { get; }
}
