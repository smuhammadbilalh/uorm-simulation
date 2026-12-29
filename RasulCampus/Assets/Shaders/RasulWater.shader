// Fountain water. Pool: moving ripples, sky reflection, sun glitter, foam under the jets. Falls (_Falls = 1): thin streaky curtain.
// Ripples are worked out from the distance to _Centre, the middle of the pool in the world.
// Kit.WaterShader = false goes back to plain URP Lit.
Shader "Rasul/Water"
{
    Properties
    {
        [NoScaleOffset] _Macro("World noise", 2D) = "grey" {}
        _BaseColor("Deep colour", Color) = (0.03,0.17,0.19,1)
        _Shallow("Shallow colour", Color) = (0.16,0.42,0.43,1)
        _Falls("Falling curtain", Float) = 0
        _Ring("Jets land at (m)", Float) = 3.4
        _Centre("Middle of the pool", Vector) = (0,0,0,0)
        _ZWrite("Depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_ZWrite]
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Macro); SAMPLER(sampler_Macro);
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Shallow; float4 _Centre; float _Falls, _Ring, _ZWrite;
            CBUFFER_END
            float _RasulRain;
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float3 os : TEXCOORD2; float2 uv : TEXCOORD3; float fog : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i)
            {
                V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ws = TransformObjectToWorld(i.p.xyz); o.os = o.ws - _Centre.xyz; o.n = TransformObjectToWorldNormal(i.n); o.p = TransformWorldToHClip(o.ws); o.uv = i.uv; o.fog = ComputeFogFactor(o.p.z); return o;
            }
            float2 Wave(float2 p, float2 at, float len, float speed, float fade)
            { float2 q = p - at; float d = length(q) + 0.001; return q / d * cos(d * len - _Time.y * speed) * exp(-d * fade); }

            half4 Frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float t = _Time.y; float3 v = GetWorldSpaceNormalizeViewDir(i.ws); float2 screen = GetNormalizedScreenSpaceUV(i.p);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws)); half3 lit = sun.color * sun.shadowAttenuation;
                half3 lamps = 0;
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0; inputData.positionWS = i.ws; inputData.normalizedScreenSpaceUV = screen; uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light one = GetAdditionalLight(lightIndex, i.ws); lamps += one.color * (one.distanceAttenuation * one.shadowAttenuation);
                LIGHT_LOOP_END
                #endif
                half3 white = lit * 0.75 + unity_AmbientSky.rgb * 0.9 + min(lamps * 0.35, 2), c; half a;

                if (_Falls > 0.5)
                {   // threads of water, faster and more broken towards the bottom
                    float2 q = float2(i.uv.x, i.uv.y); half n1 = SAMPLE_TEXTURE2D(_Macro, sampler_Macro, float2(q.x * 0.9, q.y * 0.10 + t * 0.33)).g, n2 = SAMPLE_TEXTURE2D(_Macro, sampler_Macro, float2(q.x * 0.37 + 0.3, q.y * 0.22 + t * 0.55)).g;
                    half thread = smoothstep(0.42, 0.85, n1 * 0.6 + n2 * 0.5); half rim = pow(1 - saturate(abs(dot(normalize(i.n), v))), 2);
                    c = lerp(_Shallow.rgb * white, white, 0.55 + 0.45 * thread); a = saturate(0.10 + thread * 0.60 + rim * 0.20);
                }
                else
                {
                    float2 p = i.os.xz; float r = length(p), jet = abs(r - _Ring);
                    float2 slope = Wave(p, 0, 9, 7, 0.35) * 0.9; float sector = (floor(atan2(p.y, p.x) / 0.7854) + 0.5) * 0.7854;
                    // the two nearest of eight landing places
                    slope += Wave(p, float2(cos(sector), sin(sector)) * _Ring, 17, 11, 0.9) + Wave(p, float2(cos(sector + 0.7854), sin(sector + 0.7854)) * _Ring, 17, 11, 0.9) * 0.5;
                    half4 m1 = SAMPLE_TEXTURE2D(_Macro, sampler_Macro, p * 0.55 + t * float2(0.05, 0.03)), m2 = SAMPLE_TEXTURE2D(_Macro, sampler_Macro, p * 0.83 - t * float2(0.04, 0.06));
                    slope += (m1.rb + m2.br - 1) * 1.3 + (m1.ga + m2.ag - 1) * (0.35 + _RasulRain);
                    float dist = distance(i.ws, _WorldSpaceCameraPos); half3 n = normalize(half3(-slope.x, 11 + dist * 0.15, -slope.y));
                    half fres = 0.02 + 0.98 * pow(1 - saturate(dot(n, v)), 5); half3 ray = reflect(-v, n); ray.y = abs(ray.y);
                    half3 sky = GlossyEnvironmentReflection(ray, i.ws, 0.06, 1, screen);
                    half caustic = pow(saturate(1 - abs(m1.b - m2.g) * 2.2), 5);
                    half3 body = lerp(_BaseColor.rgb, _Shallow.rgb, saturate(0.45 + slope.x * 0.10 + slope.y * 0.10)) * (lit * (0.55 + caustic * 0.8) + unity_AmbientSky.rgb * 0.8 + min(lamps * 0.3, 1.5));
                    half3 h = normalize(sun.direction + v); half glint = pow(saturate(dot(n, h)), 420) * 14;
                    half foam = smoothstep(0.55, 0.95, m1.g * 0.6 + m2.g * 0.5) * saturate(smoothstep(0.75, 0.1, jet) * 0.8 + smoothstep(1.0, 0.2, abs(r - 2.3)) * 0.5);
                    c = lerp(body, sky, fres) + lit * glint; c = lerp(c, white * 0.9, foam); a = 1;
                }
                c = MixFog(c, InitializeInputDataFog(float4(i.ws, 1), i.fog)); return half4(c, a);
            }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Lit"
}
