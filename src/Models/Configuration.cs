using System;
using System.Collections.Generic;
using System.Numerics;

namespace Aethermeter.Models;

public enum TrackScope
{
    /// <summary>You, your party, their pets and Trust/Duty Support allies.</summary>
    Party,
    /// <summary>Every player around you, as in an alliance raid or a field operation.</summary>
    Everyone,
}

public enum NameMode
{
    Full,
    /// <summary>"Warrior Of-Light" becomes "W. O."</summary>
    Initials,
    /// <summary>The job name, numbered when two share it.</summary>
    Job,
    /// <summary>The job abbreviation, numbered when two share it.</summary>
    JobShort,
}

public enum BarStyle
{
    Flat,
    Gradient,
    Glass,
    Outline,
}

public enum BarColorMode
{
    Job,
    Role,
    Accent,
}

public enum NumberFormat
{
    /// <summary>12.3k, 1.45M</summary>
    Short,
    /// <summary>12,345</summary>
    Full,
}

/// <summary>What sits behind the bars, on top of the background colour.</summary>
public enum BackgroundStyle
{
    Solid,
    /// <summary>A soft light falling from the header down.</summary>
    Gradient,
    /// <summary>A diagonal sheen across the top, like smoked glass.</summary>
    Glass,
    /// <summary>The accent colour glowing under the header.</summary>
    Glow,
}

public enum ReducedMotionMode
{
    System,
    On,
    Off,
}

/// <summary>How long Aethermeter keeps its own log files before the auto-clean removes them.</summary>
public enum LogRetention
{
    Never,
    OneWeek,
    TwoWeeks,
    OneMonth,
    ThreeMonths,
}

public enum FontId
{
    Interface,
    GameTrumpGothic,
    GameJupiter,
    BarlowCondensed,
    Barlow,
    BebasNeue,
}

/// <summary>One meter window: what it shows and where it lives.</summary>
[Serializable]
public sealed class MeterWindowConfig
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public bool Open { get; set; } = true;
    public MeterMode Mode { get; set; } = MeterMode.Dps;
    /// <summary>When set, the window keeps showing Overall instead of the current pull.</summary>
    public bool ShowOverall { get; set; }
    public bool Locked { get; set; }
    /// <summary>Locked windows can also let clicks through to the game.</summary>
    public bool ClickThrough { get; set; }
    public Vector2 Position { get; set; } = new(60, 320);
    public Vector2 Size { get; set; } = new(300, 220);
}

public enum CooldownView
{
    /// <summary>Each member's cooldowns as icons, greyed with a countdown while recasting.</summary>
    Grid,
    /// <summary>The pull on a time axis, with each use and its recast.</summary>
    Timeline,
}

/// <summary>The party cooldowns window.</summary>
[Serializable]
public sealed class CooldownWindowConfig
{
    public bool Open { get; set; }
    public CooldownView View { get; set; } = CooldownView.Grid;
    public bool Locked { get; set; }
    public bool ClickThrough { get; set; }
    public Vector2 Position { get; set; } = new(60, 560);
    public Vector2 Size { get; set; } = new(340, 200);
    public float IconSize { get; set; } = 24f;
    public bool ShowNames { get; set; } = true;

    public bool ShowRaidBuffs { get; set; } = true;
    public bool ShowMitigation { get; set; } = true;
    public bool ShowHealing { get; set; } = true;
    public bool ShowInvulns { get; set; } = true;
    public bool ShowUtility { get; set; }
}

/// <summary>The PvP stats window.</summary>
[Serializable]
public sealed class PvpWindowConfig
{
    public bool Open { get; set; } = true;
    /// <summary>Only on screen in PvP areas (and while settings or a test match are open).</summary>
    public bool OnlyInPvp { get; set; } = true;
    public bool ShowFeed { get; set; } = true;
    public bool Locked { get; set; }
    public bool ClickThrough { get; set; }
    public Vector2 Position { get; set; } = new(380, 320);
    public Vector2 Size { get; set; } = new(420, 260);
}

