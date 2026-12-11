Shader "EventHorizon/Terran Meteorite Snow"
{
    Properties
    {
        _Color ("Rock Tint", Color) = (1, 1, 1, 1)
        _MainTex ("Rock", 2D) = "white" {}
        _SnowAmount ("Snow Amount", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Lambert vertex:ReadRockHeight
        #pragma target 2.5

        sampler2D _MainTex;
        fixed4 _Color;
        half _SnowAmount;

        struct Input
        {
            float2 uv_MainTex;
            float rockHeight;
        };

        void ReadRockHeight(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.rockHeight = -v.vertex.z;
        }

        float FrostHash(float2 p)
        {
            p = frac(p * float2(0.1031, 0.11369));
            p += dot(p, p.yx + 19.19);
            return frac(p.x * p.y);
        }

        half FrostNoise(float2 p)
        {
            float2 cell = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float bottom = lerp(FrostHash(cell), FrostHash(cell + float2(1, 0)), f.x);
            float top = lerp(FrostHash(cell + float2(0, 1)), FrostHash(cell + 1.0), f.x);
            return lerp(bottom, top, f.y);
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 rock = tex2D(_MainTex, IN.uv_MainTex);
            half grain = dot(rock.rgb, half3(0.2126h, 0.7152h, 0.0722h));
            // Patches climb the lower faces by different amounts. The crest stays exposed.
            half drift = FrostNoise(IN.uv_MainTex * 8.0 + float2(12.7, 17.3));
            half detail = (grain - 0.5h) * 0.34h;
            half patch = smoothstep(0.40h, 0.70h, drift + detail);
            half reach = lerp(0.060h, 0.138h, drift);
            half edge = 1.0h - smoothstep(reach * 0.35h, reach, IN.rockHeight);
            half dust = lerp(0.88h, 1.34h, smoothstep(0.32h, 0.66h, grain));
            half cover = saturate(_SnowAmount * patch * edge * dust);
            half3 snow = half3(0.88h, 0.91h, 0.89h) * lerp(0.78h, 1.0h, grain);

            o.Albedo = lerp(rock.rgb * _Color.rgb, snow, cover);
            o.Alpha = rock.a * _Color.a;
        }
        ENDCG
    }
    Fallback "Legacy Shaders/Diffuse"
}
