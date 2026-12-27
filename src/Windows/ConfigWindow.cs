using System;
using System.Diagnostics;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Aethermeter.Combat;
using Aethermeter.Models;
using Aethermeter.Services;
using Aethermeter.UI;

namespace Aethermeter.Windows;

public sealed class ConfigWindow : Window
{
    private readonly Plugin plugin;
    private int tab;

    public ConfigWindow(Plugin plugin) : base("Aethermeter Settings")
    {
        this.plugin = plugin;
        Size = new Vector2(560, 600);
        SizeMin = new Vector2(440, 360);
    }

    private Configuration Config => plugin.Configuration;

    protected override string Title() => "Aethermeter";

    protected override void DrawContents()
    {
        Masthead();
        Theme.Tabs("##cfg", ref tab,
            (FontAwesomeIcon.Cog, "General"),
            (FontAwesomeIcon.PaintBrush, "Look"),
            (FontAwesomeIcon.UserSecret, "Streamer"),
            (FontAwesomeIcon.WindowRestore, "Windows"),
            (FontAwesomeIcon.FileAlt, "Logs"),
            (FontAwesomeIcon.InfoCircle, "About"));

        using var body = ImRaii.Child("##cfg-body", Vector2.Zero);
        using var width = ImRaii.ItemWidth(Math.Min(ImGui.GetContentRegionAvail().X * 0.5f, 240));
        var changed = tab switch
        {
            0 => General(),
            1 => Look(),
            2 => Streamer(),
            3 => WindowsTab(),
            4 => Logs(),
            _ => About(),
        };

        if (changed)
        {
            plugin.Names.Invalidate();
            plugin.SaveSoon();
        }
    }

    private void Masthead()
    {
        var dl = ImGui.GetWindowDrawList();
        var p = ImGui.GetCursorScreenPos();
        Theme.Logo(dl, p, 30);
        var font = plugin.Fonts.Get(FontId.BarlowCondensed);
        dl.AddText(font, 24f, p + new Vector2(40, 0), Theme.U32(Theme.Text), "AETHERMETER");
        dl.AddText(ImGui.GetFont(), ImGui.GetFontSize() * 0.9f, p + new Vector2(41, 23), Theme.U32(Theme.TextMuted), $"v{Plugin.Version}  ·  damage & healing meter");

        var status = plugin.Hooks.IsActive ? "Recording" : "Hooks offline";
        var tint = plugin.Hooks.IsActive ? Theme.Aether : Theme.Ember;
        var sw = ImGui.CalcTextSize(status).X;
        var right = p.X + ImGui.GetContentRegionAvail().X;
        dl.AddCircleFilled(new Vector2(right - sw - 12, p.Y + 10), 3.5f, Theme.U32(tint));
        dl.AddText(new Vector2(right - sw, p.Y + 2), Theme.U32(tint), status);
        if (!plugin.Hooks.IsActive && plugin.Hooks.FailureReason is { } reason)
        {
            ImGui.SetCursorScreenPos(new Vector2(right - sw - 16, p.Y));
            ImGui.InvisibleButton("##status", new Vector2(sw + 16, 18));
            if (ImGui.IsItemHovered()) Theme.Tooltip(reason);
        }

        ImGui.SetCursorScreenPos(p + new Vector2(0, 44));
    }

    // ------------------------------------------------------------------

