using System;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;

namespace ItemVendorLocation.GUI;

internal static class Anim
{
    private static readonly Dictionary<uint, float> Values = new();

    // A key seen for the first time starts at its target, so nothing animates in when a window opens.
    public static float Toward(uint key, float target, float speed = 16f)
    {
        if (!Values.TryGetValue(key, out var value))
        {
            Values[key] = target;
            return target;
        }

        var elapsed = MathF.Min(ImGui.GetIO().DeltaTime, 0.1f);
        value += (target - value) * (1f - MathF.Exp(-speed * elapsed));
        if (MathF.Abs(target - value) < 0.002f)
        {
            value = target;
        }

        Values[key] = value;
        return value;
    }
}
