using AwAUI.UI;
using AwAUI.Platform;
using AwAUI.Svg;
using I = AwAUI.Icons.Lucide.LucideIcons;

namespace OpenTodo;

public sealed partial class MainPage
{
    bool collapsed;
    void WindowChanged(Window _) => Invalidate();

    // Adapted from AwA.FluentUI/Window/FluentTitleBar.cs for AwAUI 0.4 native hit testing.
    Node Chrome()
    {
        Div Caption(string region, SvgDocument icon, string label, Action invoke)
        {
            var button = Tap("caption " + region, invoke, Ic(icon, "white", 15));
            button.AriaLabel = label;
            button.Attributes["data-window-region"] = region;
            return button;
        }
        Div ClientTool(SvgDocument icon, Action click, string label) { var tool = Tool(icon, click, "white"); tool.AriaLabel = label; tool.Attributes["data-window-region"] = "client"; return tool; }
        var title = D("row titlebar mailBlue");
        title.Attributes["data-window-region"] = "caption";
        if (OperatingSystem.IsMacOS()) title.Children.Add(D("traffic"));
        title.Children.Add(D("row appName g10", ClientTool(I.Menu, MailMode ? ToggleFolders : SwitchRail, L("切换侧栏", "Toggle sidebar")),
            D("logo", Ic(MailMode ? I.Mail : I.CircleCheck, "white", 18)), T(MailMode ? L("邮件", "Mail") : "OpenTODO", "wordmark white")));
        title.Children.Add(Gap());
        var search = D("row finder g8", Ic(I.Search, "muted", 16),
            new Input
            {
                Class = "plain grow",
                Value = Reading ? currentMail!.Search : query,
                Placeholder = MailMode ? L("搜索本页邮件", "Search this page") : L("搜索任务、备注和标签", "Search tasks, notes and tags"),
                OnInput = e => Change(() => { if (MailMode) { if (Reading) currentMail!.Search = e.Value; return; } query = e.Value; limit = 60; panel = selected = menu = ""; })
            });
        if (Reading && currentMail!.Search != "") search.Children.Add(Tool(I.X, () => currentMail.Search = ""));
        if (query != "") search.Children.Add(Tool(I.X, () => query = ""));
        search.Attributes["data-window-region"] = "client";
        if (!MailMode || Reading) title.Children.Add(search);
        title.Children.Add(Gap());
        title.Children.Add(ClientTool(I.Settings, () => Go("settings"), L("设置", "Settings")));
        title.Children.Add(D("space"));
        if (!OperatingSystem.IsMacOS())
        {
            bool max = HostWindow?.WindowState == WindowState.Maximized;
            title.Children.Add(Caption("minimize", I.Minus, L("最小化", "Minimize"), () => HostWindow?.Minimize()));
            title.Children.Add(Caption("maximize", max ? I.Copy : I.Square, max ? L("还原", "Restore") : L("最大化", "Maximize"), () => HostWindow?.ToggleMaximize()));
            title.Children.Add(Caption("close", I.X, L("关闭", "Close"), () => HostWindow?.Close()));
        }
        return title;
    }
}




