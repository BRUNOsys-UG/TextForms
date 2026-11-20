namespace TextForms.Interop;

/// <summary>
/// Brings <c>await</c> continuations, <see cref="System.ComponentModel.BackgroundWorker"/> events and
/// everything else that uses the synchronization context back to the session's UI thread.
/// It replaces <see cref="WindowsFormsSynchronizationContext"/>, which needs a window to post messages to.
/// </summary>
internal sealed class TextFormsSynchronizationContext(TerminalSession session) : SynchronizationContext
{
    public override void Post(SendOrPostCallback d, object? state) =>
        session.Post(
            () =>
            {
                d(state);
                return null;
            },
            rethrowOnUiThread: true);

    public override void Send(SendOrPostCallback d, object? state)
    {
        if (session.IsUiThread)
        {
            d(state);
            return;
        }

        session.Post(
            () =>
            {
                d(state);
                return null;
            },
            rethrowOnUiThread: false).GetAwaiter().GetResult();
    }

    public override SynchronizationContext CreateCopy() => this;
}
