using System.Runtime.CompilerServices;
using TextForms.Interop;
using TextForms.Terminal;

namespace TextForms.Presenters;

internal sealed class TreeViewPresenter : ControlPresenter
{
    private sealed class ViewState { public int Rows = 1; public TreeNode? LastSelected; }
    private readonly ConditionalWeakTable<TreeView, ViewState> _states = new();

    internal static List<TreeNode> VisibleNodes(TreeView tree)
    {
        var nodes = new List<TreeNode>();
        void Add(TreeNodeCollection children)
        {
            foreach (TreeNode node in children) { nodes.Add(node); if (node.IsExpanded) Add(node.Nodes); }
        }
        Add(tree.Nodes);
        return nodes;
    }
    internal static Rectangle Area(BorderStyle border, Size size) => border != BorderStyle.None && size.Width >= 3 && size.Height >= 3
        ? new Rectangle(1, 1, size.Width - 2, size.Height - 2) : new Rectangle(Point.Empty, size);

    public override void Paint(Control control, Canvas canvas, PaintContext context)
    {
        var tree = (TreeView)control;
        CellStyle style = context.StyleOf(tree);
        canvas.Fill(' ', style);
        Rectangle area = Area(tree.BorderStyle, canvas.Size);
        if (area.Y > 0) context.DrawFrame(canvas, canvas.Bounds, context.Glyphs.FieldBorder, style, raised: false);
        Canvas inner = canvas.Slice(area);
        List<TreeNode> nodes = VisibleNodes(tree);
        ViewState state = _states.GetOrCreateValue(tree);
        state.Rows = Math.Max(1, area.Height);
        int top = Math.Max(0, nodes.IndexOf(tree.TopNode!));
        if (!ReferenceEquals(state.LastSelected, tree.SelectedNode))
        {
            state.LastSelected = tree.SelectedNode;
            int index = nodes.IndexOf(tree.SelectedNode!);
            if (index >= 0) top = Math.Clamp(top, Math.Max(0, index - state.Rows + 1), index);
        }
        top = Math.Clamp(top, 0, Math.Max(0, nodes.Count - state.Rows));
        if (nodes.Count > 0) tree.TopNode = nodes[top];
        bool scroll = context.DrawScrollBar(inner, area.Width - 1, 0, area.Height, top, state.Rows, nodes.Count, style);
        int width = Math.Max(0, area.Width - (scroll ? 1 : 0));
        for (int row = 0; row < area.Height && top + row < nodes.Count; row++)
        {
            TreeNode node = nodes[top + row];
            bool selected = ReferenceEquals(node, tree.SelectedNode) && (context.IsFocused(tree) || !tree.HideSelection);
            CellStyle rowStyle = selected ? style with
            {
                Foreground = context.IsFocused(tree) ? context.Theme.SelectionText : context.Theme.InactiveSelectionText,
                Background = context.IsFocused(tree) ? context.Theme.SelectionBackground : context.Theme.InactiveSelectionBackground,
            } : style;
            inner.Fill(new Rectangle(0, row, width, 1), ' ', rowStyle);
            string text = new string(' ', node.Level * 2) + (node.Nodes.Count == 0 || !tree.ShowPlusMinus ? "    " : node.IsExpanded ? "[-] " : "[+] ") + node.Text;
            inner.DrawText(0, row, text.AsSpan(0, Math.Min(width, text.Length)), rowStyle);
        }
    }
    public override bool WantsKey(Control control, Keys keyData) => (keyData & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown;
    public override void HandleKey(Control control, Keys keyData)
    {
        if ((keyData & (Keys.Alt | Keys.Control)) != 0) return;
        var tree = (TreeView)control;
        List<TreeNode> nodes = VisibleNodes(tree);
        if (nodes.Count == 0) return;
        TreeNode current = tree.SelectedNode ?? nodes[0];
        int index = Math.Max(0, nodes.IndexOf(current));
        int rows = _states.GetOrCreateValue(tree).Rows;
        switch (keyData & Keys.KeyCode)
        {
            case Keys.Left:
                if (current.IsExpanded) current.Collapse(true);
                else if (current.Parent is { } parent) ItemControlHooks.Select(tree, parent, TreeViewAction.ByKeyboard);
                return;
            case Keys.Right:
                if (!current.IsExpanded && current.Nodes.Count > 0) current.Expand();
                else if (current.Nodes.Count > 0) ItemControlHooks.Select(tree, current.Nodes[0], TreeViewAction.ByKeyboard);
                return;
        }
        int target = (keyData & Keys.KeyCode) switch
        {
            Keys.Up => index - 1, Keys.Down => index + 1, Keys.Home => 0, Keys.End => nodes.Count - 1,
            Keys.PageUp => index - Math.Max(1, rows - 1), Keys.PageDown => index + Math.Max(1, rows - 1), _ => index,
        };
        ItemControlHooks.Select(tree, nodes[Math.Clamp(target, 0, nodes.Count - 1)], TreeViewAction.ByKeyboard);
    }
    public override bool WantsChar(Control control, char character) => true;
    public override void HandleChar(Control control, char character)
    {
        if (char.IsControl(character)) return;
        var tree = (TreeView)control;
        List<TreeNode> nodes = VisibleNodes(tree);
        int current = nodes.IndexOf(tree.SelectedNode!);
        for (int step = 1; step <= nodes.Count; step++)
        {
            TreeNode node = nodes[(Math.Max(-1, current) + step) % nodes.Count];
            if (node.Text.StartsWith(character.ToString(), StringComparison.CurrentCultureIgnoreCase))
            { ItemControlHooks.Select(tree, node, TreeViewAction.ByKeyboard); return; }
        }
    }
    public override bool HandleScrollBar(Control control, Size size, Point cell)
    {
        var tree = (TreeView)control;
        List<TreeNode> nodes = VisibleNodes(tree);
        int top = Math.Max(0, nodes.IndexOf(tree.TopNode!));
        if (!ScrollBar.TryScroll(cell, Area(tree.BorderStyle, size), top, _states.GetOrCreateValue(tree).Rows, nodes.Count, out int next)) return false;
        if (nodes.Count > 0) tree.TopNode = nodes[next];
        return true;
    }
    public override void HandleWheel(Control control, int delta)
    {
        var tree = (TreeView)control;
        List<TreeNode> nodes = VisibleNodes(tree);
        if (nodes.Count == 0) return;
        int top = Math.Max(0, nodes.IndexOf(tree.TopNode!));
        tree.TopNode = nodes[Math.Clamp(top + (delta > 0 ? -3 : 3), 0, Math.Max(0, nodes.Count - _states.GetOrCreateValue(tree).Rows))];
    }
    public override void HandleClick(Control control, Size size, Point cell, MouseEventArgs e)
    {
        var tree = (TreeView)control;
        if (HandleScrollBar(control, size, cell)) return;
        Rectangle area = Area(tree.BorderStyle, size);
        if (!area.Contains(cell)) return;
        List<TreeNode> nodes = VisibleNodes(tree);
        int index = Math.Max(0, nodes.IndexOf(tree.TopNode!)) + cell.Y - area.Y;
        if (index >= nodes.Count) return;
        TreeNode node = nodes[index];
        int column = cell.X - area.X - node.Level * 2;
        if (tree.ShowPlusMinus && node.Nodes.Count > 0 && column is >= 0 and < 3)
        { if (node.IsExpanded) node.Collapse(true); else node.Expand(); return; }
        ItemControlHooks.Select(tree, node, TreeViewAction.ByMouse);
        if (!tree.IsDisposed) base.HandleClick(control, size, cell, e);
    }
    public override void HandleDoubleClick(Control control, Size size, Point cell, MouseEventArgs e)
    {
        var tree = (TreeView)control;
        if (tree.SelectedNode is { Nodes.Count: > 0 } node) { if (node.IsExpanded) node.Collapse(true); else node.Expand(); }
        base.HandleDoubleClick(control, size, cell, e);
    }
}
