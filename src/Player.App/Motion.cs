using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace Player.App;

/// <summary>Entrance animations for views that appear by toggling IsVisible (panels, sheets, toasts).
/// Style transitions cannot do this: a hidden control has nothing to transition from. Usage:
/// <c>app:Motion.Enter="Right"</c> on the element whose IsVisible flips.
/// Honours Windows' "Animation effects" setting (Settings → Accessibility → Visual effects).</summary>
public static class Motion
{
    public static readonly AttachedProperty<string?> EnterProperty =
        AvaloniaProperty.RegisterAttached<Visual, string?>("Enter", typeof(Motion));

    public static string? GetEnter(Visual v) => v.GetValue(EnterProperty);
    public static void SetEnter(Visual v, string? value) => v.SetValue(EnterProperty, value);

    static readonly ConditionalWeakTable<Visual, CancellationTokenSource> Running = new();
    static readonly Easing Ease = new CubicEaseOut();

    /// <summary>False when the user turned animations off in Windows. Read once: the setting rarely changes mid-session.</summary>
    public static bool Enabled { get; set; } = ReadSystemSetting();

    static Motion()
    {
        Visual.IsVisibleProperty.Changed.AddClassHandler<Visual>((v, e) =>
        {
            if (e.NewValue is true && GetEnter(v) is { } kind) Play(v, kind);
        });
    }

    /// <summary>Plays the named entrance on <paramref name="v"/>: Fade, Right (slides in from the right), Up, Down, Scale.</summary>
    public static async void Play(Visual v, string kind)
    {
        if (!Enabled || !v.IsAttachedToVisualTree()) return;
        if (Running.TryGetValue(v, out var previous)) previous.Cancel();
        var cts = new CancellationTokenSource();
        Running.AddOrUpdate(v, cts);

        var start = new KeyFrame { Cue = new Cue(0), Setters = { new Setter(Visual.OpacityProperty, 0d) } };
        var end = new KeyFrame { Cue = new Cue(1), Setters = { new Setter(Visual.OpacityProperty, 1d) } };
        int ms;

        switch (kind)
        {
            case "Right":
                start.Setters.Add(new Setter(TranslateTransform.XProperty, 28d));
                end.Setters.Add(new Setter(TranslateTransform.XProperty, 0d));
                ms = 240;
                break;
            case "Up":
                start.Setters.Add(new Setter(TranslateTransform.YProperty, 10d));
                end.Setters.Add(new Setter(TranslateTransform.YProperty, 0d));
                ms = 200;
                break;
            case "Down":
                start.Setters.Add(new Setter(TranslateTransform.YProperty, -10d));
                end.Setters.Add(new Setter(TranslateTransform.YProperty, 0d));
                ms = 200;
                break;
            case "Scale":
                start.Setters.Add(new Setter(ScaleTransform.ScaleXProperty, 0.97d));
                start.Setters.Add(new Setter(ScaleTransform.ScaleYProperty, 0.97d));
                end.Setters.Add(new Setter(ScaleTransform.ScaleXProperty, 1d));
                end.Setters.Add(new Setter(ScaleTransform.ScaleYProperty, 1d));
                ms = 220;
                break;
            default:
                ms = 160;
                break;
        }

        var animation = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(ms),
            Easing = Ease,
            Children = { start, end },
        };
        try { await animation.RunAsync(v, cts.Token); }
        catch (OperationCanceledException) { }
    }

    static bool ReadSystemSetting()
    {
        if (!OperatingSystem.IsWindows()) return true;
        try
        {
            const uint SPI_GETCLIENTAREAANIMATION = 0x1042;
            return !SystemParametersInfo(SPI_GETCLIENTAREAANIMATION, 0, out var on, 0) || on;
        }
        catch { return true; }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SystemParametersInfo(uint action, uint param, [MarshalAs(UnmanagedType.Bool)] out bool value, uint winIni);
}
