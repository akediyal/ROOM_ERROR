// ROOM//ERROR: holographic placement preview ("planning software" ghost). Rim + animated scanlines.
Shader "RoomError/Ghost"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.2,1,0.5,0.35)
        _LineDensity ("Scanline density (per metre)", Float) = 60
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Ghost"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _LineDensity;
            CBUFFER_END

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
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                half rim = 1 - saturate(abs(dot(normalize(i.normalWS), viewDir)));
                half lines = step(0.5, frac(i.positionWS.y * _LineDensity - _Time.y * 2.0));
                half a = _BaseColor.a * (0.55 + 0.25 * lines) + rim * 0.45;
                return half4(_BaseColor.rgb + rim * 0.25, saturate(a));
            }
            ENDHLSL
        }
    }
}