/// <summary>Which enemy the time-to-kill window follows.</summary>
public enum KillSource
{
    /// <summary>Your target; targeting an ally keeps the last enemy.</summary>
    Target,
    Focus,
    /// <summary>The enemy in combat with the most maximum HP.</summary>
    Boss,
}

public enum TextAlign
{
    Left,
    Center,
    Right,
}

/// <summary>The time to kill: in the meter's footer, and in an optional window of its own.</summary>
[Serializable]
public sealed class TimeToKillWindowConfig
{
    /// <summary>Show it in the meters' footer, next to the group total.</summary>
    public bool ShowInFooter { get; set; } = true;
    /// <summary>The separate window.</summary>
    public bool Open { get; set; }
    public KillSource Source { get; set; } = KillSource.Target;
    /// <summary>How far back the pace is measured. Two minutes covers one full burst cycle.</summary>
    public float PaceSeconds { get; set; } = 120f;
    /// <summary>Locked, the window disappears while there's no estimate.</summary>
    public bool HideWhenUnknown { get; set; } = true;
    public bool Locked { get; set; }
    public bool ClickThrough { get; set; }
    public Vector2 Position { get; set; } = new(380, 240);
    public Vector2 Size { get; set; } = new(170, 72);

    public FontId Font { get; set; } = FontId.BarlowCondensed;
    public float FontSize { get; set; } = 30f;
    public TextAlign Align { get; set; } = TextAlign.Center;
    public Vector4 TextColor { get; set; } = new(0xE6 / 255f, 0xE8 / 255f, 0xEC / 255f, 1f);
    public bool TextShadow { get; set; } = true;
    /// <summary>Another colour for the last seconds.</summary>
    public bool HighlightLow { get; set; } = true;
    public float LowSeconds { get; set; } = 15f;
    public Vector4 LowColor { get; set; } = new(0xF0 / 255f, 0x7D / 255f, 0x4F / 255f, 1f);
    public bool ShowBackground { get; set; } = true;
    public bool ShowName { get; set; } = true;
    public bool ShowHp { get; set; } = true;
}

[Serializable]
public class Configuration
{
    public int Version { get; set; } = 1;
    public string LastSeenVersion { get; set; } = string.Empty;

    // ------------------------------------------------------------------
    // Tracking
    // ------------------------------------------------------------------

    public TrackScope TrackScope { get; set; } = TrackScope.Party;
    /// <summary>A pull also ends after this long without a hit, even if the game still says "in combat".</summary>
    public float IdleTimeoutSeconds { get; set; } = 20f;
    /// <summary>Pulls shorter than this with no damage are dropped.</summary>
    public float MinimumSegmentSeconds { get; set; } = 3f;
    public int SegmentsToKeep { get; set; } = 25;
    /// <summary>Writes every finished pull to the encounters folder.</summary>
    public bool AutoSaveEncounters { get; set; }

    // ------------------------------------------------------------------
    // Logs for FFLogs
    // ------------------------------------------------------------------

    /// <summary>The live log switch, also on the meter header.</summary>
    public bool LiveLog { get; set; }
    /// <summary>Live log only while in an instanced duty.</summary>
    public bool LiveLogDutiesOnly { get; set; } = true;
    /// <summary>Where logs go; empty means Documents\Aethermeter\FFXIVLogs.</summary>
    public string LogFolder { get; set; } = string.Empty;
    /// <summary>Keep this zone's log in memory so any pull can be saved as its own file.</summary>
    public bool KeepPullLogs { get; set; } = true;
    /// <summary>Write every finished pull as its own log file.</summary>
    public bool AutoSavePullLogs { get; set; }
    public LogRetention LogRetention { get; set; } = LogRetention.Never;
    /// <summary>The auto-clean also removes saved segment files.</summary>
    public bool CleanSavedSegments { get; set; }
    public DateTime LastLogCleanup { get; set; }

    // ------------------------------------------------------------------
    // Visibility
    // ------------------------------------------------------------------

