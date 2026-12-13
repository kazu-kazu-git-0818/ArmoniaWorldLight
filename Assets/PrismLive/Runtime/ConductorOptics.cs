using UnityEngine;

// One optical patch for the room, programme monitor and preview cards.
public static class ConductorOptics
{
    public static float Gate(int[] state,int family,double seconds)
    {
        return ConductorChannels.Gate(state,family,seconds);
    }

    public static float Noise(int[] state,int family)
    {
        // A global haze texture can be layered over the family's local grain.
        return 1f-(1f-state[8]*.01f)*(1f-state[2+family]*.01f);
    }

    public static float Width(int[] state,int family)
    {
        // Two neutral-centred zoom trims. Half / normal / double at 0, 50, 100.
        return Mathf.Pow(2f,(state[9+family]+state[15]-100)*.02f);
    }

    public static Color Swatch(int[] state,int slot)
    {
        int p=22+slot*3;
        return new Color(state[p]/255f,state[p+1]/255f,state[p+2]/255f,1f);
    }

    public static bool PaletteMoves(int[] state)
    {
        return state[20]>0 && (state[21]==3 || (state[20]>1 && state[21]!=0));
    }

    public static Vector4 Rainbow(int[] state,float beat)
    {
        if(state[20]==0 || state[21]!=3)return Vector4.zero;
        float hue,saturation,value;
        Color.RGBToHSV(Swatch(state,0),out hue,out saturation,out value);
        return new Vector4(1f,Mathf.Repeat(hue+beat/16f,1f),Mathf.Max(.66f,saturation),value);
    }

    public static Color Tint(int[] state,Color cue,int index,int count,float beat)
    {
        int n=state[20];
        if(n==0)return cue;
        float lane=count>1?(float)index/count:0f;
        if(state[21]==3)
        {
            Vector4 hsv=Rainbow(state,beat);
            return Color.HSVToRGB(Mathf.Repeat(hsv.y+lane,1f),hsv.z,hsv.w);
        }
        if(state[21]==0 || n==1) return Swatch(state,index%n);
        float phase=Mathf.Repeat(beat/(state[21]==2 ? 16f : 8f)+(state[21]==1?lane:0f),1f)*n;
        int a=Mathf.FloorToInt(phase);
        float cross=Mathf.SmoothStep(0f,1f,phase-a);
        return Color.Lerp(Swatch(state,a),Swatch(state,(a+1)%n),cross);
    }