    private bool General()
    {
        var changed = false;

        Theme.Section("Tracking");
        changed |= Enum("Track", Config.TrackScope, v => Config.TrackScope = v,
            v => v == TrackScope.Party ? "Party (with pets and NPC allies)" : "Every player nearby");
        Theme.Help("\"Every player nearby\" is what you want in alliance raids, field operations and hunts. In PvP it means your whole side (in Frontline, your Grand Company); opponents are never counted.");

        var idle = Config.IdleTimeoutSeconds;
        if (ImGui.SliderFloat("End a pull after", ref idle, 5f, 60f, "%.0f s without hits"))
        {
            Config.IdleTimeoutSeconds = idle;
            changed = true;
        }

        Theme.Help("Pulls normally end when the party leaves combat; this is a safety net for fights that keep you flagged in combat.");

        var keep = Config.SegmentsToKeep;
        if (ImGui.SliderInt("Pulls to keep", ref keep, 1, 100))
        {
            Config.SegmentsToKeep = keep;
            changed = true;
        }

        changed |= Check("Save every pull to a file", Config.AutoSaveEncounters, v => Config.AutoSaveEncounters = v);
        ImGui.SameLine();
        if (ImGui.SmallButton("Open folder"))
        {
            System.IO.Directory.CreateDirectory(plugin.Exporter.Folder);
            Process.Start(new ProcessStartInfo { FileName = plugin.Exporter.Folder, UseShellExecute = true });
        }

        Theme.Section("Visibility");
        changed |= Check("Hide out of combat", Config.HideOutOfCombat, v => Config.HideOutOfCombat = v);
        if (Config.HideOutOfCombat)
        {
            using var indent = ImRaii.PushIndent();
            var linger = Config.LingerSeconds;
            if (ImGui.SliderFloat("Keep showing for", ref linger, 0f, 120f, "%.0f s after a pull"))
            {
                Config.LingerSeconds = linger;
                changed = true;
            }
        }

        changed |= Check("Only show in duties", Config.HideOutsideDuty, v => Config.HideOutsideDuty = v);
        changed |= Check("Hide during cutscenes", Config.HideInCutscenes, v => Config.HideInCutscenes = v);
        changed |= Check("Hide in group pose", Config.HideInGPose, v => Config.HideInGPose = v);
        changed |= Check("Hide when the game UI is hidden", Config.HideWithGameUi, v => Config.HideWithGameUi = v);

        return changed;
    }

