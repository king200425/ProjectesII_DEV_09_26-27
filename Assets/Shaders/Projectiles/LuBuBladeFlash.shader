Shader "Effects/LuBu Blade Flash"
{
    Properties
    {
        _Tint("Blade color",Color)=(1,.72,.18,1)
        _Age("Age",Range(0,1))=0
        _Opacity("Opacity",Range(0,1))=.8
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
        Cull Off ZWrite Off Blend SrcAlpha One
        Pass
        {
            Tags {"LightMode"="SRPDefaultUnlit"}
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;float _Age;float _Opacity;
            CBUFFER_END
            struct A {float4 positionOS:POSITION;float2 uv:TEXCOORD0;};
            struct V {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;};
            V Vert(A i){V o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);o.uv=i.uv;return o;}
            half4 Frag(V i):SV_Target
            {
                float2 uv=floor(i.uv*float2(72,20))/float2(72,20);
                float rim=saturate(uv.y*.7+.3);
                float core=pow(saturate(1-abs(uv.y-.78)*7),2);
                float tail=step(_Age*.65,uv.x+.15);
                float fade=pow(saturate(1-_Age),1.6);
                float noise=frac(sin(dot(floor(i.uv*float2(72,20)),float2(12.9898,78.233)))*43758.5453);
                float breakup=step(noise*.5,_Age<.001?1:1-_Age);
                half3 color=lerp(half3(1,.23,.015),_Tint.rgb,rim);
                color=lerp(color,half3(1,.96,.72),core*.8);
                return half4(color,_Tint.a*_Opacity*fade*rim*tail*breakup);
            }
            ENDHLSL
        }
    }
}
