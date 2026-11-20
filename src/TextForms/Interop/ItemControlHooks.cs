using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace TextForms.Interop;

/// <summary>Managed selection/expansion state and notifications normally supplied by common controls.</summary>
internal static class ItemControlHooks
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly FieldInfo SelectedNode = Field(typeof(TreeView), "selectedNode");
    private static readonly FieldInfo Expanded = Field(typeof(TreeNode), "expandOnRealization");
    private static readonly FieldInfo SavedSelection = Field(typeof(ListView), "savedSelectedItems");
    private static readonly FieldInfo SelectionOwner = Field(typeof(ListView.SelectedIndexCollection), "owner");
    internal sealed class ListState
    {
        public ListViewItem? Focused;
        public int Top;
        public SortedDictionary<int, ListViewItem> VirtualSelection { get; } = new();
    }
    internal sealed class TreeState { public TreeNode? Top; }
    private static readonly ConditionalWeakTable<ListView, ListState> Lists = new();
    private static readonly ConditionalWeakTable<TreeView, TreeState> Trees = new();
    internal static ListState State(ListView list) => Lists.GetOrCreateValue(list);
    internal static TreeState State(TreeView tree) => Trees.GetOrCreateValue(tree);

    internal static void Install(Harmony harmony)
    {
        void Patch(Type type, string member, string prefix, bool setter = false, string? postfix = null, Type[]? parameters = null)
        {
            MethodInfo method = parameters is not null ? type.GetMethod(member, Instance, parameters)!
                : setter ? type.GetProperty(member, Instance)!.SetMethod! : type.GetProperty(member, Instance)!.GetMethod!;
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(ItemControlHooks).GetMethod(prefix, BindingFlags.Static | BindingFlags.NonPublic)!),
                postfix: postfix is null ? null : new HarmonyMethod(typeof(ItemControlHooks).GetMethod(postfix, BindingFlags.Static | BindingFlags.NonPublic)!));
        }
        Patch(typeof(TreeView), nameof(TreeView.SelectedNode), nameof(TreeGetSelected));
        Patch(typeof(TreeView), nameof(TreeView.SelectedNode), nameof(TreeSetSelected), setter: true);
        Patch(typeof(TreeView), nameof(TreeView.TopNode), nameof(TreeGetTop));
        Patch(typeof(TreeView), nameof(TreeView.TopNode), nameof(TreeSetTop), setter: true);
        Patch(typeof(TreeNode), nameof(TreeNode.IsExpanded), nameof(NodeIsExpanded));
        Patch(typeof(TreeNode), nameof(TreeNode.Expand), nameof(NodeExpand), parameters: []);
        Patch(typeof(TreeNode), nameof(TreeNode.Collapse), nameof(NodeCollapse), parameters: [typeof(bool)]);
        Patch(typeof(ListViewItem), nameof(ListViewItem.Selected), nameof(ItemSelecting), setter: true, postfix: nameof(ItemSelected));
        Patch(typeof(ListViewItem), nameof(ListViewItem.Selected), nameof(ItemGetSelected));
        Patch(typeof(ListViewItem), nameof(ListViewItem.Focused), nameof(ItemGetFocused));
        Patch(typeof(ListViewItem), nameof(ListViewItem.Focused), nameof(ItemSetFocused), setter: true);
        Patch(typeof(ListView), nameof(ListView.FocusedItem), nameof(ListGetFocused));
        Patch(typeof(ListView), nameof(ListView.FocusedItem), nameof(ListSetFocused), setter: true);
        Patch(typeof(ListView), nameof(ListView.TopItem), nameof(ListGetTop));
        Patch(typeof(ListView), nameof(ListView.TopItem), nameof(ListSetTop), setter: true);
        Patch(typeof(ListView), nameof(ListView.SelectedItems), nameof(RefreshSelection));
        Patch(typeof(ListView), nameof(ListView.SelectedIndices), nameof(RefreshSelection));
        Patch(typeof(ListView.SelectedIndexCollection), nameof(ListView.SelectedIndexCollection.Add), nameof(VirtualSelectionAdd), parameters: [typeof(int)]);
        Patch(typeof(ListView.SelectedIndexCollection), nameof(ListView.SelectedIndexCollection.Remove), nameof(VirtualSelectionRemove), parameters: [typeof(int)]);
        Patch(typeof(ListView.SelectedIndexCollection), nameof(ListView.SelectedIndexCollection.Clear), nameof(VirtualSelectionClear), parameters: []);
    }

    private static FieldInfo Field(Type type, string name) => type.GetFields(Instance)
        .Single(f => f.Name.TrimStart('_').Equals(name, StringComparison.OrdinalIgnoreCase));

    internal static void Raise(object control, string method, EventArgs args)
    {
        try { control.GetType().GetMethod(method, Instance)!.Invoke(control, [args]); }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw(); throw; }
    }

    internal static void Select(TreeView tree, TreeNode? node, TreeViewAction action)
    {
        TreeNode? previous = tree.SelectedNode;
        if (ReferenceEquals(previous, node)) return;
        if (node is not null && !ReferenceEquals(node.TreeView, tree)) throw new ArgumentException("Node belongs to another tree.");
        if (node is not null)
        {
            var selecting = new TreeViewCancelEventArgs(node, false, action);
            Raise(tree, "OnBeforeSelect", selecting);
            if (selecting.Cancel || tree.IsDisposed) return;
        }
        SelectedNode.SetValue(tree, node);
        if (node is not null) Raise(tree, "OnAfterSelect", new TreeViewEventArgs(node, action));
    }

    private static bool TreeGetSelected(TreeView __instance, ref TreeNode? __result)
    {
        if (TerminalSession.FindFor(__instance) is null) return true;
        __result = SelectedNode.GetValue(__instance) is TreeNode node && ReferenceEquals(node.TreeView, __instance) ? node : null;
        return false;
    }
    private static bool TreeSetSelected(TreeView __instance, TreeNode? value)
    {
        if (TerminalSession.FindFor(__instance) is null) return true;
        Select(__instance, value, TreeViewAction.Unknown); return false;
    }
    private static bool TreeGetTop(TreeView __instance, ref TreeNode? __result)
    {
        if (TerminalSession.FindFor(__instance) is null) return true;
        __result = State(__instance).Top is { } node && node.TreeView == __instance ? node : __instance.Nodes.Cast<TreeNode>().FirstOrDefault(); return false;
    }
    private static bool TreeSetTop(TreeView __instance, TreeNode? value)
    {
        if (TerminalSession.FindFor(__instance) is null) return true;
        State(__instance).Top = value; return false;
    }
    private static bool NodeIsExpanded(TreeNode __instance, ref bool __result)
    {
        if (__instance.TreeView is not { } tree || TerminalSession.FindFor(tree) is null) return true;
        __result = (bool)Expanded.GetValue(__instance)!; return false;
    }
    private static bool NodeExpand(TreeNode __instance)
    {
        if (__instance.TreeView is not { } tree || TerminalSession.FindFor(tree) is null) return true;
        if (__instance.IsExpanded) return false;
        var args = new TreeViewCancelEventArgs(__instance, false, TreeViewAction.Expand);
        Raise(tree, "OnBeforeExpand", args);
        if (args.Cancel || tree.IsDisposed) return false;
        Expanded.SetValue(__instance, true);
        Raise(tree, "OnAfterExpand", new TreeViewEventArgs(__instance, TreeViewAction.Expand)); return false;
    }
    private static bool NodeCollapse(TreeNode __instance, bool ignoreChildren)
    {
        if (__instance.TreeView is not { } tree || TerminalSession.FindFor(tree) is null) return true;
        if (!__instance.IsExpanded) return false;
        var args = new TreeViewCancelEventArgs(__instance, false, TreeViewAction.Collapse);
        Raise(tree, "OnBeforeCollapse", args);
        if (args.Cancel || tree.IsDisposed) return false;
        if (!ignoreChildren) foreach (TreeNode child in __instance.Nodes) child.Collapse();
        Expanded.SetValue(__instance, false);
        for (TreeNode? parent = tree.SelectedNode?.Parent; parent is not null; parent = parent.Parent)
            if (ReferenceEquals(parent, __instance)) { Select(tree, __instance, TreeViewAction.Collapse); break; }
        Raise(tree, "OnAfterCollapse", new TreeViewEventArgs(__instance, TreeViewAction.Collapse)); return false;
    }
    private static bool ItemGetSelected(ListViewItem __instance, ref bool __result)
    {
        if (__instance.ListView is not { VirtualMode: true } list || TerminalSession.FindFor(list) is null) return true;
        __result = State(list).VirtualSelection.ContainsKey(__instance.Index);
        return false;
    }
    private static bool ItemSelecting(ListViewItem __instance, bool value, out bool __state)
    {
        __state = __instance.Selected;
        if (__instance.ListView is not { VirtualMode: true } list || TerminalSession.FindFor(list) is null) return true;
        SetVirtualSelection(list, __instance, value);
        return false;
    }
    private static void SetVirtualSelection(ListView list, ListViewItem item, bool value)
    {
        int index = item.Index;
        if (index < 0 || index >= list.VirtualListSize) return;
        var selection = State(list).VirtualSelection;
        if (selection.ContainsKey(index) == value) return;
        if (value && !list.MultiSelect)
            foreach (int other in selection.Keys.ToArray())
            {
                if (selection.TryGetValue(other, out ListViewItem? previous)) SetVirtualSelection(list, previous, false);
                if (list.IsDisposed || !list.VirtualMode) return;
            }
        if (value) selection[index] = item; else selection.Remove(index);
        RefreshSelection(list);
        Raise(list, "OnItemSelectionChanged", new ListViewItemSelectionChangedEventArgs(item, index, value));
        if (!list.IsDisposed) Raise(list, "OnVirtualItemsSelectionRangeChanged", new ListViewVirtualItemsSelectionRangeChangedEventArgs(index, index, value));
        if (!list.IsDisposed) Raise(list, "OnSelectedIndexChanged", EventArgs.Empty);
    }
    private static bool VirtualSelectionAdd(ListView.SelectedIndexCollection __instance, int itemIndex, ref int __result)
    {
        var list = (ListView)SelectionOwner.GetValue(__instance)!;
        if (!list.VirtualMode || TerminalSession.FindFor(list) is null) return true;
        ArgumentOutOfRangeException.ThrowIfNegative(itemIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(itemIndex, list.VirtualListSize);
        SetVirtualSelection(list, list.Items[itemIndex], true);
        __result = State(list).VirtualSelection.Count;
        return false;
    }
    private static bool VirtualSelectionRemove(ListView.SelectedIndexCollection __instance, int itemIndex)
    {
        var list = (ListView)SelectionOwner.GetValue(__instance)!;
        if (!list.VirtualMode || TerminalSession.FindFor(list) is null) return true;
        ArgumentOutOfRangeException.ThrowIfNegative(itemIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(itemIndex, list.VirtualListSize);
        if (State(list).VirtualSelection.TryGetValue(itemIndex, out ListViewItem? item)) SetVirtualSelection(list, item, false);
        return false;
    }
    private static bool VirtualSelectionClear(ListView.SelectedIndexCollection __instance)
    {
        var list = (ListView)SelectionOwner.GetValue(__instance)!;
        if (!list.VirtualMode || TerminalSession.FindFor(list) is null) return true;
        foreach (ListViewItem item in State(list).VirtualSelection.Values.ToArray())
        {
            SetVirtualSelection(list, item, false);
            if (list.IsDisposed) break;
        }
        return false;
    }
    private static void ItemSelected(ListViewItem __instance, bool value, bool __state)
    {
        if (__state == value || __instance.ListView is not { } list || list.VirtualMode || TerminalSession.FindFor(list) is null) return;
        if (value && !list.MultiSelect)
            for (int index = list.Items.Count - 1; index >= 0 && index < list.Items.Count; index--)
            {
                ListViewItem other = list.Items[index];
                if (other != __instance && other.Selected) other.Selected = false;
            }
        RefreshSelection(list);
        Raise(list, "OnItemSelectionChanged", new ListViewItemSelectionChangedEventArgs(__instance, __instance.Index, value));
        if (!list.IsDisposed) Raise(list, "OnSelectedIndexChanged", EventArgs.Empty);
    }
    private static void RefreshSelection(ListView __instance)
    {
        if (TerminalSession.FindFor(__instance) is null) return;
        ListState state = State(__instance);
        if (__instance.VirtualMode)
        {
            foreach (int index in state.VirtualSelection.Keys.Where(i => i >= __instance.VirtualListSize).ToArray()) state.VirtualSelection.Remove(index);
            SavedSelection.SetValue(__instance, state.VirtualSelection.Values.ToList());
        }
        else
        {
            state.VirtualSelection.Clear();
            var selected = new List<ListViewItem>();
            for (int index = 0; index < __instance.Items.Count; index++)
            {
                ListViewItem item = __instance.Items[index];
                if (item.Selected) selected.Add(item);
            }
            SavedSelection.SetValue(__instance, selected);
        }
    }
    private static bool ItemGetFocused(ListViewItem __instance, ref bool __result)
    {
        if (__instance.ListView is not { } list || TerminalSession.FindFor(list) is null) return true;
        __result = list.VirtualMode ? State(list).Focused?.Index == __instance.Index : ReferenceEquals(State(list).Focused, __instance); return false;
    }
    private static bool ItemSetFocused(ListViewItem __instance, bool value)
    {
        if (__instance.ListView is not { } list || TerminalSession.FindFor(list) is null) return true;
        if (value) State(list).Focused = __instance;
        else if (State(list).Focused == __instance || (list.VirtualMode && State(list).Focused?.Index == __instance.Index)) State(list).Focused = null;
        return false;
    }
    private static bool ListGetFocused(ListView __instance, ref ListViewItem? __result)
    {
        if (TerminalSession.FindFor(__instance) is null) return true;
        __result = State(__instance).Focused is { } item && item.ListView == __instance && item.Index >= 0 && item.Index < __instance.Items.Count ? item : null; return false;
    }
    private static bool ListSetFocused(ListView __instance, ListViewItem? value)
    {
        if (TerminalSession.FindFor(__instance) is null) return true;
        State(__instance).Focused = value; return false;
    }
    private static bool ListGetTop(ListView __instance, ref ListViewItem? __result)
    {
        if (TerminalSession.FindFor(__instance) is null) return true;
        __result = __instance.Items.Count == 0 ? null : __instance.Items[Math.Clamp(State(__instance).Top, 0, __instance.Items.Count - 1)]; return false;
    }
    private static bool ListSetTop(ListView __instance, ListViewItem? value)
    {
        if (TerminalSession.FindFor(__instance) is null) return true;
        State(__instance).Top = value?.Index ?? 0; return false;
    }
}
