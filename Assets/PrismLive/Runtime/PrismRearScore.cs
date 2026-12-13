using UnityEngine;

public static class PrismRearScore
{
    public static int Count(int density, int cue)
    {
        if (density == 0) return cue < 2 ? 8 : cue == 2 ? 4 : cue == 3 ? 16 : 32;
        return density == 1 ? 8 : density == 2 ? 16 : 32;
    }

    public static void Apply(MaterialPropertyBlock block, Vector4 plot, double beat, int cue, int density,
        int orbit, int period, float depth, float master, float spread, float speed, int focus, int palette, int scheme, float bloom,
        int fog, bool black, float smooth, ref Vector4 fade, ref Vector4 sections, ref Color gelA, ref Color gelB, ref Color gelC, int[] mix, int washPattern)
    {
        float energy = cue >= 4 ? 1 : cue == 3 ? .60f : cue == 2 ? .25f : .44f;
        Vector4 goal = new Vector4(Count(density,cue), energy, Mathf.Clamp01(speed*1.6f), master);
        fade = Vector4.Lerp(fade,goal,smooth);
        if (black) fade.w=0;
        Color a = PrismColors.Base(palette);
        Color b = scheme == 0 ? PrismColors.Base((palette+2)%6) : PrismColors.Gel(palette,2,0,3,a);
        Color c = PrismColors.Gel(palette,2,2,3,a);
        a=ArmoniaMix.Gel(mix[6],mix[16],0,a);
        b=ArmoniaMix.Gel(mix[6],mix[16],1,b);
        c=ArmoniaMix.Gel(mix[6],mix[16],2,c);
        gelA = Color.Lerp(gelA,a,smooth);
        gelB = Color.Lerp(gelB,b,smooth);
        gelC = Color.Lerp(gelC,c,smooth);
        int exchange = washPattern < 3 ? mix[15] : 0;
        float washLeft=mix[1]*.01f*ArmoniaMix.Exchange(beat,exchange,false,false);
        float washRight=mix[1]*.01f*ArmoniaMix.Exchange(beat,exchange,false,true);
        // W marks a live write; pre-play materials keep full light in editor layout views.
        block.SetVector("_Gobo",ArmoniaMix.Projection(mix));
        block.SetVector("_Family",new Vector4(mix[0]*.01f,washLeft,washRight,1f));
        block.SetFloat("_Mood",mix[6]);
        block.SetVector("_Plot",plot);
        // Store both outgoing and incoming weights so a take blends silhouettes in floor space.
        bool stageMotion = PrismShowMotion.IsSection(cue,orbit);
        bool verse = stageMotion && cue == 1, chorus = stageMotion && cue == 4;
        sections.x = Mathf.Lerp(sections.x,verse ? 1f : 0f,smooth);
        sections.y = Mathf.Lerp(sections.y,chorus ? 1f : 0f,smooth);
        if (verse) sections.z = 64f/PrismShowMotion.SectionBeats(1,period);
        if (chorus) sections.w = 64f/PrismShowMotion.SectionBeats(4,period);
        block.SetVector("_Section",sections);
        block.SetFloat("_SectionThrow",PrismShowMotion.SectionThrow(depth,speed));
        block.SetFloat("_Phase",(float)((beat%64d)/64d));
        block.SetFloat("_Motion",fade.z);
        block.SetFloat("_Energy",fade.y);
        block.SetFloat("_Count",fade.x);
        block.SetFloat("_Level",fade.w);
        block.SetFloat("_Focus",focus==1 ? -.17f : focus==2 ? .17f : 0);
        block.SetFloat("_Width",spread);
        block.SetFloat("_Scheme",scheme);
        block.SetFloat("_Bloom",bloom);
        block.SetFloat("_Fog",fog*.5f);
        block.SetColor("_GelA",gelA);
        block.SetColor("_GelB",gelB);
        block.SetColor("_GelC",gelC);
    }
}
