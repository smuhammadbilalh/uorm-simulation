// URP Lit plus weathering worked out from world position: broad colour changes that hide tiling,
// rain streaks on walls, dust at the foot of walls, relief and grain close up, wet ground and puddles in rain.
// Pictures do not visibly repeat: two shifted copies are mixed, shifted by whole bricks where there is a pattern.
// Only this file's _Macro texture is new; the material block is exactly the one of URP Lit, so the SRP Batcher works
// and the shadow and depth passes are shared with it. Kit.SurfaceShader = false goes back to plain URP Lit.
Shader "Rasul/Surface"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _DetailAlbedoMap("Tiling = pattern steps per picture", 2D) = "linearGrey" {}
        _Cutoff("Puddles", Float) = 0
        _Smoothness("Smoothness", Float) = 0.5
        _SmoothnessTextureChannel("Smoothness from albedo alpha", Float) = 0
        _Metallic("Metallic", Float) = 0
        _SpecColor("Specular", Color) = (0.2,0.2,0.2,1)
        _BumpScale("Bump scale", Float) = 1
        [Normal] _BumpMap("Normal map", 2D) = "bump" {}
        _OcclusionStrength("Occlusion", Float) = 1
        [HDR] _EmissionColor("Emission", Color) = (0,0,0,0)
        _EmissionMap("Emission map", 2D) = "white" {}
        _MetallicGlossMap("Metallic map", 2D) = "white" {}
        _OcclusionMap("Occlusion map", 2D) = "white" {}
        [NoScaleOffset] _Macro("World noise", 2D) = "grey" {}
        _DetailAlbedoMapScale("Broad colour change", Float) = 0.5
        _DetailNormalMapScale("Rain streaks", Float) = 0
        _Parallax("Dust near the ground", Float) = 0
        _ClearCoatMask("Hide repetition", Float) = 0
        _ClearCoatSmoothness("Relief depth (m)", Float) = 0
        _Surface("Surface type", Float) = 0
        _Cull("Cull", Float) = 2
        _SrcBlend("Source blend", Float) = 1
        _DstBlend("Destination blend", Float) = 0
        _ZWrite("Depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Macro); SAMPLER(sampler_Macro);

            float _RasulWet, _RasulRain;     // set by the weather: 0 dry to 1 soaked, and falling rain
            float _RasulPlain;               // 1 on Low quality: no relief, grain or repetition hiding

            /// Slope of rings from falling drops, one drop per cell.
            float2 Rings(float2 p, float speed)
            {
                float2 c = floor(p), q = frac(p) - 0.5; float a = frac(sin(dot(c, float2(12.99, 78.23))) * 4375.5), t = frac(_Time.y * speed + a);
                q += (float2(frac(a * 17.3), frac(a * 91.7)) - 0.5) * 0.4; float d = length(q) + 0.0001, w = d - t * 0.42;
                return q / d * sin(w * 60) * smoothstep(0.07, 0, abs(w)) * (1 - t);
            }

            void RasulSurface(float2 uv, float3 ws, half3 n, half4 tang, out SurfaceData s)
            {
                float2 gx = ddx(uv), gy = ddy(uv); float dist = distance(ws, _WorldSpaceCameraPos);
                half outside = step(-50, ws.y);       // rooms sit 200 m below the campus: no weather there
                half wall = 1 - smoothstep(0.35, 0.65, abs(n.y));
                float2 along = normalize(float2(n.z, -n.x) + 0.0001);
                float side = dot(ws.xz, along);
                float2 p = wall > 0.5 ? float2(side, ws.y) : ws.xz;
                half4 big = SAMPLE_TEXTURE2D(_Macro, sampler_Macro, p / 23.0);
                half4 mid = SAMPLE_TEXTURE2D(_Macro, sampler_Macro, p / 4.7 + 0.37);
                half close = saturate(1.25 - dist / 8.0);

                #if defined(_NORMALMAP)
                // sunken joints: slide the picture by the height kept in alpha
                [branch] if (_ClearCoatSmoothness > 0 && dist < 10 && _RasulPlain < 0.5)
                {
                    half3 v = GetViewDirectionTangentSpace(tang, n, GetWorldSpaceNormalizeViewDir(ws)); v = normalize(v);
                    float2 slide = v.xy / (abs(v.z) + 0.35) * _BaseMap_ST.xy * (_ClearCoatSmoothness * close);
                    for (int i = 0; i < 2; i++) uv -= slide * 0.5 * (1 - saturate((SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uv, gx, gy).a - 0.26) * 5));
                }
                #endif

                float2 uva = uv, uvb = uv; half mix = 0;
                [branch] if (_ClearCoatMask > 0.5 && _RasulPlain < 0.5)
                {
                    float k = SAMPLE_TEXTURE2D_LOD(_Macro, sampler_Macro, p / 41.0 + 0.71, 4).b * 7, i = floor(k); float2 q = _DetailAlbedoMap_ST.xy;
                    uva += floor(frac(sin(float2(3.1, 7.7) * (i + 1)) * 43.7) * q) / q; uvb += floor(frac(sin(float2(3.1, 7.7) * (i + 2)) * 43.7) * q) / q; mix = smoothstep(0.40, 0.60, k - i);
                }
                if (mix > 0.99) uva = uvb;
                half4 tex = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uva, gx, gy);
                #if defined(_NORMALMAP)
                half4 bump = SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, uva, gx, gy);
                #endif
                [branch] if (mix > 0.01 && mix <= 0.99)      // the second copy is read only along the seams
                {
                    tex = lerp(tex, SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uvb, gx, gy), mix);
                    #if defined(_NORMALMAP)
                    bump = lerp(bump, SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, uvb, gx, gy), mix);
                    #endif
                }
                s = (SurfaceData)0; s.albedo = tex.rgb * _BaseColor.rgb; s.metallic = _Metallic; s.occlusion = 1; s.alpha = 1; s.normalTS = half3(0, 0, 1);
                #if defined(_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A)
                s.smoothness = tex.a * _Smoothness;
                #else
                s.smoothness = _Smoothness;
                #endif
                #if defined(_NORMALMAP)
                s.normalTS = UnpackNormalScale(bump, _BumpScale);
                #endif

                // fine grain within a few metres
                [branch] if (close > 0.01 && _RasulPlain < 0.5)
                {
                    half4 grain = SAMPLE_TEXTURE2D_GRAD(_Macro, sampler_Macro, p * 1.9, ddx(p) * 1.9, ddy(p) * 1.9); half g = (grain.g + grain.a - 1) * close;
                    s.albedo *= 1 + g * 0.22; s.normalTS.xy += (half2(grain.g, grain.b) - 0.5) * (0.10 * close);
                }

                s.albedo *= 1 + (big.r * 0.6 + mid.r * 0.4 - 0.5) * _DetailAlbedoMapScale * half3(0.95, 1.0, 1.05);
                // rain streaks: noise squeezed sideways and stretched down the wall
                half thin = SAMPLE_TEXTURE2D(_Macro, sampler_Macro, float2(side / 5.3, ws.y / 19.0)).g;
                half streak = smoothstep(0.62, 0.98, thin * 0.75 + big.b * 0.45) * wall * _DetailNormalMapScale;
                s.albedo *= 1 - streak * outside * half3(0.36, 0.40, 0.45);
                // dust: splashed up walls, gathered in patches on paving; a share of the surface's own brightness, so dark roads stay dark
                float h = max(ws.y, 0);
                half low = saturate(1 - h / (0.18 + 1.1 * mid.g)); low *= low * wall;
                half lying = smoothstep(0.62, 1.05, mid.b * 0.6 + big.g * 0.6) * (1 - wall);
                half dust = outside * saturate((low * 0.75 + lying * 0.5) * _Parallax);
                s.albedo = lerp(s.albedo, half3(0.37, 0.27, 0.175) * saturate(0.25 + 2 * Luminance(s.albedo)), dust);
                s.smoothness *= 1 - dust * 0.8;
                s.occlusion *= lerp(1, saturate(0.5 + h * 0.9), wall * outside);

                // rain: darker and shinier, water standing in the low places of paving
                [branch] if (_RasulWet * outside > 0.01)
                {
                    half up = smoothstep(0.75, 0.97, n.y), wet = _RasulWet * lerp(0.45, 1, up);
                    half pool = smoothstep(0.50, 0.60, big.b * 0.55 + mid.r * 0.45 + (0.35 - tex.a) * 0.15) * up * _Cutoff * smoothstep(0.35, 1, _RasulWet);
                    s.albedo *= lerp(1, 0.58, wet); s.smoothness = lerp(s.smoothness, 0.62 + 0.15 * tex.a, wet);
                    s.albedo *= 1 - 0.35 * pool; s.smoothness = lerp(s.smoothness, 0.94, pool); s.normalTS = lerp(s.normalTS, half3(0, 0, 1), pool * 0.96);
                    if (_RasulRain > 0.01 && dist < 25) s.normalTS.xy += (Rings(p * 3.1, 1.3) + Rings(p * 4.3 + 7.7, 1.7)) * (0.16 * _RasulRain * up * (0.25 + 0.75 * pool) * saturate(1.6 - dist / 15));
                }
                s.normalTS = normalize(s.normalTS);
            }
            #if defined(_NORMALMAP)
            #define InitializeStandardLitSurfaceData(uv, s) RasulSurface(uv, input.positionWS, input.normalWS, input.tangentWS, s)
            #else
            #define InitializeStandardLitSurfaceData(uv, s) RasulSurface(uv, input.positionWS, input.normalWS, half4(1, 0, 0, 1), s)
            #endif
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    Fallback "Universal Render Pipeline/Lit"
}
