// URP Lit for leaves and grass: wind, light through leaves, per-plant colour.
// The whole number in uv.x (0 to 7) says how deep inside the crown a card is, for cheap self-shadowing.
// _ClearCoatMask 1 means grass blades: they bend by uv.y and shrink away before _ClearCoatSmoothness metres. At the root they have the
// colour of the ground they stand on (_Ground, painted by LookGround; its alpha is the height of the growth), at the tip _SpecColor;
// the picture only adds light and dark (_BumpScale = 1 / its mean).
// Kit draws grass after the contact shading (queue above 2500): that pass turns cards a few centimetres apart black.
// Kit.LeafShader = false goes back to plain URP Lit.
Shader "Rasul/Leaf"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _DetailAlbedoMap("Tiling and offset: world to ground map", 2D) = "linearGrey" {}
        [NoScaleOffset] _Ground("Ground colour, height of growth in alpha", 2D) = "white" {}
        _Cutoff("Alpha cutoff", Float) = 0.5
        _Smoothness("Smoothness", Float) = 0.5
        _SmoothnessTextureChannel("Smoothness from albedo alpha", Float) = 0
        _Metallic("Metallic", Float) = 0
        _SpecColor("Tip of the blades", Color) = (0.2,0.2,0.2,1)
        _BumpScale("Bump scale", Float) = 1
        [Normal] _BumpMap("Normal map", 2D) = "bump" {}
        _OcclusionStrength("Occlusion", Float) = 1
        [HDR] _EmissionColor("Emission", Color) = (0,0,0,0)
        _EmissionMap("Emission map", 2D) = "white" {}
        _MetallicGlossMap("Metallic map", 2D) = "white" {}
        _OcclusionMap("Occlusion map", 2D) = "white" {}
        [NoScaleOffset] _Macro("World noise", 2D) = "grey" {}
        _DetailAlbedoMapScale("Colour change between plants", Float) = 0.25
        _DetailNormalMapScale("Light through leaves", Float) = 0.4
        _Parallax("Wind", Float) = 1
        _ClearCoatMask("Grass", Float) = 0
        _ClearCoatSmoothness("Grass distance", Float) = 45
        _Surface("Surface type", Float) = 0
        _Cull("Cull", Float) = 0
        _AlphaClip("Alpha clip", Float) = 1
        _AlphaToMask("Alpha to mask", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull [_Cull]
            AlphaToMask [_AlphaToMask]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ALPHATEST_ON
            #define _ENVIRONMENTREFLECTIONS_OFF 1
            #define _SPECULARHIGHLIGHTS_OFF 1
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Macro); SAMPLER(sampler_Macro); TEXTURE2D(_Ground); float _RasulWet, _RasulGrass;     // wet ground; grass distance of the chosen quality, 0 = as built

            half4 Ground(float3 ws) { return SAMPLE_TEXTURE2D_LOD(_Ground, sampler_LinearClamp, ws.xz * _DetailAlbedoMap_ST.xy + _DetailAlbedoMap_ST.zw, 0); }

            VertexPositionInputs RasulWind(float3 p, float2 uv)
            {
                VertexPositionInputs o = GetVertexPositionInputs(p);
                float3 at = TransformObjectToWorld(float3(0, 0, 0)), w = o.positionWS; float t = _Time.y;
                float gust = sin(t * 0.8 + at.x * 0.09 + at.z * 0.06) * 0.6 + sin(t * 2.1 + at.x * 0.31) * 0.25 + 0.35;
                if (_ClearCoatMask > 0.5)
                {
                    float d = distance(w.xz, _WorldSpaceCameraPos.xz), size = saturate(((_RasulGrass > 0 ? _RasulGrass : _ClearCoatSmoothness) - d) / 13.0);
                    w.y = at.y + (w.y - at.y) * size * Ground(w).a;
                    w.xz += float2(0.05, 0.03) * (uv.y * uv.y * gust * _Parallax) + sin(t * 3.3 + w.zx * 2.7) * 0.012 * uv.y;
                }
                else
                {
                    float h = max(w.y - at.y, 0);
                    w.xz += float2(1, 0.6) * (gust * min(h * h * 0.0008, 0.35) * _Parallax);
                    w += sin(t * float3(4.3, 5.1, 3.9) + w.yzx * float3(1.9, 1.6, 2.2)) * (0.014 * _Parallax);
                }
                o.positionWS = w; o.positionVS = TransformWorldToView(w); o.positionCS = TransformWorldToHClip(w);
                float4 ndc = o.positionCS * 0.5f; o.positionNDC.xy = float2(ndc.x, ndc.y * _ProjectionParams.x) + ndc.w; o.positionNDC.zw = o.positionCS.zw;
                return o;
            }

            void RasulLeafSurface(float2 uv, float3 ws, half3 n, out SurfaceData s)
            {
                half deep = floor(uv.x) / 8.0; uv.x = frac(uv.x);
                InitializeStandardLitSurfaceData(uv, s);
                half3 v = GetWorldSpaceNormalizeViewDir(ws), l = _MainLightPosition.xyz; half back = pow(saturate(-dot(v, l)), 4) * 0.6, through, open = 1 - deep;
                if (_ClearCoatMask > 0.5)
                {
                    half big = SAMPLE_TEXTURE2D(_Macro, sampler_Macro, ws.xz / 23.0).r, mid = SAMPLE_TEXTURE2D(_Macro, sampler_Macro, ws.xz / 4.7 + 0.37).r;
                    half3 tex = s.albedo / max(_BaseColor.rgb, 0.01); half light = clamp(Luminance(tex) * _BumpScale, 0.45, 1.8), root = saturate(uv.y * 1.4);
                    // towards the edge of the grass the blades take on the plain ground colour, so the edge does not show
                    float far = _RasulGrass > 0 ? _RasulGrass : _ClearCoatSmoothness; half fresh = 1 - smoothstep(0.25, 0.85, distance(ws.xz, _WorldSpaceCameraPos.xz) / far);
                    half3 ground = Ground(ws).rgb * (1 + (big * 0.6 + mid * 0.4 - 0.5) * _DetailAlbedoMapScale * half3(0.95, 1.0, 1.05));
                    s.albedo = lerp(ground, _SpecColor.rgb, root * 0.45 * fresh) * lerp(1, light, 0.2 + 0.4 * fresh) * lerp(1, lerp(0.92, 1.10, root), fresh);
                    s.occlusion = 0.88 + 0.12 * root; through = (back + 0.20) * fresh;
                }
                else
                {
                    float3 at = TransformObjectToWorld(float3(0, 0, 0)); half kind = frac(sin(dot(at.xz, float2(12.9898, 78.233))) * 437.585);
                    s.albedo *= 1 + (kind - 0.5) * _DetailAlbedoMapScale * half3(1.5, 0.9, 0.7);
                    s.albedo *= 0.55 + 0.45 * open; s.occlusion = 0.40 + 0.60 * open; through = saturate(-dot(n, l)) * 0.5 + back;
                }
                s.albedo *= 1 - 0.18 * _RasulWet;
                s.emission = s.albedo * half3(1.15, 1.2, 0.5) * _MainLightColor.rgb * (through * open * _DetailNormalMapScale);
            }
            // grass takes its shadow from a little above and towards the sun, so the lawn surface does not darken it
            #define TransformWorldToShadowCoord(p) TransformWorldToShadowCoord((p) + (_ClearCoatMask > 0.5 ? float3(0, 0.15, 0) + _MainLightPosition.xyz * 0.25 : 0))
            #define GetVertexPositionInputs(p) RasulWind(p, input.texcoord)
            #define InitializeStandardLitSurfaceData(uv, s) RasulLeafSurface(uv, input.positionWS, input.normalWS, s)
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    Fallback "Universal Render Pipeline/Lit"
}
