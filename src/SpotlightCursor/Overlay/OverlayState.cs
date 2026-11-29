using System;
using System.Collections.Generic;
using SpotlightCursor.Models;

namespace SpotlightCursor.Overlay;

public readonly record struct ClickRippleEffect(
    int PhysicalX,
    int PhysicalY,
    MouseButtonKind Button,
    long StartTickMs,
    int DurationMs,
    double MaxRadius,
    string ColorHex);

public readonly record struct AttentionPulseEffect(
    int PhysicalX,
    int PhysicalY,
    long StartTickMs,
    int DurationMs,
    double MaxRadius,
    string ColorHex);

public sealed class OverlayState
{
    private readonly List<ClickRippleEffect> _ripples = new();
    private readonly List<AttentionPulseEffect> _pulses = new();

    public IReadOnlyList<ClickRippleEffect> Ripples => _ripples;
    public IReadOnlyList<AttentionPulseEffect> Pulses => _pulses;

    public bool HasActiveAnimations => _ripples.Count > 0 || _pulses.Count > 0;

    public void AddClickRipple(int physX, int physY, MouseButtonKind button, AppSettings settings, long nowTickMs)
    {
        if (!settings.EnableClickRipples) return;

        string colorHex = button == MouseButtonKind.Left
            ? settings.LeftClickColorHex
            : settings.RightClickColorHex;

        _ripples.Add(new ClickRippleEffect(
            physX,
            physY,
            button,
            nowTickMs,
            settings.ClickRippleDurationMs,
            settings.ClickRippleMaxRadius,
            colorHex));

        if (_ripples.Count > 12)
        {
            _ripples.RemoveAt(0);
        }
    }

    public void AddAttentionPulse(int physX, int physY, AppSettings settings, long nowTickMs)
    {
        _pulses.Add(new AttentionPulseEffect(
            physX,
            physY,
            nowTickMs,
            850,
            Math.Max(110, settings.Radius * 2.8),
            settings.PulseColorHex));

        if (_pulses.Count > 4)
        {
            _pulses.RemoveAt(0);
        }
    }

    public bool PruneExpired(long nowTickMs)
    {
        _ripples.RemoveAll(r => nowTickMs - r.StartTickMs >= r.DurationMs);
        _pulses.RemoveAll(p => nowTickMs - p.StartTickMs >= p.DurationMs);
        return HasActiveAnimations;
    }

    public void Clear()
    {
        _ripples.Clear();
        _pulses.Clear();
    }
}
