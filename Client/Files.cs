using AwAUI.Platform;
using AwAUI.UI;
using System.Text.Json;
using I = AwAUI.Icons.Lucide.LucideIcons;

namespace OpenTodo;

public sealed partial class MainPage
{
    async Task<Enclosure?> Pick(int max)
    {
        var result = await Platform.Files.PickFilesAsync(new FilePickerOptions { Title = L("添加附件", "Attach file") });
        if (!result.IsOk) return null;
        var file = result.Value!.FirstOrDefault();
        if (file == null) return null;
        await using var stream = await file.OpenReadAsync();
        var buffer = new byte[max + 1];
        int bytes = await stream.ReadAtLeastAsync(buffer, buffer.Length, false);
        if (bytes > max) throw new InvalidDataException(L("文件过大，上限 ", "File too large, limit ") + max / 1024 + " KB");
        return new(Clock.Id(), file.Name, buffer[..bytes]);
    }
    async Task Download(Enclosure file)
    {
        var target = await Platform.Files.PickSaveFileAsync(new FilePickerOptions
        {
            SuggestedFileName = Path.GetFileName(file.Name.Replace('\\', '/')),
            Title = L("保存附件", "Save file")
        });
        if (!target.IsOk) return;
        await using var output = await target.Value!.OpenWriteAsync();
        if (output.CanSeek) output.SetLength(0);
        await output.WriteAsync(file.Content);
        message = L("已保存", "Saved");
    }
    async Task Attach(string bookId, string todoId)
    {
        var file = await Pick(512 * 1024);
        if (file == null) return;
        var (b, t) = All.Single(x => x.b.Id == bookId && x.t.Id == todoId);
        var data = b.Put(t.Edit() with { Files = [.. t.Files ?? [], file] });
        if (JsonSerializer.SerializeToUtf8Bytes(data, Json.Default.Book).Length > 1_500_000)
            throw new InvalidDataException(L("清单超过同步上限 1.5 MB", "List exceeds 1.5 MB sync limit"));
        Store(data);
    }
    Node FileRow(Enclosure file, Action? remove = null)
    {
        var row = D("row g6", Tap("row grow g6", () => Run(() => Download(file)), Ic(I.Download, "blue", 15), T(file.Name, "body grow")));
        if (remove != null) row.Children.Add(Tool(I.X, remove));
        return Key(row, file.Id);
    }
    Node TrashPage()
    {
        var box = D("col scroll grow g12", D("row g8", Tool(I.ArrowLeft, () => Go("settings")), T(L("最近删除", "Recently deleted"), "pageTitle")));
        int count = 0;
        foreach (var x in space.Books)
        {
            var b = x.Data;
            if (b.Deleted)
            {
                box.Children.Add(Key(D("row task", T(Name(b), "body grow"), B(L("恢复清单", "Restore list"), () => Store(b with { Deleted = false, Changed = Clock.Next(b.Changed) }))), b.Id)); count++;
                continue;
            }
            foreach (var t in b.Items.Where(t => t.Deleted && !t.Moved))
            {
                if (count++ >= limit) continue;
                box.Children.Add(Key(D("row task g8", T(t.Title, "body grow"), T(Name(b), "tiny"), B(L("恢复", "Restore"), () => Store(b.Put(t.Edit() with { Deleted = false })))), b.Id + t.Id));
            }
        }
        if (count == 0) box.Children.Add(T(L("没有已删除的内容", "Nothing to restore"), "small"));
        if (count > limit) box.Children.Add(B(L("更多", "More"), () => limit += 60));
        return box;
    }
}
