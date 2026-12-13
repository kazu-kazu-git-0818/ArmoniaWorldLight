using UnityEngine;

// Applied only to the isolated programme camera, before the operator canvas.
[RequireComponent(typeof(Camera))]
public sealed class ConductorBloom : MonoBehaviour
{
    [Range(0,1)] public float amount=.45f;
    Material material;
    void OnRenderImage(RenderTexture source,RenderTexture destination)
    {
        if(!material)
        {
            var shader=Resources.Load<Shader>("ConductorBloom");
            if(shader && shader.isSupported)material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
        }
        if(!material){Graphics.Blit(source,destination);return;}
        if(amount<=0)
        {
            material.SetTexture("_Glow",Texture2D.blackTexture);
            material.SetFloat("_Amount",0);
            Graphics.Blit(source,destination,material,2);return;
        }
        int w=Mathf.Max(1,source.width/4),h=Mathf.Max(1,source.height/4);
        var a=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.DefaultHDR);
        var b=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.DefaultHDR);
        a.filterMode=b.filterMode=FilterMode.Bilinear;
        try
        {
            Graphics.Blit(source,a,material,0);
            material.SetVector("_Axis",new Vector4(1f/w,0,0,0));Graphics.Blit(a,b,material,1);
            material.SetVector("_Axis",new Vector4(0,1f/h,0,0));Graphics.Blit(b,a,material,1);
            material.SetTexture("_Glow",a);material.SetFloat("_Amount",amount);
            Graphics.Blit(source,destination,material,2);
        }
        finally { RenderTexture.ReleaseTemporary(b);RenderTexture.ReleaseTemporary(a); }
    }
    void OnDestroy(){if(material)Destroy(material);}
}