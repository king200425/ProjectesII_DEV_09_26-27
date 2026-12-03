Shader "Hidden/Boss/RoarSpaceDistortion"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            float4 _BossRoarCenter;
            float4 _BossRoarPull;
            half4 Fragment(Varyings input):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv=input.texcoord;
                float2 center=_BossRoarCenter.xy;
                float aspect=_BossRoarCenter.z,core=_BossRoarCenter.w;
                float2 delta=(uv-center)*float2(aspect,1);
                float distance=length(delta);
                float p=saturate(_BossRoarPull.x);
                float envelope=smoothstep(0,.12,p)*(1-smoothstep(.55,1,p));
                float protect=smoothstep(core,core*2.2,distance);
                float amount=_BossRoarPull.y*envelope*protect;
                if(amount<.0001)
                    return SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_PointClamp,uv);
                float2 axis=uv-center;
                half4 color=0;
                float total=0;
                [unroll]
                for(int sampleIndex=0;sampleIndex<16;sampleIndex++)
                {
                    float t=sampleIndex/15.0;
                    float weight=1-t*.7;
                    float2 sampleUV=uv-axis*amount*(.18+t);
                    color+=SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,saturate(sampleUV))*weight;
                    total+=weight;
                }
                return color/total;
            }
            ENDHLSL
        }
    }
}
