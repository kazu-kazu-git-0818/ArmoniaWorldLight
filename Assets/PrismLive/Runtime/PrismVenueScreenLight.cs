using UdonSharp;
using UnityEngine;
using VRC.SDK3.Rendering;
using VRC.SDKBase;
using VRC.Udon.Common.Interfaces;
using VRCLightVolumes;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class PrismVenueScreenLight : UdonSharpBehaviour
{
    public PrismVideoInput input;
    public PointLightVolumeInstance left, right;
    public Material average;
    public float strength = 1.75f;

    public Renderer[] stageReceivers;
    private MaterialPropertyBlock stageBlock;
    private int lastAvatar = -1;
    private RenderTexture swatches;
    private Color32[] pixels = new Color32[2];
    private Color leftColor = Color.black, rightColor = Color.black;
    private float nextSample;
    private bool pending, illuminated;
    private Texture sampleSource;

    private void Start()
    {
        swatches = new RenderTexture(2, 1, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        swatches.filterMode = FilterMode.Point;
        swatches.Create();
    }

    private Texture ProgramTexture()
    {
        if (input.testSource != null) return input.testSource;
        if (input.iwa == null || !input.iwa.isPlaying) return null;
        return input.iwa.texture;
    }

    private void Update()
    {
        Texture source = ProgramTexture();
        bool visible = input.cleanScreen.enabled && !input.desk.outBlackout && Utilities.IsValid(source);
        if (!visible && illuminated)
        {
            _ApplyScreenSpill(Color.black,Color.black,0);
            leftColor = Color.black;
            rightColor = Color.black;
            illuminated = false;
        }
        int avatar = input.desk.outMix[21];
        if (visible && illuminated && avatar != lastAvatar) ApplyAvatar(leftColor,rightColor,avatar);
        if (!visible || pending || Time.unscaledTime < nextSample) return;
        nextSample = Time.unscaledTime + 0.12f;
        if (!Utilities.IsValid(source) || source.width < 128 || source.height < 72) return;
        bool stream = input.testSource == null && input.iwa.isModeStream;
        if (stream && !((RenderTexture)source).IsCreated()) return;
        average.SetFloat("_VideoGamma", stream ? 1f : 0f);
        sampleSource = source;
        pending = true;
        VRCGraphics.Blit(source, swatches, average);
        VRCAsyncGPUReadback.Request(swatches, 0, TextureFormat.RGBA32, (IUdonEventReceiver)this);
    }

    public override void OnAsyncGpuReadbackComplete(VRCAsyncGPUReadbackRequest request)
    {
        pending = false;
        if (!input.cleanScreen.enabled || input.desk.outBlackout || sampleSource != ProgramTexture() || !request.TryGetData(pixels)) return;
        leftColor = Color.Lerp(leftColor, (Color)pixels[0], 0.55f);
        rightColor = Color.Lerp(rightColor, (Color)pixels[1], 0.55f);
        _ApplyScreenSpill(leftColor,rightColor,input.desk.outMix[21]);
        illuminated = true;
    }

    private void ApplyAvatar(Color a,Color b,int percent)
    {
        lastAvatar=percent;
        float gain=strength*Mathf.Clamp(percent,0,100)*.01f;
        left.SetColorAndIntensity(a,a.maxColorComponent>0?gain:0);
        right.SetColorAndIntensity(b,b.maxColorComponent>0?gain:0);
    }

    // Matches the installed LV area emitter range at its full stage output.
    private float FullRange(Color color,float w,float h)
    {
        if(color.maxColorComponent<.00001f || strength<=0)return 0;
        float angle=left.LightVolumeManager.LightsBrightnessCutoff/(color.maxColorComponent*strength*Mathf.PI);
        if(angle>=2*Mathf.PI-.0001f)return 0;
        float tangent=Mathf.Tan(Mathf.Max(.000001f,angle)*.25f);
        float t=tangent*tangent,shape=t*.25f*(w*w+h*h);
        return (Mathf.Sqrt(shape*shape+4*t*w*w*h*h)-shape)*.125f/t;
    }

    public void _ApplyScreenSpill(Color a,Color b,int avatarPercent)
    {
        ApplyAvatar(a,b,avatarPercent);
        if(stageReceivers==null)return;
        if(stageBlock==null)stageBlock=new MaterialPropertyBlock();
        Transform l=left.transform,r=right.transform;
        Vector3 dimensions=l.lossyScale;
        float w=Mathf.Abs(dimensions.x),h=Mathf.Abs(dimensions.y);
        Vector4 x=l.right,y=l.up,lp=l.position,rp=r.position;
        x.w=w;y.w=h;lp.w=FullRange(a,w,h);rp.w=FullRange(b,w,h);
        Vector4 la=a.linear*strength,ra=b.linear*strength;
        for(int i=0;i<stageReceivers.Length;i++)
        {
            Renderer receiver=stageReceivers[i];
            if(!receiver)continue;
            receiver.GetPropertyBlock(stageBlock);
            stageBlock.SetVector("_VideoX",x);stageBlock.SetVector("_VideoY",y);
            stageBlock.SetVector("_VideoLeft",lp);stageBlock.SetVector("_VideoRight",rp);
            stageBlock.SetVector("_VideoL",la);stageBlock.SetVector("_VideoR",ra);
            receiver.SetPropertyBlock(stageBlock);
        }
    }
}