    private bool Look()
    {
        var changed = false;

        Theme.Section("Window");
        changed |= Presets();
        changed |= Color("Background colour", Config.BackgroundColor, v => Config.BackgroundColor = v);
        changed |= Enum("Background style", Config.BackgroundStyle, v => Config.BackgroundStyle = v, v => v switch
        {
            BackgroundStyle.Solid => "Solid",
            BackgroundStyle.Gradient => "Gradient (light from the top)",
            BackgroundStyle.Glass => "Glass (diagonal sheen)",
            _ => "Glow (accent under the header)",
        });
        changed |= Slider("Background opacity", Config.BackgroundOpacity, 0f, 1f, "%.2f", v => Config.BackgroundOpacity = v);
        changed |= Slider("Window rounding", Config.WindowRounding, 0f, 16f, "%.0f px", v => Config.WindowRounding = v);
        changed |= Check("Border", Config.ShowBorder, v => Config.ShowBorder = v);
        if (Config.ShowBorder)
        {
            using var indent = ImRaii.PushIndent();
            changed |= Color("Border colour", Config.BorderColor, v => Config.BorderColor = v);
            changed |= Slider("Border thickness", Config.BorderThickness, 1f, 4f, "%.0f px", v => Config.BorderThickness = v);
        }

        changed |= Color("Header colour", Config.HeaderColor, v => Config.HeaderColor = v);
        changed |= Slider("Header opacity", Config.HeaderOpacity, 0f, 1f, "%.2f", v => Config.HeaderOpacity = v);
        changed |= Check("Logo in the header", Config.ShowHeaderLogo, v => Config.ShowHeaderLogo = v);
        changed |= Check("Accent line under the header", Config.ShowHeaderLine, v => Config.ShowHeaderLine = v);
        changed |= Color("Accent colour", Config.WindowAccent, v => Config.WindowAccent = v);
        Theme.Help("The header line, the live timer, the group total, your own bar's outline and the logo.");
        changed |= Color("Text colour", Config.TextColor, v => Config.TextColor = v);
        changed |= Check("Watermark (Aethermeter by GitHixy)", Config.ShowWatermark, v => Config.ShowWatermark = v);
        if (Config.ShowWatermark)
        {
            using var indent = ImRaii.PushIndent();
            changed |= Slider("Watermark opacity", Config.WatermarkOpacity, 0.02f, 0.3f, "%.2f", v => Config.WatermarkOpacity = v);
        }

        Theme.Section("Bars");
        changed |= Enum("Style", Config.BarStyle, v => Config.BarStyle = v);
        changed |= Enum("Colour by", Config.BarColorMode, v => Config.BarColorMode = v);
        if (Config.BarColorMode == BarColorMode.Accent)
        {
            var color = Config.AccentColor;
            if (ImGui.ColorEdit4("Bar colour", ref color, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.AlphaBar))
            {
                Config.AccentColor = color;
                changed = true;
            }
        }

        changed |= Slider("Height", Config.BarHeight, 14f, 44f, "%.0f px", v => Config.BarHeight = v);
        changed |= Slider("Spacing", Config.BarSpacing, 0f, 10f, "%.0f px", v => Config.BarSpacing = v);
        changed |= Slider("Bar rounding", Config.Rounding, 0f, 10f, "%.0f px", v => Config.Rounding = v);
        changed |= Slider("Bar opacity", Config.BarOpacity, 0.2f, 1f, "%.2f", v => Config.BarOpacity = v);

        Theme.Section("Content");
        changed |= Check("Job icons", Config.ShowJobIcons, v => Config.ShowJobIcons = v);
        changed |= Check("Rank numbers", Config.ShowRank, v => Config.ShowRank = v);
        changed |= Check("Second figure (total next to DPS, DPS next to total)", Config.ShowSecondary, v => Config.ShowSecondary = v);
        changed |= Check("Share of the group", Config.ShowPercent, v => Config.ShowPercent = v);
        changed |= Check("Outline your own bar", Config.HighlightSelf, v => Config.HighlightSelf = v);
        changed |= Check("Group total footer", Config.ShowFooter, v => Config.ShowFooter = v);
        changed |= Enum("Number format", Config.NumberFormat, v => Config.NumberFormat = v,
            v => v == NumberFormat.Short ? "Short (12.3k, 1.45M)" : "Full (12,345)");

        Theme.Section("Text");
        // Labels double as ImGui IDs: each must be unique in the tab, or its combo opens another's popup.
        changed |= Font("Name font", Config.NameFont, v => Config.NameFont = v);
        changed |= Slider("Name size", Config.NameFontSize, 10f, 28f, "%.0f px", v => Config.NameFontSize = v);
        changed |= Font("Number font", Config.NumberFont, v => Config.NumberFont = v);
        changed |= Slider("Number size", Config.NumberFontSize, 10f, 30f, "%.0f px", v => Config.NumberFontSize = v);
        changed |= Font("Header font", Config.HeaderFont, v => Config.HeaderFont = v);
        changed |= Slider("Header size", Config.HeaderFontSize, 11f, 26f, "%.0f px", v => Config.HeaderFontSize = v);
        changed |= Check("Text shadow", Config.TextShadow, v => Config.TextShadow = v);
        if (FontService.IsLatinOnly(Config.NameFont))
            ImGui.TextColored(Theme.Gold, "This name font can't draw Japanese, Chinese or Korean names.");

        Theme.Section("Motion");
        changed |= Enum("Reduce motion", Config.ReducedMotion, v => Config.ReducedMotion = v,
            v => v switch { ReducedMotionMode.System => "Follow Dalamud", ReducedMotionMode.On => "Always", _ => "Never" });

        return changed;
    }

    private bool Streamer()
    {
        var changed = false;

        Theme.Section("Player names");
        ImGui.TextWrapped("Hides other players' names everywhere Aethermeter shows them: bars, tooltips, breakdowns, death recaps, copied summaries and saved files.");
        ImGui.Dummy(new Vector2(0, 4));

        changed |= Enum("Show players as", Config.NameMode, v => Config.NameMode = v, v => v switch
        {
            NameMode.Full => "Their name",
            NameMode.Initials => "Initials (W. O.)",
            NameMode.Job => "Job (Dragoon 2)",
            _ => "Job abbreviation (DRG 2)",
        });

        changed |= Check("Show \"You\" for yourself", Config.ShowYou, v => Config.ShowYou = v);
        if (Config.NameMode != NameMode.Full && !Config.ShowYou)
            changed |= Check("Keep my own name", Config.KeepOwnName, v => Config.KeepOwnName = v);

        Theme.Section("Preview");
        var sample = "Warrior Of-Light";
        var preview = Config.NameMode switch
        {
            NameMode.Initials => Names.Initials(sample),
            NameMode.Job => "Paladin",
            NameMode.JobShort => "PLD",
            _ => sample,
        };
        ImGui.TextColored(Theme.TextMuted, $"{sample}  →  {preview}");

        return changed;
    }

