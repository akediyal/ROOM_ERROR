// ROOM//ERROR: AR plane visual. Draws a faint measurement grid (fades with _RE_GridAlpha) and
// catches real-time shadows from virtual furniture so it sits on the real floor.
Shader "RoomError/ARPlane"
{
    Properties
    {
        _GridColor ("Grid Color", Color) = (0.55,0.75,1,1)
        _ShadowStrength ("Shadow Strength", Range(0,1)) = 0.55
        _CellSize ("Grid cell (m)", Float) = 0.25
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-100" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Plane"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GridColor;
                half _ShadowStrength;
                float _CellSize;
            CBUFFER_END
            half _RE_GridAlpha;
            float4 _RE_Focus; // xyz = aim point, w = radius (0 = no focus: whole grid shown)

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light light = GetMainLight(shadowCoord);
                half shadow = (1 - light.shadowAttenuation) * _ShadowStrength;

                float3 n = abs(normalize(i.normalWS));
                float2 p = n.y > 0.7 ? i.positionWS.xz : (n.x > n.z ? i.positionWS.zy : i.positionWS.xy);
                float2 g = abs(frac(p / _CellSize + 0.5) - 0.5) * _CellSize;
                float lineW = 0.0035;
                half gridLine = (g.x < lineW || g.y < lineW) ? 1 : 0;
                float2 d = abs(frac(p / _CellSize) - 0.5);
                half dotMark = (max(d.x, d.y) < 0.03) ? 1 : 0;
                half focus = _RE_Focus.w > 0 ? saturate(1.4 - distance(i.positionWS, _RE_Focus.xyz) / _RE_Focus.w) : 1;
                half grid = saturate(gridLine * 0.35 + dotMark) * _RE_GridAlpha * focus;

                half3 col = lerp(_GridColor.rgb, half3(0,0,0), saturate(shadow * 2));
                half a = saturate(grid * 0.6 + shadow);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
