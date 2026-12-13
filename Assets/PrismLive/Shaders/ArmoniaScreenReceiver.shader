Shader "ArmoniaWorldLight/Stage video receiver"
{
    Properties
    {
        _MainTex("Albedo",2D)="white"{} _Color("Colour",Color)=(1,1,1,1)
        _MetallicGlossMap("Metal / AO / smoothness",2D)="white"{}
        _Metallic("Metallic",Range(0,1))=0 _Glossiness("Smoothness",Range(0,1))=.3
        _OcclusionStrength("Occlusion",Range(0,1))=1
        [Normal] _BumpMap("Normal",2D)="bump"{} _BumpScale("Normal scale",Float)=1
        _EmissionMap("Emission",2D)="white"{} [HDR] _EmissionColor("Emission colour",Color)=(0,0,0,1)
        [HideInInspector] _VideoLeft("Left emitter",Vector)=(0,0,0,0)
        [HideInInspector] _VideoRight("Right emitter",Vector)=(0,0,0,0)
        [HideInInspector] _VideoX("Screen horizontal / width",Vector)=(1,0,0,1)
        [HideInInspector] _VideoY("Screen vertical / height",Vector)=(0,1,0,1)
        [HideInInspector] _VideoL("Left radiance",Vector)=(0,0,0,0)
        [HideInInspector] _VideoR("Right radiance",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags {"RenderType"="Opaque"}
        CGPROGRAM
        #pragma target 4.5
        #pragma surface surf Standard fullforwardshadows
        #include "UnityStandardUtils.cginc"
        #include "Packages/red.sim.lightvolumes/Shaders/LightVolumes.cginc"
        sampler2D _MainTex,_MetallicGlossMap,_EmissionMap,_BumpMap;
        fixed4 _Color,_EmissionColor;
        half _Metallic,_Glossiness,_OcclusionStrength,_BumpScale;
        float4 _VideoLeft,_VideoRight,_VideoX,_VideoY,_VideoL,_VideoR;
        struct Input {float2 uv_MainTex;float3 worldPos;float3 worldNormal;INTERNAL_DATA};

        float3 Rectangle(float4 emitter,float3 radiance,float3 position,float3 normal,float3 eye,float3 diffuse,float3 f0,float roughness)
        {
            float3 delta=position-emitter.xyz;
            float square=max(dot(delta,delta),1e-5);
            float3 plane=float3(dot(delta,_VideoX.xyz),dot(delta,_VideoY.xyz),dot(delta,cross(_VideoX.xyz,_VideoY.xyz)));
            if(plane.z<=0 || emitter.w<=square)return 0;
            float3 L;
            float2 size=float2(_VideoX.w,_VideoY.w);
            float4 sh=LV_ProjectFastQuadLightIrradianceSH(delta,plane,square,_VideoX.xyz,_VideoY.xyz,size,L);
            float3 flux=radiance*(1-square/emitter.w)*LV_PI*sh.w;
            float shade=LV_PointLightShading(normal*.85,.15,L);
            flux*=shade;
            float3 spec=LV_SpecularBRDFDirection(f0,roughness,roughness*roughness,saturate(dot(normal,eye)),normal,eye,
                flux,-delta*rsqrt(square),dot(size,size)*.25/square);
            return diffuse*flux*max(0,1+dot(normal,sh.xyz))+spec;
        }

        void surf(Input IN,inout SurfaceOutputStandard o)
        {
            float4 paint=tex2D(_MainTex,IN.uv_MainTex)*_Color;
            float4 packed=tex2D(_MetallicGlossMap,IN.uv_MainTex);
            o.Albedo=paint.rgb;o.Metallic=packed.r*_Metallic;o.Smoothness=packed.a*_Glossiness;
            o.Occlusion=lerp(1,packed.g,_OcclusionStrength);
            o.Normal=UnpackScaleNormal(tex2D(_BumpMap,IN.uv_MainTex),_BumpScale);
            o.Emission=tex2D(_EmissionMap,IN.uv_MainTex).rgb*_EmissionColor.rgb;
            float3 N=normalize(WorldNormalVector(IN,o.Normal)),V=normalize(_WorldSpaceCameraPos-IN.worldPos);
            float3 f0=lerp(.04,paint.rgb,o.Metallic),diffuse=paint.rgb*(1-o.Metallic);
            float roughness=max(.045,(1-o.Smoothness)*(1-o.Smoothness));
            o.Emission+=o.Occlusion*(Rectangle(_VideoLeft,_VideoL.rgb,IN.worldPos,N,V,diffuse,f0,roughness)+
                                      Rectangle(_VideoRight,_VideoR.rgb,IN.worldPos,N,V,diffuse,f0,roughness));
        }
        ENDCG
    }
    Fallback "Standard"
}