    private bool WindowsTab()
    {
        var changed = false;
        Theme.Section("Meter windows");

        for (var i = 0; i < plugin.Meters.Count; i++)
        {
            var w = plugin.Meters[i].Settings;
            using var id = ImRaii.PushId(i);

            var open = w.Open;
            if (ImGui.Checkbox("##open", ref open))
            {
                w.Open = open;
                changed = true;
            }

            ImGui.SameLine();
            ImGui.SetNextItemWidth(150);
            changed |= Enum("##mode", w.Mode, v => w.Mode = v, MeterModes.Label);
            ImGui.SameLine();
            var locked = w.Locked;
            if (ImGui.Checkbox("Locked", ref locked))
            {
                w.Locked = locked;
                changed = true;
            }

            ImGui.SameLine();
            var through = w.ClickThrough;
            if (ImGui.Checkbox("Click-through", ref through))
            {
                w.ClickThrough = through;
                changed = true;
            }

            ImGui.SameLine();
            if (plugin.Meters.Count > 1 && Theme.IconButton("##del", FontAwesomeIcon.Times, "Remove this window", Theme.Ember))
            {
                plugin.CloseWindow(plugin.Meters[i]);
                return true;
            }
        }

        ImGui.Dummy(new Vector2(0, 4));
        if (ImGui.Button("Add a window")) plugin.AddWindow(MeterMode.Hps);
        ImGui.SameLine();
        if (ImGui.Button("Reset positions"))
        {
            for (var i = 0; i < plugin.Meters.Count; i++)
                plugin.Meters[i].MoveTo(new Vector2(60 + 30 * i, 320 + 30 * i));
            changed = true;
        }

        ImGui.Dummy(new Vector2(0, 6));
        ImGui.TextColored(Theme.TextFaint, "Click-through only applies to locked windows. Unlock them here, or with /meter unlock.");

        Theme.Section("Party cooldowns");
        var cd = Config.Cooldowns;
        ImGui.TextWrapped("Who has their raid buffs, party mitigation, healing cooldowns and invulnerabilities ready, as a grid or as a timeline of the pull. Also /meter cd.");
        ImGui.Dummy(new Vector2(0, 2));
        changed |= Check("Show the cooldown window", cd.Open, v => cd.Open = v);
        changed |= Enum("View", cd.View, v => cd.View = v, v => v == CooldownView.Grid ? "Grid (ready or counting down)" : "Timeline (the pull, use by use)");
        changed |= Slider("Icon size", cd.IconSize, 16f, 40f, "%.0f px", v => cd.IconSize = v);
        changed |= Check("Names next to the job icon", cd.ShowNames, v => cd.ShowNames = v);
        changed |= Check("Raid buffs", cd.ShowRaidBuffs, v => cd.ShowRaidBuffs = v);
        ImGui.SameLine(180);
        changed |= Check("Party mitigation", cd.ShowMitigation, v => cd.ShowMitigation = v);
        changed |= Check("Healing cooldowns", cd.ShowHealing, v => cd.ShowHealing = v);
        ImGui.SameLine(180);
        changed |= Check("Tank invulnerabilities", cd.ShowInvulns, v => cd.ShowInvulns = v);
        changed |= Check("Utility (Swiftcast, Rescue)", cd.ShowUtility, v => cd.ShowUtility = v);
        changed |= Check("Lock##cd", cd.Locked, v => cd.Locked = v);
        ImGui.SameLine(180);
        changed |= Check("Click-through##cd", cd.ClickThrough, v => cd.ClickThrough = v);
        if (ImGui.Button("Reset position##cd"))
        {
            plugin.CooldownWindow.MoveTo(new CooldownWindowConfig().Position);
            changed = true;
        }

        ImGui.TextColored(Theme.TextFaint, "Recasts are the max-level ones. Others' cooldowns are only known once they've used them.");

        Theme.Section("Time to kill");
        var ttk = Config.TimeToKill;
        ImGui.TextWrapped("Roughly how long until the enemy dies, from how fast its HP is falling. It sits in the meter's footer, next to the group total; /meter test previews it.");
        ImGui.Dummy(new Vector2(0, 2));
        changed |= Check("Show in the meter's footer##ttk", ttk.ShowInFooter, v => ttk.ShowInFooter = v);
        if (ttk.ShowInFooter && !Config.ShowFooter)
            ImGui.TextColored(Theme.Gold, "The footer is off: turn on \"Group total footer\" in Look.");
        changed |= Enum("Enemy##ttk", ttk.Source, v => ttk.Source = v, TimeToKillWindow.SourceLabel);
        Theme.Help("With \"Current target\", targeting an ally keeps the last enemy you had.");
        changed |= Slider("Average over##ttk", ttk.PaceSeconds, 30f, 300f, "the last %.0f s", v => ttk.PaceSeconds = v);
        Theme.Help("120 s covers a full burst cycle, so bursts don't swing the figure. Shorter reacts faster but jumps more. Downtime is left out.");
        changed |= Check("Another colour near the end##ttk", ttk.HighlightLow, v => ttk.HighlightLow = v);
        if (ttk.HighlightLow)
        {
            using var indent = ImRaii.PushIndent();
            changed |= Color("Colour near the end##ttk", ttk.LowColor, v => ttk.LowColor = v);
            changed |= Slider("From##ttk", ttk.LowSeconds, 3f, 60f, "%.0f s left", v => ttk.LowSeconds = v);
        }

        changed |= Check("Also in a window of its own##ttk", ttk.Open, v => ttk.Open = v);
        Theme.Help("Also /meter ttk. Turn its background off, lock it, and lay it over the game's target bar.");
        if (ttk.Open) changed |= TimeToKillWindowOptions(ttk);

        Theme.Section("PvP stats");
        var pvp = Config.Pvp;
        ImGui.TextWrapped("Kills, deaths and assists for your side of the match, with damage to players, healing, damage taken, the team's score and a kill feed. Also /meter pvp, and /meter test pvp to preview it.");
        ImGui.Dummy(new Vector2(0, 2));
        changed |= Check("Show the PvP window", pvp.Open, v => pvp.Open = v);
        changed |= Check("Only in PvP areas", pvp.OnlyInPvp, v => pvp.OnlyInPvp = v);
        ImGui.SameLine(180);
        changed |= Check("Kill feed", pvp.ShowFeed, v => pvp.ShowFeed = v);
        changed |= Check("Lock##pvp", pvp.Locked, v => pvp.Locked = v);
        ImGui.SameLine(180);
        changed |= Check("Click-through##pvp", pvp.ClickThrough, v => pvp.ClickThrough = v);
        if (ImGui.Button("Reset position##pvp"))
        {
            plugin.PvpWindow.MoveTo(new PvpWindowConfig().Position);
            changed = true;
        }

        ImGui.TextColored(Theme.TextFaint, $"A kill is the last hit within {PvpTracker.KillingBlowWindow:0} s of a knockout; an assist is damage in the {PvpTracker.AssistWindow:0} s before.");
        ImGui.TextColored(Theme.TextFaint, "The game's scoreboard is kept by the server, so the odd assist can differ.");
        return changed;
    }

