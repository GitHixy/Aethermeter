using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Aethermeter.Models;

namespace Aethermeter.Combat;

/// <summary>What the footer and the time-to-kill window show. Seconds is null while there's nothing to estimate from.</summary>
public readonly record struct KillEstimate(string Name, double HpShare, double? Seconds);

/// <summary>
/// Estimates when an enemy dies from how fast its HP has been falling, over one full
/// two-minute burst cycle by default, so neither a burst nor the quiet after it swings the figure. Reading HP rather
/// than the meter's own damage counts everyone hitting it, in or out of the party, and its heals.
/// Every enemy in combat is followed, so switching target doesn't start over.
/// </summary>
public sealed class TimeToKill
{
    private const double SampleEvery = 0.25;
    /// <summary>Less than this and one big opener would pass for the usual pace.</summary>
    private const double MinimumSpan = 5.0;
    /// <summary>This long without losing HP is downtime, not a slow stretch.</summary>
    private const double IdleAfter = 5.0;
    /// <summary>Enemies that leave between phases are remembered this long.</summary>
    private const double ForgetAfter = 120.0;
    /// <summary>HP jumping up by this share of the maximum is a reset or a new phase, not a heal.</summary>
    private const double ResetShare = 0.05;
    /// <summary>Past this the pace is too slow for the figure to mean anything.</summary>
    private const double Longest = 3600;

    private sealed class Track
    {
        public string Name = string.Empty;
        public long Hp;
        public long MaxHp;
        public double Seen;
        public double LastHit;
        public bool Engaged;
        /// <summary>Downtime so far; sample times leave it out.</summary>
        public double Skipped;
        /// <summary>The figure shown, and when it was last moved.</summary>
        public double? Remaining;
        public double Estimated;
        /// <summary>What was shown every ten seconds, to hold against the real time of death.</summary>
        public readonly List<(double Time, double Shown)> Marks = new();
        public readonly List<(double Time, long Hp)> Samples = new();

        public void Restart(double now)
        {
            Samples.Clear();
            Marks.Clear();
            LastHit = now;
            Engaged = false;
            Skipped = 0;
            Remaining = null;
        }
    }

    private readonly Configuration config;
    private readonly TestFight test;
    private readonly Dictionary<uint, Track> tracks = new();
    private double lastSample = double.NegativeInfinity;
    private uint lastTarget;
    private uint shown;

    public TimeToKill(Configuration config, TestFight test)
    {
        this.config = config;
        this.test = test;
    }

    public void Clear()
    {
        tracks.Clear();
        lastTarget = 0;
        shown = 0;
        lastSample = double.NegativeInfinity;
    }

    /// <summary>Per frame, on the framework thread: samples HP four times a second while it's shown anywhere.</summary>
    public void Update(double now)
    {
        if (!config.TimeToKill.Open && !(config.ShowFooter && config.TimeToKill.ShowInFooter))
        {
            if (tracks.Count > 0) Clear();
            return;
        }

        if (now - lastSample < SampleEvery) return;
        lastSample = now;

        var selected = Selected();
        uint boss = 0;
        long bossHp = 0;
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc npc || !ActorResolver.IsEnemy(npc)) continue;
            var fighting = (npc.StatusFlags & StatusFlags.InCombat) != 0;
            if (!fighting && npc.EntityId != selected) continue;
            // Out of reach between phases: that time says nothing about the pace.
            if (npc.IsDead || npc.CurrentHp == 0)
            {
                Died(npc.EntityId, now);
                continue;
            }

            if (!npc.IsTargetable) continue;

