using AwAUI.UI;
using I = AwAUI.Icons.Lucide.LucideIcons;
namespace OpenTodo;

public sealed partial class MainPage
{
    bool dismissing;
    (int Lists, int Tasks)? importResult;
    readonly Ref<Element> badge = new(), tick = new(), halo = new(), dialog = new();
    readonly Ref<Element>[] sparks = Enumerable.Range(0, 12).Select(_ => new Ref<Element>()).ToArray();

    void Imported(int lists, int tasks)
    {
        importResult = (lists, tasks);
        Invalidate();
        if (!MotionEnabled) return;
        Reveal(dialog, 0, 24, .08f);
        Root!.RequestAfterLayout(() =>
        {
            if (!IsMounted || badge.Current is not { } disc || tick.Current is not { } check || halo.Current is not { } ring) return;
            var dots = sparks.Select(x => x.Current).ToArray();
            Tween(1080, p =>
            {
                float a = Smooth((p - .08f) / .32f);
                float b = Smooth((p - .2f) / .27f);
                float size = .5f + .5f * a + .13f * MathF.Sin(a * MathF.PI);
                float pop = .35f + .65f * b + .22f * MathF.Sin(b * MathF.PI);
                disc.SetVisualOverride(new VisualProps { ScaleX = size, ScaleY = size, Opacity = a });
                check.SetVisualOverride(new VisualProps { ScaleX = pop, ScaleY = pop, Opacity = b, RotationRad = -.45f * (1 - b) });
                float wave = Ease(Math.Clamp((p - .26f) / .67f, 0, 1));
                ring.SetVisualOverride(new VisualProps { ScaleX = .65f + wave, ScaleY = .65f + wave, Opacity = 1 - wave });
                for (int i = 0; i < dots.Length; i++)
                {
                    float phase = Math.Clamp((p - .25f - .025f * (i % 3)) / .66f, 0, 1);
                    float angle = i * MathF.Tau / dots.Length + .25f * phase;
                    float radius = 28 + (i % 2 == 0 ? 52 : 32) * Ease(phase);
                    dots[i]?.SetVisualOverride(new VisualProps
                    {
                        TranslateX = MathF.Cos(angle) * radius,
                        TranslateY = MathF.Sin(angle) * radius + 10 * phase * phase,
                        RotationRad = angle + phase * 4,
                        Opacity = Smooth(phase * 7) * (1 - Smooth((phase - .43f) / .57f))
                    });
                }
            });
        });
    }

    Node ImportDialog(int lists, int tasks)
    {
        void Dismiss()
        {
            if (!MotionEnabled || dialog.Current is not { } box) { importResult = null; return; }
            if (dismissing) return;
            dismissing = true;
            Tween(150, p =>
            {
                float t = Smooth(p);
                box.SetVisualOverride(new VisualProps { TranslateY = 12 * t, Opacity = 1 - t, ScaleX = 1 - .04f * t, ScaleY = 1 - .04f * t });
            }, () => { importResult = null; dismissing = false; Invalidate(); });
        }
        var scene = D("celebration", Track(D(MotionEnabled ? "halo live" : "halo"), halo),
            Track(D("successDisc", Track(D("check", Ic(I.Check, "white", 42)), tick)), badge));
        for (int i = 0; i < sparks.Length; i++)
            scene.Children.Add(Key(Track(D("spark spark" + (i % 3) + (MotionEnabled ? " live" : "")), sparks[i]), "spark" + i));
        var box = Track(D("col result g12", scene,
            T(L("待办导入成功", "Import complete"), "pageTitle"),
            T(L($"已处理 {lists} 个清单，共 {tasks} 项任务", $"{lists} lists · {tasks} tasks processed"), "small"),
            B(L("查看全部任务", "View all tasks"), Dismiss, true)), dialog);
        return D("overlay", Tap("shade", Dismiss), box);
    }
}