    /// <summary>The options that only matter to the separate time-to-kill window.</summary>
    private bool TimeToKillWindowOptions(TimeToKillWindowConfig ttk)
    {
        var changed = false;
        using var indent = ImRaii.PushIndent();
        changed |= Font("Font##ttk", ttk.Font, v => ttk.Font = v);
        changed |= Slider("Text size##ttk", ttk.FontSize, 10f, 72f, "%.0f px", v => ttk.FontSize = v);
        changed |= Enum("Align##ttk", ttk.Align, v => ttk.Align = v);
        changed |= Color("Text colour##ttk", ttk.TextColor, v => ttk.TextColor = v);
        changed |= Check("Background##ttk", ttk.ShowBackground, v => ttk.ShowBackground = v);
        ImGui.SameLine(200);
        changed |= Check("Text shadow##ttk", ttk.TextShadow, v => ttk.TextShadow = v);
        changed |= Check("Enemy name##ttk", ttk.ShowName, v => ttk.ShowName = v);
        ImGui.SameLine(200);
        changed |= Check("HP left##ttk", ttk.ShowHp, v => ttk.ShowHp = v);
        changed |= Check("Lock##ttk", ttk.Locked, v => ttk.Locked = v);
        ImGui.SameLine(200);
        changed |= Check("Click-through##ttk", ttk.ClickThrough, v => ttk.ClickThrough = v);
        changed |= Check("When locked, hide without an estimate##ttk", ttk.HideWhenUnknown, v => ttk.HideWhenUnknown = v);
        if (ImGui.Button("Reset position##ttk"))
        {
            plugin.TimeToKillWindow.MoveTo(new TimeToKillWindowConfig().Position);
            changed = true;
        }

        return changed;
    }

