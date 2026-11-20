using System.Reflection;
using HarmonyLib;
using TextForms.Presenters;

namespace TextForms.Interop;

internal static class ContextMenuHooks
{
    internal static void Install(Harmony harmony)
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        foreach (MethodInfo show in typeof(ToolStripDropDown).GetMethods(all).Where(m => m.Name == "Show" && m.DeclaringType == typeof(ToolStripDropDown)))
            harmony.Patch(show, prefix: new HarmonyMethod(typeof(ContextMenuHooks), nameof(Show)));
        foreach (MethodInfo close in typeof(ToolStripDropDown).GetMethods(all).Where(m => m.Name == "Close" && m.DeclaringType == typeof(ToolStripDropDown)))
            harmony.Patch(close, prefix: new HarmonyMethod(typeof(ContextMenuHooks), nameof(Close)));
        harmony.Patch(typeof(ContextMenuStrip).GetProperty(nameof(ContextMenuStrip.SourceControl))!.GetMethod!, prefix: new HarmonyMethod(typeof(ContextMenuHooks), nameof(GetSource)));
        harmony.Patch(typeof(ToolStripDropDown).GetMethod("SetVisibleCore", all)!, prefix: new HarmonyMethod(typeof(ContextMenuHooks), nameof(SetVisible)));
    }
    private static bool Show(ToolStripDropDown __instance, object[] __args)
    {
        if (__instance is not ContextMenuStrip menu || TerminalSession.Current is not { } session) return true;
        Control? source = __args.OfType<Control>().FirstOrDefault();
        Point point = __args.OfType<Point>().FirstOrDefault();
        int[] numbers = __args.OfType<int>().ToArray();
        if (numbers.Length >= 2) point = new Point(numbers[0], numbers[1]);
        Point anchor = source is not null ? session.ToScreenCells(source, point)
            : __args.Length == 0 && session.FocusedControl is { } focused ? session.ToScreenCells(focused, Point.Empty)
            : session.ToScreenCells(point);
        ContextMenuPresenter.Show(menu, source, new Rectangle(anchor, Size.Empty));
        return false;
    }
    private static bool Close(ToolStripDropDown __instance, object[] __args)
    {
        if (__instance is not ContextMenuStrip menu || TerminalSession.Current is null) return true;
        ContextMenuPresenter.Close(menu, __args.OfType<ToolStripDropDownCloseReason>().FirstOrDefault(ToolStripDropDownCloseReason.CloseCalled));
        return false;
    }
    private static bool GetSource(ToolStripDropDown __instance, ref Control? __result)
    {
        if (__instance is not ContextMenuStrip menu || TerminalSession.Current is null) return true;
        __result = ContextMenuPresenter.Source(menu); return false;
    }
    private static bool SetVisible(ToolStripDropDown __instance, bool __0)
    {
        if (__instance is not ContextMenuStrip menu || TerminalSession.Current is not { } session) return true;
        if (!__0) ContextMenuPresenter.Close(menu, ToolStripDropDownCloseReason.CloseCalled);
        else
        {
            Control? source = ContextMenuPresenter.Source(menu) ?? session.FocusedControl;
            Point anchor = source is null ? Point.Empty : session.ToScreenCells(source, Point.Empty);
            ContextMenuPresenter.Show(menu, source, new Rectangle(anchor, Size.Empty));
        }
        return false;
    }
}
