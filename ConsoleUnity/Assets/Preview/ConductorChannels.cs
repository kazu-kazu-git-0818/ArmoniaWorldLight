using UnityEngine;

// Channels 0 and 1 are bit masks. Families 0..5 are profile, wash, laser,
// LED bar, blinder and cast spot. Bit 6 is the grand master.
public static class ConductorChannels
{
    public const int Count = 32;

    public static int[] Defaults()
    {
        return new int[] {127,0, 0,0,0,0,0,0,0, 50,50,50,50,50,50,50, 0,0,90,90,0,0, 80,220,210,228,80,147,255,180,75, 0};
    }

    public static int Limit(int channel, int value)
    {
        int maximum = 100;
        if (channel == 0) maximum = 255; // Bit 7 holds moving-head position.
        else if (channel == 1) maximum = 127;
        else if (channel == 16) maximum = 32;
        else if (channel == 17) maximum = 7;
        else if (channel == 18 || channel == 19) maximum = 180;
        else if (channel == 20 || channel == 21) maximum = 3;
        else if (channel >= 22 && channel <= 30) maximum = 255;
        else if (channel == 31) maximum = 5;
        return Mathf.Clamp(value, 0, maximum);
    }

    public static float Gate(int[] state, int family, double seconds)
    {
        int mask = 64 | (1 << family);
        if ((state[0] & mask) != mask) return 0f;
        if ((state[1] & mask) == 0) return 1f;
        // Server clock, in seconds, shared by all clients and independent of tempo.
        return seconds * 8d - System.Math.Floor(seconds * 8d) < .5d ? 1f : 0f;
    }
}
