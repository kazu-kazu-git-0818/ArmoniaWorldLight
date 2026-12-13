using UnityEngine;

// Three independent optical directions, in order: deck wash, side crosslight, wing uplight.
public static class ArmoniaWashLook
{
    public static Vector3 BankWeights(int cue)
    {
        switch(cue)
        {
            case 0: return new Vector3(.22f,.12f,.78f);
            case 1: return new Vector3(.81f,.10f,.20f);
            case 2: return new Vector3(.44f,.12f,.46f);
            case 3: return new Vector3(.30f,.60f,.83f);
            case 4: return new Vector3(.63f,1f,.72f);
            default: return new Vector3(.90f,.82f,1f);
        }
    }

    public static void Write(MaterialPropertyBlock block, Vector3 bankWeights, float masterWash,
        int palette,int scheme,int mood,int saturation,int exchange,float beat,float motion)
    {
        Color root=PrismColors.Base(palette);
        Color deck=PrismColors.Gel(palette,scheme,0,6,Color.Lerp(root,Color.white,.18f));
        Color cross=PrismColors.Gel(palette,scheme,2,6,root);
        Color cyc=PrismColors.Gel(palette,scheme,4,6,Color.Lerp(root,Color.white,.37f));
        block.SetColor("_DeckGel",ArmoniaMix.Gel(mood,saturation,0,deck));
        block.SetColor("_CrossGel",ArmoniaMix.Gel(mood,saturation,1,cross));
        block.SetColor("_CycGel",ArmoniaMix.Gel(mood,saturation,2,cyc));
        block.SetVector("_BankGain",new Vector4(bankWeights.x,bankWeights.y,bankWeights.z,masterWash));
        block.SetVector("_Phrase",new Vector4(beat,Mathf.Clamp01(motion),
            ArmoniaMix.Exchange(beat,exchange,false,false),ArmoniaMix.Exchange(beat,exchange,false,true)));
    }
}
