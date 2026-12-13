using UnityEngine;

// Shared optical model for the venue and its programme monitor. Durations are quarter-beat ticks.
public static class ArmoniaMix
{
    public const int Channels = 22;

    public static int Limit(int channel, int value)
    {
        if (channel == 6) return Mathf.Clamp(value, 0, 8);
        if (channel == 7) return Mathf.Clamp(value, 0, 2);
        if (channel >= 9 && channel <= 12)
            return Mathf.Clamp(value, channel == 9 || channel == 11 ? 1 : 0, 64);
        if (channel == 13 || channel == 15 || channel == 17) return Mathf.Clamp(value, 0, 4);
        return Mathf.Clamp(value, 0, 100);
    }

    public static Vector4 Projection(int[] mix)
    {
        return new Vector4(mix[17],mix[18]*.01f,mix[19]*.01f,mix[20]*.01f);
    }

    public static string GoboName(int gobo)
    {
        switch(gobo) {
            case 1: return "アイリスリング";
            case 2: return "ブラインド";
            case 3: return "木漏れ日";
            case 4: return "花びら";
            default: return "オープン";
        }
    }

    public static string MoodName(int mood)
    {
        switch (mood)
        {
            case 1: return "琥珀のバラード";
            case 2: return "夕映え";
            case 3: return "深夜のジャズ";
            case 4: return "青い余韻";
            case 5: return "ミントポップ";
            case 6: return "キャンディポップ";
            case 7: return "ネオンロック";
            case 8: return "月光";
            default: return "キューの配色";
        }
    }

    public static Color Gel(int mood, int saturation, int role, Color fallback)
    {
        if (mood == 0 && saturation >= 100) return fallback;
        int rgb;
        switch (mood)
        {
            case 1: rgb = role == 0 ? 0xE59652 : role == 1 ? 0xF2C698 : 0x965567; break;
            case 2: rgb = role == 0 ? 0xEE856A : role == 1 ? 0xBD6296 : 0xF4C06E; break;
            case 3: rgb = role == 0 ? 0x405B96 : role == 1 ? 0x9777BF : 0xE3A264; break;
            case 4: rgb = role == 0 ? 0x386BBA : role == 1 ? 0x63C5D2 : 0xB4DDF2; break;
            case 5: rgb = role == 0 ? 0x5EDBB6 : role == 1 ? 0x8ABCEA : 0xF5CE84; break;
            case 6: rgb = role == 0 ? 0xF58DAA : role == 1 ? 0xAE8EEA : 0x79D8E1; break;
            case 7: rgb = role == 0 ? 0xF14773 : role == 1 ? 0x745AF4 : 0x49DCE9; break;
            case 8: rgb = role == 0 ? 0x778AD0 : role == 1 ? 0xC1C9EB : 0xE5E4D9; break;
            default: rgb = 0; break;
        }
        Color color = mood == 0 ? fallback : new Color((rgb >> 16) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
        float grey = color.maxColorComponent;
        return Color.Lerp(new Color(grey, grey, grey), color, saturation * .01f);
    }

    public static float Aperture(double beat, int mode, int held, int opening, int dwell, int closing, int rest)
    {
        if (mode == 2) return Mathf.Clamp01(held * .01f);
        int rise = Mathf.Max(1, opening), fall = Mathf.Max(1, closing);
        int top = Mathf.Max(0, dwell), span = rise + top + fall + Mathf.Max(0, rest);
        double phase = (beat * 4d) % span;
        if (phase < 0d) phase += span;
        float t = phase < rise ? (float)(phase / rise) : Mathf.Clamp01((float)((rise + top + fall - phase) / fall));
        if(top==0 && rest==0)return .5f-.5f*Mathf.Cos(t*Mathf.PI);
        return t * t * t * (t * (t * 6f - 15f) + 10f);
    }

    // Each half phrase holds its destination before the next crossfade. The main dimmer never oscillates.
    public static float Exchange(double beat, int mode, bool blinder, bool right)
    {
        if (mode == 0) return 1f;
        int half = mode == 1 ? 4 : mode == 3 ? 1 : 2;
        float phase = Mathf.Repeat((float)(beat % (2 * half)) / half + (mode == 4 && right ? 1f : 0f), 2f);
        float wash = phase < 1 ? Mathf.SmoothStep(0, 1, Mathf.Clamp01(phase * 3.2f))
                               : 1f - Mathf.SmoothStep(0, 1, Mathf.Clamp01((phase - 1f) * 3.2f));
        return blinder ? 1f - wash : wash;
    }

    public static float BlinderGain(double beat, int mode, int cue, bool right)
    {
        if (mode != 0) return Exchange(beat, mode, true, right);
        return cue == 4 ? .40f : cue == 3 ? .20f : cue == 5 ? .28f : cue == 0 ? .09f : .035f;
    }
}