    public bool HideOutOfCombat { get; set; }
    /// <summary>Seconds a hidden-out-of-combat meter lingers after a pull ends.</summary>
    public float LingerSeconds { get; set; } = 15f;
    public bool HideOutsideDuty { get; set; }
    public bool HideInCutscenes { get; set; } = true;
    public bool HideInGPose { get; set; } = true;
    public bool HideWithGameUi { get; set; } = true;

    // ------------------------------------------------------------------
    // Privacy
    // ------------------------------------------------------------------

    public NameMode NameMode { get; set; } = NameMode.Full;
    /// <summary>Show "You" in place of your own name, whatever the name mode.</summary>
    public bool ShowYou { get; set; }
    /// <summary>Keep your own name visible when the others are hidden.</summary>
    public bool KeepOwnName { get; set; }

    // ------------------------------------------------------------------
    // Look
    // ------------------------------------------------------------------

    public BarStyle BarStyle { get; set; } = BarStyle.Glass;
    public BarColorMode BarColorMode { get; set; } = BarColorMode.Job;
    public Vector4 AccentColor { get; set; } = new(0.37f, 0.85f, 0.78f, 1f);
    public float BarHeight { get; set; } = 22f;
    public float BarSpacing { get; set; } = 2f;
    public float BarOpacity { get; set; } = 0.85f;
    public float BackgroundOpacity { get; set; } = 0.72f;
    public float Rounding { get; set; } = 3f;
    public bool ShowJobIcons { get; set; } = true;
    public bool ShowRank { get; set; } = true;
    public bool ShowPercent { get; set; } = true;
    /// <summary>Show the total next to the per-second rate (or the rate next to the total).</summary>
    public bool ShowSecondary { get; set; } = true;
    public bool HighlightSelf { get; set; } = true;
    public bool ShowFooter { get; set; } = true;
    public bool TextShadow { get; set; } = true;
    public NumberFormat NumberFormat { get; set; } = NumberFormat.Short;
    public ReducedMotionMode ReducedMotion { get; set; } = ReducedMotionMode.System;

    // Meter window chrome. The defaults are the original obsidian look.
    public Vector4 BackgroundColor { get; set; } = new(0x0C / 255f, 0x0E / 255f, 0x12 / 255f, 1f);
    public BackgroundStyle BackgroundStyle { get; set; } = BackgroundStyle.Solid;
    public float WindowRounding { get; set; } = 6f;
    public bool ShowBorder { get; set; } = true;
    public Vector4 BorderColor { get; set; } = new(0x2A / 255f, 0x30 / 255f, 0x3C / 255f, 1f);
    public float BorderThickness { get; set; } = 1f;
    public Vector4 HeaderColor { get; set; } = new(0x13 / 255f, 0x16 / 255f, 0x1C / 255f, 1f);
    public float HeaderOpacity { get; set; } = 0.92f;
    public bool ShowHeaderLogo { get; set; } = true;
    public bool ShowHeaderLine { get; set; } = true;
    /// <summary>Header underline, live timer, footer total, your own bar's outline and the logo.</summary>
    public Vector4 WindowAccent { get; set; } = new(0.37f, 0.85f, 0.78f, 1f);
    public Vector4 TextColor { get; set; } = new(0xE6 / 255f, 0xE8 / 255f, 0xEC / 255f, 1f);
    /// <summary>"Aethermeter by GitHixy", faint in the middle of the window.</summary>
    public bool ShowWatermark { get; set; } = true;
    public float WatermarkOpacity { get; set; } = 0.07f;

    public FontId NameFont { get; set; } = FontId.Interface;
    public FontId NumberFont { get; set; } = FontId.BarlowCondensed;
    public FontId HeaderFont { get; set; } = FontId.BarlowCondensed;
    public float NameFontSize { get; set; } = 15f;
    public float NumberFontSize { get; set; } = 17f;
    public float HeaderFontSize { get; set; } = 16f;

    public List<MeterWindowConfig> Windows { get; set; } = new();
    public CooldownWindowConfig Cooldowns { get; set; } = new();
    public PvpWindowConfig Pvp { get; set; } = new();
    public TimeToKillWindowConfig TimeToKill { get; set; } = new();
}