    private bool confirmClean;

    private bool Logs()
    {
        var changed = false;
        var log = plugin.NetLog;

        ImGui.TextWrapped("Aethermeter can write the fight as an ACT network log, the format FFLogs reads. Upload it with the Archon App (FFLogs' uploader), no ACT needed.");

        Theme.Section("Live log");
        var live = Config.LiveLog;
        if (ImGui.Checkbox("Write a live log", ref live))
        {
            Config.LiveLog = live;
            changed = true;
        }

        Theme.Help("Also on the meter's header: the record dot. In the Archon App, choose live logging and point it at the folder below.");
        using (ImRaii.PushIndent())
        {
            changed |= Check("Only while in a duty", Config.LiveLogDutiesOnly, v => Config.LiveLogDutiesOnly = v);
            var (text, tint) = log.LiveState switch
            {
                Logging.LiveLogState.Writing => ($"Recording: {System.IO.Path.GetFileName(log.LivePath)} · {log.LiveLines:N0} lines", Theme.Ember),
                Logging.LiveLogState.Waiting => ("On, waiting for a duty to begin", Theme.Gold),
                _ => ("Off", Theme.TextMuted),
            };
            ImGui.TextColored(tint, text);
        }

        Theme.Section("Folder");
        ImGui.SetNextItemWidth(Math.Max(ImGui.GetContentRegionAvail().X - 120, 160));
        var folder = log.Folder;
        if (ImGui.InputText("##folder", ref folder, 512, ImGuiInputTextFlags.EnterReturnsTrue))
        {
            Config.LogFolder = folder.Trim();
            changed = true;
        }

        ImGui.SameLine();
        if (ImGui.Button("Browse…"))
        {
            plugin.FileDialog.OpenFolderDialog("Folder for FFLogs logs", (ok, path) =>
            {
                if (!ok || string.IsNullOrWhiteSpace(path)) return;
                Config.LogFolder = path;
                plugin.SaveSoon();
            }, log.Folder);
        }

        if (ImGui.SmallButton("Default folder"))
        {
            Config.LogFolder = string.Empty;
            changed = true;
        }

        ImGui.SameLine();
        if (ImGui.SmallButton("ACT's folder (Archon default)"))
        {
            Config.LogFolder = Logging.NetworkLog.ActFolder;
            changed = true;
        }

        ImGui.SameLine();
        if (ImGui.SmallButton("Open"))
        {
            System.IO.Directory.CreateDirectory(log.Folder);
            plugin.OpenUrl(log.Folder);
        }

        ImGui.SameLine();
        if (ImGui.SmallButton("Copy path")) ImGui.SetClipboardText(log.Folder);
        ImGui.TextColored(Theme.TextFaint, "Single pulls are saved in its \"Pulls\" subfolder. Files are named *_Aethermeter.log, so they never mix with ACT's.");

        Theme.Section("Single pulls");
        changed |= Check("Keep pulls ready for FFLogs", Config.KeepPullLogs, v => Config.KeepPullLogs = v);
        Theme.Help("Keeps this zone's log in memory, so any pull can be saved as its own small file from the meter's menu (\"Save pull log for FFLogs\"). Cleared when you change zone.");
        using (ImRaii.Disabled(!Config.KeepPullLogs))
        {
            changed |= Check("Save every pull automatically", Config.AutoSavePullLogs, v => Config.AutoSavePullLogs = v);
        }

        Theme.Section("Auto-clean");
        changed |= Enum("Delete logs older than", Config.LogRetention, v => Config.LogRetention = v, v => v switch
        {
            LogRetention.OneWeek => "1 week",
            LogRetention.TwoWeeks => "2 weeks",
            LogRetention.OneMonth => "1 month",
            LogRetention.ThreeMonths => "3 months",
            _ => "Never (keep everything)",
        });
        if (Config.LogRetention != LogRetention.Never)
        {
            using var indent = ImRaii.PushIndent();
            changed |= Check("Also delete saved segment files (.json)", Config.CleanSavedSegments, v => Config.CleanSavedSegments = v);
            var last = Config.LastLogCleanup == default ? "never" : Config.LastLogCleanup.ToString("g");
            ImGui.TextColored(Theme.TextMuted, $"Runs at load and every 6 hours. Last run: {last}.");
            if (ImGui.SmallButton("Clean now")) confirmClean = true;
        }

        if (confirmClean)
        {
            ImGui.OpenPopup("##clean-confirm");
            confirmClean = false;
        }

        using (var popup = ImRaii.Popup("##clean-confirm"))
        {
            if (popup)
            {
                var age = Logging.LogCleaner.Age(Config.LogRetention);
                ImGui.TextUnformatted($"Delete Aethermeter logs older than {age?.TotalDays:0} days now?");
                if (ImGui.Button("Delete"))
                {
                    var n = plugin.Cleaner.Run(plugin.NetLog.LivePath);
                    plugin.Notify(n == 0 ? "Nothing old enough to delete." : $"Deleted {n} old file(s).");
                    plugin.SaveSoon();
                    ImGui.CloseCurrentPopup();
                }

                ImGui.SameLine();
                if (ImGui.Button("Cancel")) ImGui.CloseCurrentPopup();
            }
        }

        Theme.Section("Uploading");
        ImGui.TextWrapped("Live: in the Archon App, start live logging and select the folder above. One pull: in the Archon App, choose \"Upload a log\" and pick the file from the Pulls folder.");
        ImGui.Dummy(new Vector2(0, 2));
        ImGui.TextColored(Theme.Gold, "Experimental: the log follows ACT's network log format, but it is written by Aethermeter, not by ACT's FFXIV plugin. FFLogs reads it, then marks the report invalid for rankings.");
        ImGui.TextWrapped("Use these logs to review your pulls. For ranked logs, use ACT or IINACT, which run ACT's own FFXIV plugin.");
        if (!plugin.Hooks.DirectorActive)
            ImGui.TextColored(Theme.Ember, "Director hook offline: logs won't mark pull starts and wipes.");

        return changed;
    }

