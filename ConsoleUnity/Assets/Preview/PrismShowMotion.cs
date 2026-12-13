using UnityEngine;

// One shared score for the desktop visualiser and the installed light fixtures.
// X is a fraction of the half-stage width, Y is downstage-to-upstage (0..1).
public static class PrismShowMotion
{
    public static bool IsSection(int cue, int orbit)
    {
        return (cue == 1 && orbit == 2) || (cue == 4 && orbit == 4);
    }

    public static int SectionBeats(int cue, int period)
    {
        // The verse takes a long phrase. The chorus completes a turn in half as many bars.
        return (cue == 1 ? 8 : 4) << Mathf.Clamp(period, 0, 3);
    }

    public static float SectionThrow(float depth, float speed)
    {
        float d = Mathf.Clamp01(depth);
        return d * (2f - d) * Mathf.Clamp01(2f * speed);
    }

    public static Vector2 SectionFloor(int cue, float lane, float row, int period, float depth, float speed, double beat)
    {
        double turns = beat / SectionBeats(cue, period);
        float angle = (float)(turns - System.Math.Floor(turns)) * 6.2831853f;
        float travel = SectionThrow(depth, speed);
        float radial = Mathf.Abs(lane);
        if (cue == 1)
        {
            // A broad pool makes a shallow pass across its own strip of the deck.
            float a = angle - .48f * lane - .72f * row;
            return new Vector2(.43f * lane + (.17f + .035f * row) * travel * Mathf.Sin(a),
                .27f + .34f * row + (.13f + .035f * radial) * travel * Mathf.Cos(a));
        }
        // Both wings cross the centre, draw opposite-handed ellipses and fan back out.
        // Keep the rows close in phase so the resulting silhouette survives a long throw.
        float phase = angle - .34f * radial - .45f * row;
        float hand = lane < 0f ? -1f : 1f;
        return new Vector2(hand * (.25f + .12f * radial - (.50f + .105f * radial) * travel * Mathf.Cos(phase)),
            .44f + .10f * row + (.27f + .05f * radial) * travel * Mathf.Sin(phase));
    }

    public static Vector2 Floor(int orbit, int period, float depth, float speed, double beat,
        int fixture, bool auxiliary)
    {
        int columns = auxiliary ? 6 : 4;
        int row = fixture / columns;
        float lane = 2f * (fixture % columns) / (columns - 1f) - 1f;
        float hand = lane < 0f ? -1f : 1f;
        float stagger = row / (auxiliary ? 3f : 1f);
        double cycle = beat / (2 << Mathf.Clamp(period, 0, 3));
        float angle = (float)(cycle - System.Math.Floor(cycle)) * 6.2831853f;
        float force = Mathf.Clamp01(depth) * (.78f + .22f * Mathf.Clamp01(speed));
        float x, z;
        if (orbit == 1)
        {
            // Long shared ellipse; the front rail arrives after the rear rail.
            float a = angle - lane * .38f - stagger * .82f;
            x = .45f * lane + .57f * force * Mathf.Sin(a);
            z = .33f + .30f * stagger + .26f * force * Mathf.Cos(a);
        }
        else if (orbit == 2)
        {
            // Opposite hands fold through centre, then open to both wings.
            float a = angle - Mathf.Abs(lane) * .80f - stagger * .62f;
            x = hand * (.16f + .22f * Mathf.Abs(lane) + .76f * force * Mathf.Cos(a));
            z = .37f + .23f * stagger + .24f * force * Mathf.Sin(a + hand * .55f);
        }
        else if (orbit == 3)
        {
            float a = angle * hand - stagger * .90f - lane * .65f;
            x = .39f * lane + .56f * force * Mathf.Sin(a);
            z = .39f + .20f * stagger + .25f * force * Mathf.Sin(2f * a);
        }
        else
        {
            // Phase travels across the truss; its mirror returns on the other row.
            float a = angle - (lane + 1f) * 1.12f - stagger * 1.35f;
            x = .37f * lane + .67f * force * Mathf.Sin(a);
            z = .36f + .25f * stagger + .27f * force * Mathf.Cos(a);
        }
        return new Vector2(Mathf.Clamp(x,-.98f,.98f),Mathf.Clamp(z,.05f,.95f));
    }
}
