Shader "Effects/LuBu Weapon Reveal"
{
    Properties
    {
        [PerRendererData] _MainTex("Sprite",2D)="white"{}
        _Color("Tint",Color)=(1,1,1,1)
        _Reveal("Weapon visibility",Range(0,1))=0
        _EdgeColor("Summon edge",Color)=(1,0.72,0.25,1)
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False"}
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags {"LightMode"="SRPDefaultUnlit"}
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;half4 _EdgeColor;float _Reveal;
            CBUFFER_END
            struct A {float4 positionOS:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
            struct V {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
            V Vert(A i){V o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);o.uv=i.uv;o.color=i.color*_Color;return o;}
            half4 Frag(V i):SV_Target
            {
                half4 c=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv)*i.color;
                float2 pixel=floor(i.uv*_MainTex_TexelSize.zw);
                float noise=frac(sin(dot(pixel,float2(12.9898,78.233)))*43758.5453);
                float threshold=saturate(i.uv.y*.78+noise*.22);
                float edge=_Reveal*1.04-threshold;
                c.a*=step(.001,_Reveal)*step(0,edge);
                c.rgb=lerp(c.rgb,_EdgeColor.rgb,step(edge,.065)*step(_Reveal,.995));
                return c;
            }
            ENDHLSL
        }
    }
}
