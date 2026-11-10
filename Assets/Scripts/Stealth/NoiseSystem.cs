using System;
using UnityEngine;

/// <summary>A sound a guard might hear: where it happened and how far it carries.</summary>
public readonly struct NoiseEvent
{
    public readonly Vector3 position;
    public readonly float radius;
    public readonly GameObject source;

    public NoiseEvent(Vector3 position, float radius, GameObject source)
    {
        this.position = position;
        this.radius = radius;
        this.source = source;
    }
}

/// <summary>Broadcasts noise events. Anything can emit (footsteps, dropped objects); guards listen.</summary>
public static class NoiseSystem
{
    public static event Action<NoiseEvent> NoiseEmitted;

    /// <summary>The most recent noise, for debug drawing.</summary>
    public static NoiseEvent Last { get; private set; }
    public static float LastTime { get; private set; } = -100f;

    public static void Emit(Vector3 position, float radius, GameObject source)
    {
        if (radius <= 0f) return;
        var e = new NoiseEvent(position, radius, source);
        Last = e;
        LastTime = Time.time;
        NoiseEmitted?.Invoke(e);
    }
}