    private bool About()
    {
        Theme.Section("Aethermeter");
        ImGui.TextColored(Theme.TextMuted, $"Version {Plugin.Version}  ·  by GitHixy");
        ImGui.Dummy(new Vector2(0, 2));
        if (Theme.PillButton("What's new", Vector2.Zero, Theme.Aether, filled: true, icon: FontAwesomeIcon.Gift))
            plugin.ChangelogWindow.ShowAll();
        ImGui.SameLine(0, 8);
        Theme.CommunityButtons(plugin);
        ImGui.Dummy(new Vector2(0, 2));
        ImGui.TextWrapped("Found a bug or have an idea? Come and talk about it on Discord, where new versions are announced first. If you enjoy Aethermeter, Patreon keeps it going.");

        Theme.Section("How it works");
        ImGui.TextWrapped("Aethermeter reads the combat results your game client already receives, through two game functions located by FFXIVClientStructs. Nothing is sent anywhere and nothing is posted to chat.");
        ImGui.Dummy(new Vector2(0, 4));
        ImGui.TextWrapped("Overhealing is estimated from each target's HP when the heal lands, so it can differ slightly from FFLogs.");
        ImGui.Dummy(new Vector2(0, 4));
        ImGui.TextWrapped("Shields count as healing by whoever cast them, for the damage they actually absorbed. The game only reports the shield gauge as a whole percent of max HP, so each shield is accurate to about 1% of the target's HP.");
        ImGui.Dummy(new Vector2(0, 4));
        ImGui.TextWrapped("DoT and HoT ticks: when the server sends one tick per player, each is credited exactly. When it sends one combined tick for every DoT on a target, the total stays exact and is shared out by each DoT's learned per-tick value, as ACT and FFLogs also have to estimate.");

        Theme.Section("Commands");
        Command("/meter", "Show or hide the meter windows");
        Command("/meter config", "Open these settings");
        Command("/meter reset", "Clear every segment");
        Command("/meter lock | unlock", "Lock or unlock every window");
        Command("/meter new", "Add a meter window");
        Command("/meter test", "Play a made-up fight to preview the meter");
        Command("/meter test pvp", "Play a made-up PvP match");
        Command("/meter log", "Start or stop the live log for FFLogs");
        Command("/meter cd", "Show or hide party cooldowns");
        Command("/meter pvp", "Show or hide PvP stats");
        Command("/meter ttk", "Show or hide the time-to-kill window");
        Command("/meter news", "Show what's new");

        Theme.Section("Status");
        ImGui.TextColored(plugin.Hooks.IsActive ? Theme.Aether : Theme.Ember, plugin.Hooks.IsActive ? "Combat hook active" : "Combat hook offline: " + plugin.Hooks.FailureReason);
        ImGui.TextColored(plugin.Hooks.TicksActive ? Theme.Aether : Theme.Gold, plugin.Hooks.TicksActive ? "DoT/HoT tick hook active" : "DoT/HoT tick hook offline: ticks are not counted");
        if (plugin.Hooks.Errors > 0)
            ImGui.TextColored(Theme.Gold, $"{plugin.Hooks.Errors} event(s) could not be read; see /xllog.");
        return false;
    }

