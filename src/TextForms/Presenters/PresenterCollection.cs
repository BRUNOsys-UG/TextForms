namespace TextForms.Presenters;

/// <summary>Host overrides for control presentation. Configure before creating a terminal session.</summary>
public sealed class PresenterCollection
{
    private readonly Dictionary<Type, Func<ControlPresenter>> factories = new();

    /// <summary>
    /// Registers a factory used once per matching registered type in each session.
    /// The nearest registered base type wins, ahead of built-in presenters and ITextFormsContent.
    /// Registering a type again replaces its factory for future sessions.
    /// </summary>
    public void Register<TControl>(Func<ControlPresenter> factory) where TControl : Control
    {
        ArgumentNullException.ThrowIfNull(factory);
        factories[typeof(TControl)] = factory;
    }

    /// <summary>Registers a default without replacing an explicitly configured host presenter.</summary>
    public bool TryRegister<TControl>(Func<ControlPresenter> factory) where TControl : Control
    {
        ArgumentNullException.ThrowIfNull(factory);
        return factories.TryAdd(typeof(TControl), factory);
    }

    internal Dictionary<Type, Func<ControlPresenter>> Snapshot() => new(factories);
}
