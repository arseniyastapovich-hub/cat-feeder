namespace CatFeeder.WinForms.Visualization.Cat;

/// <summary>Small frame-driven pose state machine. The caller owns the only timer.</summary>
public sealed class CatAnimator
{
    private enum Motion
    {
        Calm,
        Serving,
        ApproachingFood,
        Eating,
        Chewing,
        LeavingFood
    }

    private readonly Random random = new();
    private Motion motion;
    private double motionTime;
    private double phaseLength;
    private double blinkCountdown;
    private double blinkTime;
    private bool blinkActive;
    private bool wasDispensing;
    private bool wasEating;

    public CatAnimator() => Reset();

    /// <summary>
    /// Advances by elapsed frame time in seconds and returns the pose to draw.
    /// Dispensing shows an alert. Eating must reflect an actual feeding action.
    /// </summary>
    public CatPose Update(double elapsedSeconds, bool dispensing, bool eating, bool paused, bool animate)
    {
        if (paused || !animate)
            return CurrentPose();

        double delta = double.IsFinite(elapsedSeconds) ? Math.Clamp(elapsedSeconds, 0, 2) : 0;

        if (dispensing && !wasDispensing && motion is Motion.Calm)
        {
            motion = Motion.Serving;
            motionTime = 0;
        }

        if (eating && !wasEating)
        {
            motion = Motion.ApproachingFood;
            motionTime = 0;
            phaseLength = 0.26;
        }
        else if (!eating && wasEating && motion is Motion.ApproachingFood or Motion.Eating or Motion.Chewing)
        {
            motion = Motion.LeavingFood;
            motionTime = 0;
            phaseLength = 0.22;
        }

        wasDispensing = dispensing;
        wasEating = eating;

        if (motion == Motion.Calm)
        {
            AdvanceBlink(delta);
            return blinkActive ? CatPose.Blink : CatPose.Idle;
        }

        motionTime += delta;
        AdvanceMotion(eating, dispensing);
        return CurrentPose();
    }

    public void Reset()
    {
        motion = Motion.Calm;
        motionTime = 0;
        phaseLength = 0;
        blinkActive = false;
        blinkTime = 0;
        blinkCountdown = NextBlinkInterval();
        wasDispensing = false;
        wasEating = false;
    }

    private void AdvanceMotion(bool eating, bool dispensing)
    {
        // Consume leftover frame time at transitions, with a hard bound for large clock jumps.
        for (int i = 0; i < 8; i++)
        {
            switch (motion)
            {
                case Motion.Serving:
                    if (dispensing)
                        return;
                    if (motionTime < 0.35)
                        return;
                    motionTime -= 0.35;
                    motion = eating ? Motion.ApproachingFood : Motion.Calm;
                    phaseLength = 0.26;
                    continue;

                case Motion.ApproachingFood:
                    if (motionTime < phaseLength)
                        return;
                    motionTime -= phaseLength;
                    motion = eating ? Motion.Eating : Motion.LeavingFood;
                    phaseLength = eating ? NextChewInterval() : 0.22;
                    continue;

                case Motion.Eating:
                case Motion.Chewing:
                    if (!eating)
                    {
                        motion = Motion.LeavingFood;
                        phaseLength = 0.22;
                        continue;
                    }
                    if (motionTime < phaseLength)
                        return;
                    motionTime -= phaseLength;
                    phaseLength = NextChewInterval();
                    motion = motion == Motion.Eating ? Motion.Chewing : Motion.Eating;
                    continue;

                case Motion.LeavingFood:
                    if (motionTime < phaseLength)
                        return;
                    motionTime -= phaseLength;
                    motion = dispensing ? Motion.Serving : Motion.Calm;
                    phaseLength = 0;
                    continue;

                default:
                    return;
            }
        }
    }

    private void AdvanceBlink(double delta)
    {
        if (blinkActive)
        {
            blinkTime += delta;
            if (blinkTime >= 0.13)
            {
                blinkActive = false;
                blinkTime = 0;
                blinkCountdown = NextBlinkInterval();
            }
        }
        else
        {
            blinkCountdown -= delta;
            if (blinkCountdown <= 0)
            {
                blinkActive = true;
                blinkTime = 0;
            }
        }
    }

    private CatPose CurrentPose() => motion switch
    {
        Motion.Serving => CatPose.Alert,
        Motion.ApproachingFood or Motion.LeavingFood => CatPose.Lean,
        Motion.Eating => CatPose.Eat,
        Motion.Chewing => CatPose.Chew,
        _ => blinkActive ? CatPose.Blink : CatPose.Idle
    };

    private double NextBlinkInterval() => 3 + random.NextDouble() * 4;
    private double NextChewInterval() => 0.32 + random.NextDouble() * 0.32;
}
