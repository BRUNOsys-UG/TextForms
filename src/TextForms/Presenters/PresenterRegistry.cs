namespace TextForms.Presenters;

/// <summary>
/// Finds the presenter for a control by its type. Derived controls inherit the presenter of
/// their base class, so a customized TextBox is still presented as a text box.
/// </summary>
internal sealed class PresenterRegistry : IDisposable
{
    private readonly Dictionary<Type, Func<ControlPresenter>> hostFactories;
    private readonly Dictionary<Type, ControlPresenter> hostPresenters = new();
    public void Dispose()
    {
        foreach (var presenter in hostPresenters.Values.Distinct()) presenter.Dispose();
        hostPresenters.Clear();
    }
    private static readonly ControlPresenter s_container = new ContainerPresenter();
    private static readonly ControlPresenter s_placeholder = new PlaceholderPresenter();
    private static readonly ControlPresenter s_content = new ContentPresenter();

    private readonly Dictionary<Type, ControlPresenter> _presenters = new()
    {
        [typeof(Label)] = new LabelPresenter(),
        [typeof(Button)] = new ButtonPresenter(),
        [typeof(CheckBox)] = new CheckBoxPresenter(),
        [typeof(RadioButton)] = new RadioButtonPresenter(),
        [typeof(TextBox)] = new TextBoxPresenter(),
        [typeof(NumericUpDown)] = new NumericUpDownPresenter(),
        [typeof(DateTimePicker)] = new DateTimePickerPresenter(),
        [typeof(MonthCalendar)] = new MonthCalendarPresenter(),
        [typeof(GroupBox)] = new GroupBoxPresenter(),
        [typeof(ListBox)] = new ListBoxPresenter(),
        [typeof(CheckedListBox)] = new CheckedListBoxPresenter(),
        [typeof(TreeView)] = new TreeViewPresenter(),
        [typeof(ListView)] = new ListViewPresenter(),
        [typeof(DataGridView)] = new DataGridViewPresenter(),
        [typeof(ComboBox)] = new ComboBoxPresenter(),
        [typeof(ProgressBar)] = new ProgressBarPresenter(),
        [typeof(TrackBar)] = new TrackBarPresenter(),
        [typeof(System.Windows.Forms.ScrollBar)] = new ScrollBarPresenter(),
        [typeof(TabControl)] = new TabControlPresenter(),
        [typeof(MenuStrip)] = new MenuStripPresenter(),
        [typeof(ToolStrip)] = new ToolStripPresenter(),
        [typeof(StatusStrip)] = new StatusStripPresenter(),

        // Panel, UserControl, FlowLayoutPanel, TableLayoutPanel, SplitContainer, embedded forms ...
        [typeof(ScrollableControl)] = s_container,
    };

    internal PresenterRegistry(bool showImagePlaceholders = true, Func<float>? imageCellAspectRatio = null, PresenterCollection? hosts = null)
    {
        hostFactories = hosts?.Snapshot() ?? new();
        _presenters[typeof(PictureBox)] = new PictureBoxPresenter(showImagePlaceholders, imageCellAspectRatio ?? (() => 0.5f));
    }

    internal Rectangle BoundsOf(Control control, CellMetrics metrics)
    {
        var bounds = For(control).GetCellBounds(control, metrics);
        // A handle-less WinForms scroll container records its position without moving child HWNDs.
        if (control.Parent is ScrollableControl { AutoScroll: true, IsHandleCreated: false } viewport)
        {
            var scroll = viewport.AutoScrollPosition;
            bounds.Offset(-metrics.ToColumns(-scroll.X), -metrics.ToRows(-scroll.Y));
        }
        return bounds;
    }

    public ControlPresenter For(Control control)
    {
        Type type = control.GetType();
        for (Type? candidate = type; candidate != null; candidate = candidate.BaseType)
        {
            if (!hostFactories.TryGetValue(candidate, out var factory)) continue;
            if (!hostPresenters.TryGetValue(candidate, out var host))
                hostPresenters[candidate] = host = factory() ?? throw new InvalidOperationException($"Presenter factory for {candidate} returned null.");
            return host;
        }
        if (control is ITextFormsContent) return s_content;
        if (_presenters.TryGetValue(type, out ControlPresenter? presenter))
        {
            return presenter;
        }

        presenter = s_placeholder;
        for (Type? current = type.BaseType; current is not null && current != typeof(Control); current = current.BaseType)
        {
            if (_presenters.TryGetValue(current, out ControlPresenter? inherited))
            {
                presenter = inherited;
                break;
            }
        }

        _presenters[type] = presenter;
        return presenter;
    }
}