    private static void Command(string command, string text)
    {
        ImGui.TextColored(Theme.AetherBright, command);
        ImGui.SameLine(170);
        ImGui.TextColored(Theme.TextMuted, text);
    }

    // ------------------------------------------------------------------
    // Field helpers
    // ------------------------------------------------------------------

    private static bool Check(string label, bool value, Action<bool> set)
    {
        if (!ImGui.Checkbox(label, ref value)) return false;
        set(value);
        return true;
    }

    private static bool Slider(string label, float value, float min, float max, string format, Action<float> set)
    {
        if (!ImGui.SliderFloat(label, ref value, min, max, format)) return false;
        set(value);
        return true;
    }

    private static bool Enum<T>(string label, T value, Action<T> set, Func<T, string>? name = null) where T : struct, Enum
    {
        name ??= v => v.ToString();
        var changed = false;
        using var combo = ImRaii.Combo(label, name(value));
        if (!combo) return false;

        foreach (var option in System.Enum.GetValues<T>())
        {
            if (ImGui.Selectable(name(option), option.Equals(value)))
            {
                set(option);
                changed = true;
            }
        }

        return changed;
    }

    private static bool Color(string label, Vector4 value, Action<Vector4> set)
    {
        if (!ImGui.ColorEdit4(label, ref value, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.NoAlpha)) return false;
        set(value with { W = 1f });
        return true;
    }

    /// <summary>A font picker whose options are each drawn in their own face.</summary>
    private bool Font(string label, FontId value, Action<FontId> set)
    {
        var changed = false;
        using var combo = ImRaii.Combo(label, FontService.DisplayName(value));
        if (!combo) return false;

        var h = ImGui.GetTextLineHeight() * 1.4f;
        foreach (var id in System.Enum.GetValues<FontId>())
        {
            var p = ImGui.GetCursorScreenPos();
            if (ImGui.Selectable($"##font{id}", id == value, ImGuiSelectableFlags.None, new Vector2(0, h)))
            {
                set(id);
                changed = true;
            }

            ImGui.GetWindowDrawList().AddText(plugin.Fonts.Get(id), h * 0.9f, p + new Vector2(2, h * 0.05f),
                Theme.U32(id == value ? Theme.AetherBright : Theme.Text), FontService.DisplayName(id));
        }

        return changed;
    }

    /// <summary>One pill per ready-made look; the one in use is filled.</summary>
    private bool Presets()
    {
        var changed = false;
        var avail = ImGui.GetContentRegionAvail().X;
        var used = 0f;
        for (var i = 0; i < WindowPresets.All.Length; i++)
        {
            var preset = WindowPresets.All[i];
            var w = ImGui.CalcTextSize(preset.Name).X + 26;
            if (i > 0 && used + 6 + w <= avail)
            {
                ImGui.SameLine(0, 6);
                used += 6 + w;
            }
            else
            {
                used = w;
            }

            var current = Config.BackgroundColor == preset.Background && Config.WindowAccent == preset.Accent;
            if (Theme.PillButton(preset.Name, Vector2.Zero, preset.Accent, filled: current))
            {
                WindowPresets.Apply(preset, Config);
                changed = true;
            }
        }

        Theme.Help("Sets the window's colours, border, rounding and bar style in one go. Bar colours, fonts and layout stay as they are.");
        return changed;
    }
}
