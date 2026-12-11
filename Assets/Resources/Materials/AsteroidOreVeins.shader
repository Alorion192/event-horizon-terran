Shader "EventHorizon/Asteroid Belt Rock"
{
    Properties
    {
        _Color ("Rock Tint", Color) = (1, 1, 1, 1)
        _MainTex ("Rock", 2D) = "white" {}
        [HideInInspector] _OrePhase ("Vein Phase", Vector) = (0, 0, 0, 0)
        [HideInInspector] _RockRadius ("Rock Radius", Float) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Lambert vertex:ReadRockPosition noforwardadd
        #pragma target 2.5
        #pragma multi_compile_local __ BELT_ORE

        sampler2D _MainTex;
        fixed4 _Color;
        float4 _OrePhase;
        float _RockRadius;

        struct Input
        {
            float2 uv_MainTex;
            float3 rockPosition;
            float3 worldNormal;
        };

        void ReadRockPosition(inout appdata_full vertex, out Input output)
        {
            UNITY_INITIALIZE_OUTPUT(Input, output);
            output.rockPosition = vertex.vertex.xyz / _RockRadius;
        }

        #ifdef BELT_ORE
        float OreHash(float3 p)
        {
            p = frac(p * float3(0.1031, 0.11369, 0.13787));
            p += dot(p, p.yzx + 19.19);
            return frac((p.x + p.y) * p.z);
        }

        float OreNoise(float3 p)
        {
            float3 cell = floor(p);
            float3 weight = frac(p);
            weight = weight * weight * (3.0 - 2.0 * weight);
            float lower = lerp(lerp(OreHash(cell), OreHash(cell + float3(1, 0, 0)), weight.x),
                lerp(OreHash(cell + float3(0, 1, 0)), OreHash(cell + float3(1, 1, 0)), weight.x), weight.y);
            float upper = lerp(lerp(OreHash(cell + float3(0, 0, 1)), OreHash(cell + float3(1, 0, 1)), weight.x),
                lerp(OreHash(cell + float3(0, 1, 1)), OreHash(cell + float3(1, 1, 1)), weight.x), weight.y);
            return lerp(lower, upper, weight.z);
        }
        #endif

        void surf(Input input, inout SurfaceOutput output)
        {
            half3 rock = tex2D(_MainTex, input.uv_MainTex).rgb * _Color.rgb;
            // A shaded edge over bright dust and reflected light over dark sky keep the rock readable.
            half3 viewNormal = mul((float3x3)UNITY_MATRIX_V, normalize(input.worldNormal));
            half facing = saturate(viewNormal.z);
            half edgeShade = 1.0h - smoothstep(0.06h, 0.32h, facing);
            half reflection = smoothstep(0.08h, 0.30h, facing) * (1.0h - smoothstep(0.35h, 0.68h, facing));
            half lightSide = saturate(dot(viewNormal.xy, half2(-0.54h, 0.78h)) * 0.5h + 0.5h);
            rock *= 1.0h - edgeShade * 0.42h;
            output.Albedo = rock;
            output.Emission = half3(0.43h, 0.39h, 0.33h) * reflection * lerp(0.095h, 0.33h, lightSide);
            output.Alpha = 1.0h;

            #ifdef BELT_ORE
            float3 p = input.rockPosition;
            float bend = OreNoise(p * 3.8 + _OrePhase.xyz);
            float grain = OreNoise(p * 17.0 + _OrePhase.zxy + 7.7);

            // The veins run through the rock in object space, so they turn with it and cross UV seams.
            float seam = dot(p, float3(0.77, -0.46, 0.38)) + (bend - 0.5) * 0.47 + (grain - 0.5) * 0.08 - _OrePhase.w;
            float along = dot(p, float3(0.68, 0.59, -0.29)) + (bend - 0.5) * 0.18;
            float fork = seam + max(0.0, along + 0.03) * 0.62;
            float width = lerp(0.041, 0.088, grain);
            float mainDistance = abs(seam);
            float forkDistance = abs(fork);
            half coreCover = 1.0h - smoothstep(width * 0.50, width * 1.14, mainDistance);
            half forkCover = (1.0h - smoothstep(width * 0.35, width * 0.75, forkDistance)) * smoothstep(0.0, 0.22, along);
            // A second seam crosses a different face so deposits stay visible from more angles.
            float crossSeam = abs(dot(p, float3(-0.25, 0.58, 0.77)) + (bend - 0.5) * 0.32 + (grain - 0.5) * 0.07 + 0.17);
            half crossCover = (1.0h - smoothstep(width * 0.38, width * 0.82, crossSeam)) * smoothstep(0.27h, 0.63h, grain);
            half cover = max(max(coreCover, forkCover * 0.92h), crossCover * 0.80h);
            half fracture = 1.0h - smoothstep(width * 0.69, width * 1.70, min(mainDistance, forkDistance));

            half crystal = OreHash(floor(p * 38.0 + _OrePhase.yzx));
            half flecks = smoothstep(0.38h, 0.75h, grain * 0.72h + crystal * 0.28h);
            half3 ore = lerp(half3(0.55h, 0.39h, 0.20h), half3(0.97h, 0.85h, 0.57h), flecks);
            output.Albedo = lerp(rock * (1.0h - 0.38h * fracture), ore, cover);
            output.Emission += ore * cover * lerp(0.035h, 0.15h, flecks);
            #endif
        }
        ENDCG
    }

    Fallback "Legacy Shaders/Diffuse"
}
