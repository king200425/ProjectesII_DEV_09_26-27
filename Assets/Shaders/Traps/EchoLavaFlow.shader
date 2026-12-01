Shader "AfterTime/EchoLavaFlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _AtlasRect ("Atlas rectangle", Vector) = (0,0,1,1)
        _FlowOffset ("Flow offset", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float3 positionOS:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _AtlasRect;
            float4 _MainTex_TexelSize;
            float _FlowOffset;
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS=TransformObjectToHClip(v.positionOS);
                o.uv=v.uv; o.color=v.color;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float2 localUV=(i.uv-_AtlasRect.xy)/max(_AtlasRect.zw,float2(.000001,.000001));
                localUV.y=frac(localUV.y+_FlowOffset);
                float2 inset=_MainTex_TexelSize.xy*.5;
                float2 uv=clamp(_AtlasRect.xy+localUV*_AtlasRect.zw,_AtlasRect.xy+inset,_AtlasRect.xy+_AtlasRect.zw-inset);
                return SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv)*i.color;
            }
            ENDHLSL
        }
    }
}
