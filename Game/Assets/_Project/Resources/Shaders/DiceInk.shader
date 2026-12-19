// 骰子的墨线描边：把模型沿法线往外推一点、只画背面，就会在边缘留下一圈黑线。
// 放在 Resources 里，打包时会一起带上，代码用 Shader.Find 找得到。
Shader "DiceCombat/DiceInk"
{
    Properties
    {
        _Color ("Ink Color", Color) = (0.07,0.05,0.03,1)
        _Width ("Width", Float) = 0.035
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
            struct Varyings { float4 positionCS:SV_POSITION; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 n = normalize(i.normalOS);
                // 方形骰子的法线在角上是分开的，用「朝外的方向」推，线才不会断
                float3 dir = normalize(i.positionOS.xyz) * 0.6 + n * 0.4;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz + dir * _Width);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return _Color; }
            ENDHLSL
        }
    }
}
