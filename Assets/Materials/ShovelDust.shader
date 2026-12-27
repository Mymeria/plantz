Shader "Plantz/Polvo"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 pos : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings vert(float4 pos : POSITION, half4 color : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(pos.xyz);
                o.color = color;
                o.uv = uv * 2 - 1;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half falloff = saturate(1 - dot(i.uv, i.uv));
                return half4(i.color.rgb, i.color.a * falloff * falloff);
            }
            ENDHLSL
        }
    }
}
