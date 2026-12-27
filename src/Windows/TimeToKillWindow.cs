using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Aethermeter.Combat;
using Aethermeter.Models;
using Aethermeter.UI;

namespace Aethermeter.Windows;

/// <summary>
/// The estimated time until the target dies, as plain text in a small window of its own. With the
/// background off and the window locked it's only the figure, to lay over the game's target bar.
/// </summary>
public sealed class TimeToKillWindow
{
    private static readonly Vector2 MinSize = new(40, 16);

    private readonly Plugin plugin;
    private bool moveRequested;

    public TimeToKillWindow(Plugin plugin) => this.plugin = plugin;

    private Configuration Config => plugin.Configuration;
    private TimeToKillWindowConfig Settings => plugin.Configuration.TimeToKill;

    public void MoveTo(Vector2 position)
    {
        Settings.Position = position;
        moveRequested = true;
    }

    public void Draw()
    {
        if (!Settings.Open) return;

        // Unlocked, or with settings open, it stays up so it can be placed and styled.
        var estimate = plugin.TimeToKill.Current();
        var placing = !Settings.Locked || plugin.ConfigWindow.IsOpen;
        if (estimate?.Seconds is null && Settings.HideWhenUnknown && !placing) return;

        var flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse
                    | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoSavedSettings;
        if (Settings.Locked) flags |= ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize;
        if (Settings.Locked && Settings.ClickThrough) flags |= ImGuiWindowFlags.NoInputs;
        if (!Settings.ShowBackground) flags |= ImGuiWindowFlags.NoBackground;

        ImGui.SetNextWindowPos(Settings.Position, moveRequested ? ImGuiCond.Always : ImGuiCond.FirstUseEver);
        moveRequested = false;
        ImGui.SetNextWindowSize(Settings.Size, ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSizeConstraints(MinSize, new Vector2(800, 400));
        ImGui.SetNextWindowBgAlpha(Config.BackgroundOpacity);

        using var theme = Theme.Push();
        using var chrome = Chrome.Push(Config, MinSize);

        if (ImGui.Begin("##aethermeter-ttk", flags))
        {
            try
            {
                Track();
                DrawContents(estimate);
                DrawMenu();
            }
            catch (Exception ex)
            {
                Plugin.Log.Error(ex, "Error drawing the time-to-kill window");
            }
        }

        ImGui.End();
    }

    private void Track()
    {
        var pos = ImGui.GetWindowPos();
        var size = ImGui.GetWindowSize();
        if (Vector2.DistanceSquared(pos, Settings.Position) > 0.25f || Vector2.DistanceSquared(size, Settings.Size) > 0.25f)
        {
            Settings.Position = pos;
            Settings.Size = size;
            plugin.SaveSoon();
        }
    }

    private void DrawContents(KillEstimate? estimate)
    {
        var dl = ImGui.GetWindowDrawList();
        var min = ImGui.GetWindowPos();
        var size = ImGui.GetWindowSize();
        var max = min + size;

        if (Settings.ShowBackground)
            Chrome.Backdrop(dl, Config, min, max);
        else if (!Settings.Locked)
            dl.AddRect(min, max, Theme.U32(Config.WindowAccent, 0.5f), 3f, ImDrawFlags.None, 1f);

        var seconds = estimate?.Seconds;
        var low = Settings.HighlightLow && seconds <= Settings.LowSeconds;
        var time = seconds is { } s ? Format.Duration(Math.Ceiling(s)) : "--:--";
        var big = Settings.FontSize;
        var small = Math.Min(Math.Max(big * 0.5f, 11f), big - 1f);

        var lines = new List<(string Text, float Size, FontId Font, Vector4 Color, float Alpha)>
        {
            (time, big, Settings.Font, low ? Settings.LowColor : Settings.TextColor, 1f),
        };

        // The extra lines give way when the window is too short for them.
        var height = big;
        if (estimate is { } e)
        {
            if (Settings.ShowName && height + small <= size.Y)
            {
                // The interface font: enemy names come in the client's language.
                lines.Insert(0, (e.Name, small, FontId.Interface, Settings.TextColor, 0.8f));
                height += small;
            }

            if (Settings.ShowHp && height + small <= size.Y)
            {
                lines.Add((Format.Percent(e.HpShare) + " HP", small, Settings.Font, Settings.TextColor, 0.8f));
                height += small;
            }
        }

        const float pad = 6f;
        var y = min.Y + (size.Y - height) * 0.5f;
        foreach (var (text, fs, fontId, color, alpha) in lines)
        {
            var font = plugin.Fonts.Get(fontId);
            // The time itself is never cut short.
            var shownText = fs == big ? text : Theme.Fit(font, fs, text, size.X - pad * 2);
            var w = Theme.Measure(font, fs, shownText);
            var x = Settings.Align switch
            {
                TextAlign.Left => min.X + pad,
                TextAlign.Right => max.X - pad - w,
                _ => min.X + (size.X - w) * 0.5f,
            };
            Theme.Text2(dl, font, fs, new Vector2(x, y), Theme.U32(color, alpha), shownText, Settings.TextShadow);
            y += fs;
        }
    }

    private void DrawMenu()
    {
        if (ImGui.IsWindowHovered() && ImGui.IsMouseReleased(ImGuiMouseButton.Right)) ImGui.OpenPopup("##ttk-menu");
        using var popup = ImRaii.Popup("##ttk-menu");
        if (!popup) return;

        foreach (var source in Enum.GetValues<KillSource>())
            if (ImGui.MenuItem(SourceLabel(source), string.Empty, Settings.Source == source))
                Set(() => Settings.Source = source);

        ImGui.Separator();
        Toggle("Enemy name", Settings.ShowName, v => Settings.ShowName = v);
        Toggle("HP left", Settings.ShowHp, v => Settings.ShowHp = v);
        Toggle("Background", Settings.ShowBackground, v => Settings.ShowBackground = v);

        ImGui.Separator();
        Toggle("Lock window", Settings.Locked, v => Settings.Locked = v);
        Toggle("Click-through when locked", Settings.ClickThrough, v => Settings.ClickThrough = v);
        if (ImGui.MenuItem("Settings")) plugin.ConfigWindow.IsOpen = true;
        if (ImGui.MenuItem("Close")) Set(() => Settings.Open = false);
    }

    public static string SourceLabel(KillSource source) => source switch
    {
        KillSource.Focus => "Focus target",
        KillSource.Boss => "Biggest enemy in combat",
        _ => "Current target",
    };

    private void Toggle(string label, bool value, Action<bool> set)
    {
        if (ImGui.MenuItem(label, string.Empty, ref value)) Set(() => set(value));
    }

    private void Set(Action change)
    {
        change();
        plugin.SaveSoon();
    }
}