    public static float WashGroup(int[] state,float beat,float lane,int index)
    {
        int mode = state[31];
        if (mode == 0) return 1f;
        if (mode <= 2)
        {
            bool second = mode == 1 ? (index & 1) != 0 : lane >= 0f;
            float cross = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-.5f, .5f, Mathf.Sin(beat * Mathf.PI * .25f)));
            return Mathf.Lerp(.12f, 1f, second ? cross : 1f - cross);
        }
        if (mode == 5)
        {
            // Short pre-attack joins the tail at the beat boundary.
            float phase = Mathf.Repeat(beat, 1f);
            float tail = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.07f, .38f, phase));
            float attack = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.93f, 1f, phase));
            return Mathf.Lerp(.08f, 1f, Mathf.Max(tail, attack));
        }
        // Crest crosses the plot in three beats and clears the edges on beat four.
        float horizontal = Mathf.Clamp(lane, -1f, 1f);
        float distance = mode == 3 ? .5f + .5f * horizontal : Mathf.Abs(horizontal);
        float local = Mathf.Abs(Mathf.Repeat(beat * .25f - .75f * distance + .5f, 1f) - .5f);
        float envelope = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.035f, .235f, local));
        return Mathf.Lerp(.16f, 1f, envelope);
    }

    // A six-beat cross-stage passage in an eight-beat phrase; the last two beats
    // allow the right edge to release before the light returns at stage left.
    public static float Chase(int[] state,float beat,float lane)
    {
        if(state[17]!=3)return 1f;
        float offset=.375f*(Mathf.Clamp(lane,-1f,1f)+1f);
        float distance=Mathf.Abs(Mathf.Repeat(beat/8f-offset+.5f,1f)-.5f);
        return 1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.045f,.20f,distance));
    }

    public static Vector3 LaserAim(int[] state,Vector3 origin,Vector3 cue)
    {
        if(state[18]==90 && state[19]==90)return cue;
        Vector3 ray=Quaternion.AngleAxis(state[18]-90,Vector3.up)*(cue-origin);
        Vector3 side=Vector3.Cross(Vector3.up,ray).normalized;
        if(side.sqrMagnitude<.001f)side=Vector3.right;
        return origin+Quaternion.AngleAxis(90-state[19],side)*ray;
    }

    public static Vector3 Aim(int[] state,Vector3 origin,Vector3 cue,Vector3 min,Vector3 max,float lane,int bank,float beat)
    {
        int mode=state[17];
        if(mode==0)return LaserAim(state,origin,cue);
        float hand=lane<0f?-1f:1f;
        float phase=beat*(Mathf.PI*2f/16f);
        if(mode>=3 && mode<=5)phase-=lane*2.35f+bank*.31f;
        float sweep=Mathf.Sin(phase);
        float cx=(max.x+min.x)*.5f,half=(max.x-min.x)*.46f;
        float x=lane*.57f,depth=.44f+.055f*(bank%3),lift=0f;
        if(mode==2)
        {
            float angle=(50f-50f*Mathf.Cos(phase))*Mathf.Deg2Rad;
            float reach=Mathf.Max(3f,(max.z-min.z)*1.45f);
            return LaserAim(state,origin,origin+new Vector3(0f,Mathf.Sin(angle),-Mathf.Cos(angle))*reach);
        }
        if(mode==1)x+=.43f*sweep;
        else if(mode==4)lift=(.5f+.5f*sweep)*Mathf.Max(2.6f,(max.z-min.z)*.58f);
        else if(mode==5)depth=.5f+.407f*sweep;
        else if(mode==6)
        {
            float orbit=phase*2f-Mathf.Abs(lane)*.65f-bank*.22f;
            x=hand*(.28f-.63f*Mathf.Cos(orbit));
            depth=.50f+.38f*Mathf.Sin(orbit);
        }
        else if(mode==7) { x=lane*.12f; depth=.42f; }
        Vector3 target=new Vector3(cx+half*x,max.y+.018f+lift,Mathf.Lerp(min.z,max.z,depth));
        return LaserAim(state,origin,target);
    }

    public static void Surface(MaterialPropertyBlock ink,int[] state,int family,float beat)
    {
        ink.SetVector("_ConductorSurface",new Vector4(Width(state,family),Noise(state,family),beat,state[31]));
    }

    public static void Rear(MaterialPropertyBlock ink,int[] state,float beat,double seconds,int prior,float fade)
    {
        ink.SetVector("_ConductorPose",new Vector4(state[17],state[18]-90,state[19]-90,1));
        ink.SetVector("_ConductorBlend",new Vector4(prior,fade,state[31],0));
        ink.SetVector("_ConductorGate",new Vector4(Gate(state,0,seconds),Gate(state,1,seconds),Width(state,0),Width(state,1)));
        ink.SetVector("_ConductorNoise",new Vector4(Noise(state,0),Noise(state,1),0,0));
        ShaderPalette(ink,state,beat);
    }

    // A held cue is evaluated from its selected settings and shared frozen beat.
    // It therefore resolves identically on a client which never saw the previous cue.
    public static void HeldScore(MaterialPropertyBlock ink,int cue,int orbit,int period,float speed,float depth)
    {
        bool section=PrismShowMotion.IsSection(cue,orbit);
        ink.SetVector("_Section",new Vector4(section && cue==1 ? 1f:0f,section && cue==4 ? 1f:0f,
            64f/PrismShowMotion.SectionBeats(1,period),64f/PrismShowMotion.SectionBeats(4,period)));
        ink.SetFloat("_SectionThrow",PrismShowMotion.SectionThrow(depth,speed));
        ink.SetFloat("_Motion",Mathf.Clamp01(speed*1.6f));
        ink.SetFloat("_Energy",cue>=4 ? 1f : cue==3 ? .60f : cue==2 ? .25f : .44f);
    }

    // Store the last rendered GPU score as a compact snapshot of the two trusses.
    // During HOLD, other families and all colour, dimmer and gobo controls stay live.
    public static void PoseMemory(MaterialPropertyBlock ink,bool held,float deltaBeats,ref bool ready,ref float blend,Vector4[] memory)
    {
        if(!ready || held || blend>=1f)
        {
            memory[0]=ink.GetVector("_Section");
            memory[1]=new Vector4(ink.GetFloat("_Phase"),ink.GetFloat("_Motion"),ink.GetFloat("_Energy"),ink.GetFloat("_Focus"));
            memory[2]=ink.GetVector("_ConductorPose");
            Vector4 mix=ink.GetVector("_ConductorBlend");
            memory[3]=new Vector4(mix.x,mix.y,ink.GetFloat("_PoseBeat"),ink.GetFloat("_SectionThrow"));
            ready=true;
        }
        blend=held ? 0f : Mathf.Min(1f,blend+deltaBeats);
        ink.SetFloat("_PoseHold",held ? 0f : 1f-Mathf.SmoothStep(0f,1f,blend));
        if(held || blend>=1f)return;
        ink.SetVector("_OldSection",memory[0]);
        ink.SetVector("_OldNative",memory[1]);
        ink.SetVector("_OldPose",memory[2]);
        ink.SetVector("_OldBlend",memory[3]);
    }

    public static void ShaderPalette(MaterialPropertyBlock ink,int[] state,float beat)
    {
        ink.SetVector("_ConductorColor",new Vector4(state[20],state[21],beat,state[17]));
        ink.SetColor("_ConductorA",Swatch(state,0));
        ink.SetColor("_ConductorB",Swatch(state,1));
        ink.SetColor("_ConductorC",Swatch(state,2));
    }
}
