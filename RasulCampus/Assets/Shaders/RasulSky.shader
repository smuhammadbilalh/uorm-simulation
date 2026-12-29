// Sky: haze that meets the fog exactly, blue overhead, sun, drifting cloud, stars and moon. DayNight sets every value.
// Kit.SkyShader = false goes back to Unity's Skybox/Panoramic with a generated picture.
Shader "Rasul/Sky"
{
    Properties
    {
        [NoScaleOffset] _Clouds("Cloud noise", 2D) = "black" {}
        _Zenith("Overhead", Color) = (0.1,0.25,0.6,1)
        _CloudLit("Cloud", Color) = (1,1,1,1)
        _SunColor("Sun", Color) = (1,0.9,0.7,1)
        _SunDir("Direction to the sun", Vector) = (0,1,0,0)
        _MoonDir("Direction to the moon", Vector) = (0,1,0,0)
        _Night("Night", Float) = 0
        _CloudCover("Cloud cover", Float) = 0.45
        [NoScaleOffset] _Day("Photographed clear sky", 2D) = "black" {}
        [NoScaleOffset] _Dusk("Photographed evening sky", 2D) = "black" {}
        _SunAt("Sun, also just below the horizon", Vector) = (0,1,0,0)
        _Photo("Share of the photographs", Float) = 0
        _Evening("Evening share", Float) = 0
        _HasPhoto("Photographs present", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds); TEXTURE2D(_Day); SAMPLER(sampler_Day); TEXTURE2D(_Dusk);
            CBUFFER_START(UnityPerMaterial)
            float4 _Zenith, _CloudLit, _SunColor, _SunDir, _MoonDir; float _Night, _CloudCover; float4 _SunAt; float _Photo, _Evening, _HasPhoto;
            CBUFFER_END
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float3 d : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i) { V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.p = TransformObjectToHClip(i.p.xyz); o.d = i.p.xyz; return o; }
            float Rnd(float3 c) { return frac(sin(dot(c, float3(127.1, 311.7, 74.7))) * 43758.5453); }

            /// Reads a photograph so that its sun (at height sun, in radians) stands exactly where ours is. Horizon and zenith stay in place.
            float2 Turn(float3 d, float sun)
            {
                float e = asin(clamp(d.y, 0, 1)), at = max(asin(clamp(_SunAt.y, -1, 1)), 0.06);
                e = e < at ? e * sun / at : sun + (e - at) * (1.5708 - sun) / (1.5708 - at);
                return float2(0.6 + (atan2(d.x, d.z) - atan2(_SunAt.x, _SunAt.z)) * 0.1591549, 0.5 + e * 0.3183099);
            }

            float4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.d); float up = max(d.y, 0), above = smoothstep(0.0, 0.05, d.y);
                float3 haze = unity_FogColor.rgb, c = lerp(haze, _Zenith.rgb, 1 - exp(-up * 3.4));
                float share = _Photo * smoothstep(0.0, 0.14, up);
                [branch] if (share > 0.002)
                {
                    float3 day = min(SAMPLE_TEXTURE2D_LOD(_Day, sampler_Day, Turn(d, 0.3528), 0).rgb, 8) * float3(1.0, 1.15, 1.32), dusk = min(SAMPLE_TEXTURE2D_LOD(_Dusk, sampler_Day, Turn(d, 0.1074), 0).rgb, 10) * float3(0.50, 0.44, 0.42);
                    c = lerp(c, lerp(day, dusk, _Evening), share);
                }
                float s = saturate(dot(d, _SunDir.xyz));
                c += _SunColor.rgb * ((pow(s, 5) * 0.10 + pow(s, 48) * 0.30) * above * (1 - 0.8 * share));
                float2 uv = d.xz / (up + 0.16); float drift = _Time.y * 0.0012;
                float n = SAMPLE_TEXTURE2D_LOD(_Clouds, sampler_Clouds, uv * 0.13 + drift, 0).r * 0.62 + SAMPLE_TEXTURE2D_LOD(_Clouds, sampler_Clouds, uv * 0.41 - drift * 1.7, 0).r * 0.38;
                float cloud = smoothstep(1 - _CloudCover, 1.25 - _CloudCover * 0.6, n) * smoothstep(0.03 - saturate(_CloudCover - 0.7) * 0.4, 0.3, up);
                float3 stars = 0;
                if (_Night > 0.01)
                {
                    float3 g = d * 150, cell = floor(g); float r = Rnd(cell); float3 at = float3(Rnd(cell + 3.1), Rnd(cell + 5.7), Rnd(cell + 9.2)) * 0.6 + 0.2;
                    float dist = length(g - cell - at);
                    stars = step(0.985, r) * smoothstep(0.22, 0.0, dist) * (0.35 + 1.6 * Rnd(cell + 1.3)) * lerp(float3(0.75, 0.85, 1), float3(1, 0.9, 0.75), Rnd(cell + 7.9)) * smoothstep(0.04, 0.35, up);
                    float m = dot(d, _MoonDir.xyz); float3 side = normalize(cross(_MoonDir.xyz, float3(0, 1, 0.01))), top = cross(side, _MoonDir.xyz);
                    float2 q = float2(dot(d, side), dot(d, top)) / 0.021; float rr = dot(q, q), disc = smoothstep(1.0, 0.93, rr) * step(0, m);
                    float3 mn = float3(q, sqrt(saturate(1 - rr))); float seas = SAMPLE_TEXTURE2D_LOD(_Clouds, sampler_Clouds, q * 0.11 + 0.3, 0).r;
                    float face = saturate(dot(mn, normalize(float3(-0.55, 0.25, 0.8))) * 1.6) * (0.65 + 0.5 * smoothstep(0.75, 0.3, seas));
                    stars = lerp(stars, float3(1.25, 1.2, 1.05) * face * 1.6, disc) + float3(0.10, 0.12, 0.17) * (pow(saturate(m), 350) * 1.4 + pow(saturate(m), 24) * 0.25);
                }
                c += stars * _Night * (1 - cloud * 0.9);
                float3 edge = _CloudLit.rgb + _SunColor.rgb * (pow(s, 8) * 0.35);
                c = lerp(c, lerp(haze, edge, saturate(up * 4)) * (0.82 + 0.25 * n), cloud * 0.8);
                float disk = smoothstep(0.99990, 0.99996, s);
                c += _SunColor.rgb * (disk * 24 * (1 - cloud * 0.85) * above);
                return float4(c, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