            Sample(npc.EntityId, npc.Name.TextValue, npc.CurrentHp, npc.MaxHp, now);
            if (fighting && npc.MaxHp > bossHp)
            {
                boss = npc.EntityId;
                bossHp = npc.MaxHp;
            }
        }

        if (test.DummyHp <= 0) Died(test.Dummy.EntityId, now);
        else if (test.Running && !test.Pvp)
        {
            Sample(test.Dummy.EntityId, test.Dummy.Name, test.DummyHp, TestFight.DummyMaxHp, now);
            selected = boss = test.Dummy.EntityId;
        }

        foreach (var id in tracks.Where(t => now - t.Value.Seen > ForgetAfter).Select(t => t.Key).ToList())
            tracks.Remove(id);

        shown = config.TimeToKill.Source == KillSource.Boss ? boss : selected;
    }

    /// <summary>The estimate for the chosen enemy, or null when there is none.</summary>
    public KillEstimate? Current()
    {
        if (!tracks.TryGetValue(shown, out var t) || t.MaxHp <= 0 || t.Seen < lastSample) return null;
        return new KillEstimate(t.Name, (double)t.Hp / t.MaxHp, t.Remaining <= Longest ? t.Remaining : null);
    }

    private uint Selected()
    {
        if (config.TimeToKill.Source == KillSource.Focus)
            return Plugin.TargetManager.FocusTarget is { } focus && ActorResolver.IsEnemy(focus) ? focus.EntityId : 0;

        // Healing or buffing an ally keeps the enemy you were on; no target at all shows nothing.
        var target = Plugin.TargetManager.Target;
        if (target is null) return 0;
        if (ActorResolver.IsEnemy(target)) lastTarget = target.EntityId;
        return lastTarget;
    }

    private void Sample(uint id, string name, long hp, long maxHp, double now)
    {
        if (!tracks.TryGetValue(id, out var t)) tracks[id] = t = new Track();

        // A different maximum means the id went to another enemy, or a new phase began.
        if (t.MaxHp != maxHp || hp - t.Hp > maxHp * ResetShare) t.Restart(now);
        var hit = hp < t.Hp && t.Samples.Count > 0;
        t.Name = name;
        t.Hp = hp;
        t.MaxHp = maxHp;
        t.Seen = now;

        if (hit)
        {
            // Downtime (a cutscene, an invulnerable phase, a jump) is taken off the clock.
            var gap = now - t.LastHit;
            if (t.Engaged && gap > IdleAfter) t.Skipped += gap - 1.0;
            t.LastHit = now;
            t.Engaged = true;
        }

        // Until its HP first moves, the clock hasn't started; in a lull, the last figure holds.
        if (!t.Engaged) t.Samples.Clear();
        else if (now - t.LastHit > IdleAfter)
        {
            t.Estimated = now;
            return;
        }

        var clock = now - t.Skipped;
        t.Samples.RemoveAll(s => s.Time > clock);
        t.Samples.Add((clock, hp));
        var old = t.Samples.FindIndex(s => s.Time >= clock - Math.Max(config.TimeToKill.PaceSeconds, MinimumSpan + 1));
        if (old > 0) t.Samples.RemoveRange(0, old);

        Estimate(t, clock, now);
    }

    /// <summary>
    /// The figure counts down on its own, a second a second, and drifts towards the latest estimate
    /// instead of jumping to it: gently when the end is far, quickly at the start and near the end.
    /// </summary>
    private static void Estimate(Track t, double clock, double now)
    {
        var first = t.Samples[0];
        var span = clock - first.Time;
        var lost = first.Hp - t.Hp;
        if (span < MinimumSpan || lost <= 0) return;

        var latest = t.Hp / (lost / span);
        if (t.Remaining is { } shownNow)
        {
            var step = Math.Clamp(now - t.Estimated, 0, 1);
            var drift = Math.Clamp(Math.Min(shownNow * 0.15, span * 0.1), 0.5, 8.0);
            var next = shownNow - step;
            t.Remaining = Math.Max(next + (latest - next) * Math.Min(step / drift, 1), 0);
        }
        else
            t.Remaining = latest;

        t.Estimated = now;
        if (t.Marks.Count == 0 || now - t.Marks[^1].Time >= 10) t.Marks.Add((now, t.Remaining.Value));
    }

    /// <summary>Forgets a dead enemy, noting in /xllog how close its estimates came.</summary>
    private void Died(uint id, double now)
    {
        if (!tracks.Remove(id, out var t) || t.Marks.Count == 0) return;
        Plugin.Log.Information("TTK check, {Name} ({MaxHp} HP), shown/actual seconds: {Marks}", t.Name, t.MaxHp,
            string.Join("  ", t.Marks.Select(m => $"{m.Shown:0}/{now - m.Time:0}")));
    }
}
