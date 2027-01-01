
using AwAUI;
using AwAUI.Desktop;
using AwAUI.Platform;
using AwAUI.UI;
using OpenTodo;

return AwAppBuilder.Create()
#if DEBUG
    .UseDevToolsPanel()
#endif
    .Run<TodoApp>(args);

sealed class TodoApp : Application
{
    protected override Node CreateMainView() => new MainPage();
    protected override void ConfigureMainWindow(WindowOptions options)
    {
        options.Decorations = WindowDecorations.ExtendClientArea;
        options.CornerPreference = WindowCornerPreference.Round;
        options.Title = "OpenTODO"; options.MinWidth = 940; options.MinHeight = 620;
        options.Size = new Size(1230, 800);

    }
}

