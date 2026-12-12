using System;
namespace SLIDE.Motion;

/// <summary>
/// Damped spring. Retargeting mid-flight keeps position AND velocity, so
/// interrupted animations bend smoothly instead of jumping (the Dynamic Island feel).
/// </summary>
public sealed class SpringAnimator
{
    public double Value { get; private set; }
    public double Velocity { get; private set; }
    public double Target { get; set; }
    /// <summary>Natural frequency (rad/s). Higher = faster.</summary>
    public double Omega { get; set; } = 21;
    /// <summary>Damping ratio. &lt;1 gives slight overshoot, 1 is critically damped.</summary>
    public double Zeta { get; set; } = 0.85;

    public bool IsSettled => Math.Abs(Value - Target) < 0.0006 && Math.Abs(Velocity) < 0.01;

    /// <summary>Adds an impulse (used for the small "bounce" when pinning).</summary>
    public void Nudge(double velocity) => Velocity += velocity;

    public void Snap(double? to = null)
    {
        Target = to ?? Target;
        Value = Target;
        Velocity = 0;
    }

    public void Step(double dt)
    {
        dt = Math.Min(dt, 0.05);
        int n = Math.Max(1, (int)Math.Ceiling(dt / 0.004));
        double h = dt / n, k = Omega * Omega, c = 2 * Zeta * Omega;
        for (int i = 0; i < n; i++)
        {
            double a = -k * (Value - Target) - c * Velocity;
            Velocity += a * h;
            Value += Velocity * h;
        }
    }
}
