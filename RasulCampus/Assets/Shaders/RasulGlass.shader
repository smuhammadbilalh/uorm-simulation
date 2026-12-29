// Window glass: reflections from URP Lit, and behind them a cheap room (walls, floor, ceiling, curtains) found by
// following the view ray, so nothing extra is drawn. Some rooms are lit when DayNight sets _RasulNight to 1.
// MB.Window packs size and a random number into the uv: x = 16 * (width * 8 + 64 * random) + 8 + metres from centre,
// y = metres from the sill + 32 * ceil(height * 4). Plain uv in metres works too and gives rooms 2.6 m wide.
// Kit.GlassShader = false goes back to plain URP Lit.
Shader "Rasul/Glass"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _DetailAlbedoMap("Unused", 2D) = "linearGrey" {}
        _Cutoff("Alpha cutoff", Float) = 0.5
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
        _DetailAlbedoMapScale("Room brightness", Float) = 1
        _DetailNormalMapScale("Pane unevenness", Float) = 0.02
        _Parallax("Share of rooms lit at night", Float) = 0.3
        _ClearCoatMask("Unused", Float) = 0
        _ClearCoatSmoothness("Unused", Float) = 0
        _Surface("Surface type", Float) = 0
        _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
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
            #define _NORMALMAP 1
            #define _SPECULAR_SETUP 1
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float _RasulNight;

            half Rnd(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 4375.85); }

            void RasulGlass(float2 uv, float3 ws, half3 n, half4 tang, out SurfaceData s)
            {
                float2 size, q; half id;
                if (uv.y >= 32)
                {
                    float code = floor(uv.x / 16), hi = floor(uv.y / 32); q = float2(uv.x - code * 16 - 8, uv.y - hi * 32);
                    size = float2(fmod(code, 64) / 8, hi / 4); id = Rnd(float2(floor(code / 64), hi) + floor(ws.y / 3.0) * 7.0);
                }
                else { size = float2(2.6, 3.0); float2 c = floor(uv / size); q = float2(uv.x - (c.x + 0.5) * size.x, uv.y - c.y * size.y); id = Rnd(c); }
                half id2 = frac(id * 17.31), id3 = frac(id * 53.7);
                half3 v = GetWorldSpaceNormalizeViewDir(ws), b = tang.w * cross(n, tang.xyz);
                float3 d = -float3(dot(v, tang.xyz), dot(v, b), dot(v, n)); d.z = min(d.z, -0.03); d.xy += 0.0001;

                float w = size.x * 0.5 + 1.1, top = size.y + 0.5, deep = 3.2 + id2 * 2.5;
                float tx = (sign(d.x) * w - q.x) / d.x, ty = ((d.y > 0 ? top : -0.95) - q.y) / d.y, tz = deep / -d.z, t = min(tx, min(ty, tz));
                float3 hit = float3(q, 0) + d * t;
                half3 room = t == ty ? (d.y > 0 ? half3(0.62, 0.61, 0.58) : half3(0.25, 0.21, 0.17)) : half3(0.55, 0.49, 0.38);
                if (t == tz) room *= 0.62 + 0.38 * step(frac(hit.x * 0.45 + id), 0.72);        // a door or cupboard on the back wall
                half fall = 1 / (1 + 0.35 * hit.z * hit.z);

                float cx = q.x + d.x * 0.12 / -d.z, open = id2 < 0.35 ? 2.0 : id2 < 0.8 ? 0.30 + id3 * 0.5 : 0.08;     // how far the curtains are open
                half cloth = step(open * size.x * 0.5, abs(cx)); half fold = 0.72 + 0.28 * sin(cx * 38 + sin(cx * 9) * 2);
                half3 curtain = id3 < 0.4 ? half3(0.55, 0.47, 0.34) : id3 < 0.7 ? half3(0.30, 0.17, 0.10) : half3(0.62, 0.62, 0.58);

                half3 sky = unity_AmbientSky.rgb * _DetailAlbedoMapScale;
                half lit = step(id, _Parallax) * _RasulNight; half3 bulb = (id2 < 0.6 ? half3(1.7, 1.24, 0.72) : half3(1.35, 1.45, 1.5)) * lit;
                half3 inside = room * (sky * 0.30 * fall + bulb * (0.55 + 0.45 * saturate(1 - abs(hit.y - top) * 0.5)));
                inside = lerp(inside, curtain * fold * (sky * 0.38 + bulb * 0.45), cloth);

                s = (SurfaceData)0;
                s.albedo = _BaseColor.rgb * 0.15; s.specular = _SpecColor.rgb; s.metallic = 1; s.smoothness = _Smoothness; s.occlusion = 1; s.alpha = 1;
                s.emission = inside * half3(0.82, 0.93, 0.90);
                half2 tilt = (half2(id2, id3) - 0.5) + 0.35 * sin(q.yx * 2.3 + id * 6.0);
                s.normalTS = normalize(half3(tilt * _DetailNormalMapScale, 1));
            }
            #define InitializeStandardLitSurfaceData(uv, s) RasulGlass(uv, input.positionWS, input.normalWS, input.tangentWS, s)
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    Fallback "Universal Render Pipeline/Lit"
}
