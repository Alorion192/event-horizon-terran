Shader "EventHorizon/Volcanic Ground Crater"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _TerrainMap ("Volcanic surface", 2D) = "black" {}
        [HideInInspector] _RockDetail ("Rock grain", 2D) = "gray" {}
        [HideInInspector] _RockTint ("Rock tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _TerrainUV ("World to volcanic UV", Vector) = (1, 1, 0, 0)
        _CraterRadius ("Crater radius", Range(0.2, 0.65)) = 0.39
    }

    SubShader
    {
        Tags { "Queue" = "Transparent-20" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha, Zero One

        Pass
        {
            CGPROGRAM
            #pragma vertex CraterVertex
            #pragma fragment CraterFragment
            #pragma target 2.5
            #include "UnityCG.cginc"

            sampler2D _TerrainMap;
            sampler2D _RockDetail;
            float4 _TerrainUV;
            half4 _RockTint;
            half _CraterRadius;

            struct CraterVaryings
            {
                float4 position : SV_POSITION;
                float2 terrainUV : TEXCOORD0;
                float2 local : TEXCOORD1;
                half3 lighting : TEXCOORD2;
            };

            CraterVaryings CraterVertex(appdata_base input)
            {
                CraterVaryings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.local = input.vertex.xy * 2.0;
                float2 world = mul(unity_ObjectToWorld, input.vertex).xy;
                output.terrainUV = world * _TerrainUV.xy + _TerrainUV.zw;
                // The existing random rotation also varies the broken lip independently of the world wrap.
                half2 axis = normalize(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)).xy);
                half2 light = half2(-0.55h, 0.83h);
                output.lighting = half3(dot(light, axis), dot(light, half2(-axis.y, axis.x)), dot(axis, half2(3.2h, 4.7h)));
                return output;
            }

            half4 CraterFragment(CraterVaryings input) : SV_Target
            {
                // Match the lava shader's edge so this decal only shades the exposed rock.
                half4 terrain = tex2D(_TerrainMap, input.terrainUV);
                half3 coarse = tex2D(_RockDetail, input.terrainUV * 3.0).rgb;
                half3 fine = tex2D(_RockDetail, input.terrainUV.yx * 7.0 + float2(0.29, 0.64)).rgb;
                const half3 luminance = half3(0.25h, 0.60h, 0.15h);
                half grain = dot(fine, luminance);
                half magma = terrain.a + (min(grain, 0.54h) - 0.17h) * 0.40h;
                half dry = 1.0h - smoothstep(0.37h, 0.445h, magma);
                half3 crust = lerp(coarse, fine, 0.32h) * (0.40h + 3.35h * dot(terrain.rgb, luminance));
                half3 rock = lerp(terrain.rgb, crust, 0.77h) * _RockTint.rgb;
                rock += half3(0.059h, 0.013h, 0.003h) * smoothstep(0.32h, 0.54h, magma);

                float2 bowl = (input.local - float2(0.018, -0.035)) * float2(1.0, 1.19);
                float angle = atan2(bowl.y + 0.0001, bowl.x);
                half phase = input.lighting.z;
                half roughness = tex2D(_RockDetail, input.local * 0.56 + float2(phase * 0.12, -phase * 0.08)).g;
                half cleft = sin(angle * 7.0 + phase) * 0.070h + sin(angle * 13.0 - phase * 0.80h) * 0.034h;
                half outline = 1.0h + sin(angle * 3.0 - phase) * 0.090h + cleft + (roughness - 0.20h) * 0.17h;
                float radius = length(bowl) / (_CraterRadius * outline);

                half depression = 1.0h - smoothstep(0.26h, 0.69h, radius);
                half innerWall = smoothstep(0.43h, 0.72h, radius) * (1.0h - smoothstep(0.86h, 0.97h, radius));
                half lip = smoothstep(0.84h, 0.95h, radius) * (1.0h - smoothstep(1.00h, 1.09h, radius));
                half outerWall = smoothstep(0.98h, 1.05h, radius) * (1.0h - smoothstep(1.12h, 1.31h, radius));
                half apron = smoothstep(1.05h, 1.17h, radius) * (1.0h - smoothstep(1.32h, 1.62h, radius));
                half breach = smoothstep(0.48h, 0.98h, cos(angle - phase - 0.55h));
                half rimHeight = (1.0h - breach * 0.75h) * saturate(0.87h + 2.8h * cleft);
                half incident = dot(bowl * rsqrt(max(dot(bowl, bowl), 1e-6)), input.lighting.xy);
                half grit = smoothstep(0.12h, 0.38h, roughness * 0.57h + grain * 0.43h);
                half wallSun = smoothstep(-0.02h, 0.82h, -incident) * innerWall;
                half wallShadow = smoothstep(0.02h, 0.80h, incident) * innerWall;
                half chippedRock = rimHeight * (lip * (0.57h + grit * 0.43h) * (0.76h + incident * 0.21h)
                    + wallSun * (0.53h + grit * 0.42h));
                half looseRock = apron * grit * (0.45h + cleft * 2.7h);
                half outerShadow = outerWall * rimHeight * smoothstep(-0.2h, 0.90h, -incident);

                rock *= 1.0h - depression * (0.31h - 0.15h * grit) - wallShadow * rimHeight * 0.51h
                    - outerShadow * 0.27h - apron * 0.07h;
                rock += half3(0.275h, 0.212h, 0.165h) * chippedRock + half3(0.105h, 0.071h, 0.047h) * looseRock;
                half coverage = dry * (1.0h - smoothstep(1.35h, 1.62h, radius))
                    * (1.0h - smoothstep(0.80h, 0.97h, length(input.local)));
                return half4(rock * coverage, coverage);
            }
            ENDCG
        }
    }
}
