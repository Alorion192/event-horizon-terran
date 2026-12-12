Shader "EventHorizon/Volcanic Ground Crater"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _TerrainMap ("Volcanic surface", 2D) = "black" {}
        [HideInInspector] _RockDetail ("Rock grain", 2D) = "gray" {}
        [HideInInspector] _RockTint ("Rock tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _SulfurTerrain ("Sulfur terrain", Float) = 0
        [HideInInspector] _SulfurRim ("Sulfur deposits", Float) = 0
        [HideInInspector] _SulfurShape ("Sulfur crater shape", Float) = 0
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
            #include "../../TerranBiomes/Shaders/VolcanicGroundColor.cginc"

            sampler2D _TerrainMap;
            sampler2D _RockDetail;
            float4 _TerrainUV;
            half4 _RockTint;
            half _SulfurTerrain;
            half _SulfurRim;
            half _SulfurShape;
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
                bool sulfur = _SulfurTerrain > 0.5h;
                half3 rock = ShadeVolcanicRock(terrain.rgb, coarse, fine, _RockTint.rgb, sulfur);
                if (!sulfur)
                    rock += half3(0.059h, 0.013h, 0.003h) * smoothstep(0.32h, 0.54h, magma);

                float2 bowl = (input.local - float2(0.018, -0.035)) * float2(1.0, 1.19);
                float bowlRadius = _CraterRadius;
                half sharedLip = 0.0h;
                bool silted = _SulfurShape > 1.5h;
                if (silted)
                {
                    bowl *= float2(0.91, 1.29);
                }
                else if (_SulfurShape > 0.5h)
                {
                    float2 mainBowl = bowl - float2(-0.19, 0.08);
                    float2 smallBowl = bowl - float2(0.36, -0.10);
                    float mainRadius = _CraterRadius * 0.77;
                    float smallRadius = _CraterRadius * 0.58;
                    float mainDistance = length(mainBowl) / mainRadius;
                    float smallDistance = length(smallBowl) / smallRadius;
                    half nearRims = 1.0h - smoothstep(0.10h, 0.48h, max(abs(mainDistance - 0.97), abs(smallDistance - 0.97)));
                    sharedLip = nearRims * (1.0h - smoothstep(0.03h, 0.27h, abs(mainDistance - smallDistance)));
                    bool main = mainDistance < smallDistance;
                    bowl = main ? mainBowl : smallBowl;
                    bowlRadius = main ? mainRadius : smallRadius;
                }
                float angle = atan2(bowl.y + 0.0001, bowl.x);
                half phase = input.lighting.z;
                half roughness = tex2D(_RockDetail, input.local * 0.56 + float2(phase * 0.12, -phase * 0.08)).g;
                half cleft = sin(angle * 7.0 + phase) * 0.070h + sin(angle * 13.0 - phase * 0.80h) * 0.034h;
                half outline = 1.0h + sin(angle * 3.0 - phase) * 0.090h + cleft + (roughness - 0.20h) * 0.17h;
                float radius = length(bowl) / (bowlRadius * outline);

                half depression = 1.0h - smoothstep(0.26h, 0.69h, radius);
                half innerWall = smoothstep(0.43h, 0.72h, radius) * (1.0h - smoothstep(0.86h, 0.97h, radius));
                half lip = smoothstep(0.84h, 0.95h, radius) * (1.0h - smoothstep(1.00h, 1.09h, radius));
                half outerWall = smoothstep(0.98h, 1.05h, radius) * (1.0h - smoothstep(1.12h, 1.31h, radius));
                half apron = smoothstep(1.05h, 1.17h, radius) * (1.0h - smoothstep(1.32h, 1.62h, radius));
                half breach = smoothstep(0.48h, 0.98h, cos(angle - phase - 0.55h));
                half rimHeight = (1.0h - breach * 0.75h) * saturate(0.87h + 2.8h * cleft);
                if (silted)
                    rimHeight *= 0.54h + 0.21h * smoothstep(-0.35h, 0.63h, bowl.y);
                half incident = dot(bowl * rsqrt(max(dot(bowl, bowl), 1e-6)), input.lighting.xy);
                half grit = smoothstep(0.12h, 0.38h, roughness * 0.57h + grain * 0.43h);
                half wallSun = smoothstep(-0.02h, 0.82h, -incident) * innerWall;
                half wallShadow = smoothstep(0.02h, 0.80h, incident) * innerWall;
                half chippedRock = rimHeight * (lip * (0.57h + grit * 0.43h) * (0.76h + incident * 0.21h)
                    + wallSun * (0.53h + grit * 0.42h));
                half looseRock = apron * grit * (0.45h + cleft * 2.7h);
                half outerShadow = outerWall * rimHeight * smoothstep(-0.2h, 0.90h, -incident);

                chippedRock += sharedLip * (0.09h + 0.22h * grit);
                rock *= 1.0h - depression * (0.31h - 0.15h * grit) - wallShadow * rimHeight * 0.51h
                    - outerShadow * 0.27h - apron * 0.07h;
                rock += half3(0.275h, 0.212h, 0.165h) * chippedRock + half3(0.105h, 0.071h, 0.047h) * looseRock;
                if (_SulfurRim > 0.5h)
                {
                    half grains = smoothstep(0.08h, 0.25h, roughness * 0.72h + grain * 0.28h);
                    half deposits = rimHeight * (lip * 0.96h + innerWall * 0.40h + apron * 0.16h) * (0.30h + 0.70h * grains);
                    deposits += depression * smoothstep(0.19h, 0.30h, grain) * 0.25h;
                    half mineralLight = saturate(0.34h + 0.61h * grains + 0.26h * incident);
                    half3 sulfurCrust = lerp(half3(0.30h, 0.25h, 0.12h), half3(0.81h, 0.73h, 0.37h), mineralLight);
                    rock = lerp(rock, sulfurCrust, saturate(deposits));
                    if (silted)
                    {
                        half dustBank = 1.0h - smoothstep(-0.10h, 0.15h, bowl.y + bowl.x * 0.30h + roughness * 0.27h);
                        half dust = dustBank * (1.0h - smoothstep(0.70h, 1.15h, radius));
                        rock = lerp(rock, lerp(rock, sulfurCrust, 0.61h), dust * (0.38h + 0.56h * grains));
                    }
                }
                half coverage = dry * (1.0h - smoothstep(1.35h, 1.62h, radius))
                    * (1.0h - smoothstep(0.80h, 0.97h, length(input.local)));
                return half4(rock * coverage, coverage);
            }
            ENDCG
        }
    }
}
