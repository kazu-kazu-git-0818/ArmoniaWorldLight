using UnityEngine;

public static class PrismAperture
{
    public const int HoldShape = 12;

    // Apply the zoom inside the receiver clearance, so a high width setting
    // never clips a moving interval into a flat top.
    public static float HalfSpan(float open,float width,float clearance)
    {
        float limit=Mathf.Max(.052f,clearance);
        float low=Mathf.Clamp(.052f*width,.018f,limit);
        float high=width<=1f ? limit*width : limit;
        float position=Mathf.Clamp01(open);
        if(width>1f)position=position*width/(1f+(width-1f)*position);
        return Mathf.Lerp(low,Mathf.Max(low,high),position);
    }

    public static float ShapeWave(int shape,float progress,int scanner,int noise)
    {
        float phase=progress*6.2831853f;
        float wave=.5f-.5f*Mathf.Cos(phase);
        if(shape==1 || shape==2){
            float peak=shape==1 ? .24f : .76f;
            float t=progress<peak ? progress/peak : (1f-progress)/(1f-peak);
            wave=.5f-.5f*Mathf.Cos(t*Mathf.PI);
        }
        if(shape==3 && scanner==1)wave=1f-wave;
        if(shape==4)wave=.75f+.25f*wave;
        if(shape==5)wave=.32f+.68f*wave;
        if(shape==7)wave=1f-Mathf.Abs(2f*progress-1f);
        if(shape==8)wave=.5f-.5f*Mathf.Cos(phase-scanner*1.57f);
        if(shape==9)wave*=.35f;
        // Three shoulders and a faster opening curve; neither clips at its crest.
        if(shape==10)wave-=.035f*Mathf.Sin(6f*Mathf.PI*wave);
        if(shape==11)wave=wave*(1.55f-.55f*wave);
        float envelope=4f*wave*(1f-wave);
        if(noise==1)wave+=envelope*.06f*Mathf.Sin(phase*2f+scanner);
        if(noise==2){
            float grain=Mathf.PerlinNoise(4.2f+Mathf.Cos(phase)*.92f,6.6f+scanner*2.7f+Mathf.Sin(phase)*.92f)*2f-1f;
            wave+=envelope*.15f*grain;
        }
        return wave;
    }

    // Open for 1/4 of the period, hold for 3/8, close for 1/4, rest for 1/8.
    // Quintic easing meets each plateau with zero velocity and acceleration.
    public static float Envelope(double beat, int division)
    {
        double cycle = beat / (2 << Mathf.Clamp(division, 0, 3));
        float p = (float)(cycle - System.Math.Floor(cycle));
        float t = p < .25f ? p * 4f : Mathf.Clamp01((.875f - p) * 4f);
        return t * t * t * (t * (6f * t - 15f) + 10f);
    }
}
