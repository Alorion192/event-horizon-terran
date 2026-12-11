Shader "EventHorizon/Asteroid Belt Backdrop"
{
    Properties
    {
        _MainTex ("Frost Grain", 2D) = "gray" {}
        _CloudTex ("Cloud Density", 2D) = "black" {}
        [HideInInspector] _ViewSize ("View Size", Vector) = (80, 45, 0, 0)
        [HideInInspector] _BeltCamera ("Camera Position", Vector) = (0, 0, 0, 0)
        [HideInInspector] _BeltTime ("Elapsed Time", Float) = 0
        [HideInInspector] _DustOffsets ("Dust Layer Offsets", Vector) = (0.25, 0.57, 0.72, 0.32)
        [HideInInspector] _DustFarColor ("Distant Dust", Color) = (0.48, 0.40, 0.44, 1)
        [HideInInspector] _DustMiddleColor ("Main Cloud", Color) = (0.67, 0.50, 0.36, 1)
        [HideInInspector] _DustNearColor ("Near Dust", Color) = (0.66, 0.37, 0.30, 1)
        _DustOpacity ("Dust Opacity", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Geometry+8" "RenderType" = "Transparent" }
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex BackdropVertex
            #pragma fragment BackdropFragment
            #pragma target 2.5
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _CloudTex;
            float2 _ViewSize;
            float2 _BeltCamera;
            float _BeltTime;
            float4 _DustOffsets;
            half4 _DustFarColor;
            half4 _DustMiddleColor;
            half4 _DustNearColor;
            half _DustOpacity;

            struct ShapeVertex
            {
                float4 vertex : POSITION;
                half3 normal : NORMAL;
                fixed4 tint : COLOR;
                float2 uv : TEXCOORD0;
                float4 anchor : TEXCOORD1;
                float4 motion : TEXCOORD2;
            };

            struct ShapeFragment
            {
                float4 position : SV_POSITION;
                half3 normal : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half2 surface : TEXCOORD2;
                float3 localPosition : TEXCOORD3;
                float4 dustUV : TEXCOORD4;
                fixed4 tint : COLOR;
            };

            ShapeFragment BackdropVertex(ShapeVertex input)
            {
                ShapeFragment output;
                float2 drift = _BeltTime * input.motion.w * float2(1.0, -0.37);
                float sine, cosine;
                sincos(input.anchor.z + _BeltTime * input.anchor.w, sine, cosine);
                float2x2 turn = float2x2(cosine, -sine, sine, cosine);
                output.uv = input.uv;
                output.surface = input.motion.yz;
                output.tint = input.tint;

                if (input.motion.z > 1.5)
                {
                    // The layers share the view but sample the dust at different depths and velocities.
                    float2 screenPosition = input.vertex.xy * _ViewSize;
                    float2 cloudPosition = screenPosition + _BeltCamera * input.motion.x - drift;
                    float2 farPosition = mul(turn, screenPosition + _BeltCamera * 0.18 + _BeltTime * float2(-0.027, 0.012));
                    float2 nearPosition = mul(turn, screenPosition + _BeltCamera * 0.73 + _BeltTime * float2(0.14, 0.065));
                    nearPosition = float2(nearPosition.x + nearPosition.y * 0.35, nearPosition.y - nearPosition.x * 0.50);
                    output.position = UnityObjectToClipPos(float4(screenPosition, 2.5, 1.0));
                    output.localPosition = float3(mul(turn, cloudPosition) + input.anchor.xy, 0.0);
                    output.dustUV = float4(farPosition * float2(0.0068, 0.0105), nearPosition * float2(0.011, 0.031)) + _DustOffsets;
                    output.normal = half3(0.0h, 0.0h, -1.0h);
                    return output;
                }

                float dustLayer = step(0.5, input.motion.z);
                float2 span = max(lerp(float2(140.0, 92.0), float2(166.0, 112.0), dustLayer), _ViewSize + 26.0);
                // Wrap the center of the whole fragment outside the view, rather than wrapping individual vertices.
                float2 location = (frac(input.anchor.xy + (drift - _BeltCamera * input.motion.x) / span + 0.5) - 0.5) * span;
                float2 projectedPosition = location + mul(turn, input.vertex.xy);
                output.position = UnityObjectToClipPos(float4(projectedPosition, input.vertex.z, 1.0));
                output.normal = half3(mul(turn, input.normal.xy), input.normal.z);
                output.localPosition = input.vertex.xyz;
                output.dustUV = 0.0;
                return output;
            }

            half4 DustCloud(float2 position, float4 dustUV)
            {
                float2 cloudUV = position * float2(0.0102, 0.0147);
                half curlX = tex2D(_CloudTex, cloudUV * 0.81 + float2(0.36, 0.22)).r;
                half curlY = tex2D(_CloudTex, cloudUV * 1.12 + float2(-0.15, 0.57)).r;
                float2 flow = float2(curlX, curlY) - 0.5;
                float2 cloudFold = cloudUV + flow * float2(0.16, 0.19);
                half mass = tex2D(_CloudTex, cloudFold).r;
                float2 filamentUV = float2(cloudFold.x + cloudFold.y * 0.42, cloudFold.y - cloudFold.x * 0.33);
                half filaments = tex2D(_CloudTex, filamentUV * float2(1.46, 2.47) + float2(0.51, 0.28)).r;
                half density = mass * 0.79h + filaments * 0.21h;

                // Preserve the main cloud's openings when the thin layers cross over them.
                half windows = smoothstep(0.25h, 0.53h, mass);
                half volume = smoothstep(0.29h, 0.79h, density);
                half middleOpacity = windows * smoothstep(0.24h, 0.50h, density) * lerp(0.18h, 0.63h, volume) * _DustMiddleColor.a;
                half shadow = tex2D(_CloudTex, cloudFold + float2(-0.024, 0.035)).r;
                half light = smoothstep(-0.14h, 0.23h, mass - shadow + (filaments - 0.5h) * 0.17h);
                half3 middleDust = _DustMiddleColor.rgb * lerp(0.43h, 1.05h, light * 0.72h + volume * 0.28h);
                middleDust *= lerp(0.90h, 1.06h, filaments);

                half farMass = tex2D(_CloudTex, dustUV.xy + flow * 0.08).r;
                half farGrain = tex2D(_CloudTex, dustUV.xy * 1.72 + float2(0.18, 0.54)).r;
                half farCoverage = smoothstep(0.27h, 0.65h, farMass * 0.82h + farGrain * 0.18h);
                half farOpacity = farCoverage * lerp(0.02h, 0.34h, windows) * _DustFarColor.a;
                half3 farDust = _DustFarColor.rgb * lerp(0.45h, 0.97h, farMass) * lerp(0.86h, 1.08h, farGrain);

                half nearFiber = tex2D(_CloudTex, dustUV.zw * float2(1.37, 1.83) + flow * 0.09 + float2(0.61, 0.32)).r;
                half nearMass = tex2D(_CloudTex, dustUV.zw + (float2(nearFiber, curlY) - 0.5) * float2(0.08, 0.15)).r;
                half nearCoverage = smoothstep(0.42h, 0.78h, nearMass * 0.64h + nearFiber * 0.36h);
                half nearOpacity = nearCoverage * lerp(0.016h, 0.40h, windows) * _DustNearColor.a;
                half3 nearDust = _DustNearColor.rgb * lerp(0.54h, 1.04h, nearFiber);

                // Composite back to front and blend the result over the sky once.
                half farWeight = farOpacity * (1.0h - middleOpacity) * (1.0h - nearOpacity);
                half middleWeight = middleOpacity * (1.0h - nearOpacity);
                half opacity = farWeight + middleWeight + nearOpacity;
                half3 dust = farDust * farWeight + middleDust * middleWeight + nearDust * nearOpacity;
                return half4(dust / max(opacity, 0.001h), opacity * _DustOpacity);
            }

            fixed4 BackdropFragment(ShapeFragment input) : SV_Target
            {
                if (input.surface.y > 1.5h)
                    return DustCloud(input.localPosition.xy, input.dustUV);
                if (input.surface.y > 0.5h)
                {
                    half2 quadPosition = input.uv * 2.0 - 1.0;
                    half mote = saturate(1.0h - dot(quadPosition, quadPosition));
                    return fixed4(input.tint.rgb, mote * mote * input.tint.a * _DustOpacity);
                }

                half seed = input.surface.x;
                half3 normal = normalize(input.normal);
                half light = saturate(dot(normal, half3(-0.52h, 0.49h, -0.70h)) * 0.57h + 0.43h);
                float2 iceUV = input.localPosition.xy + input.localPosition.z * float2(0.63, -0.38);
                iceUV = iceUV * 0.33 + float2(seed, seed * 0.73h);
                half grain = tex2D(_MainTex, iceUV).r;
                half bubbles = tex2D(_CloudTex, iceUV * 0.40 + 0.43).r;
                half fault = abs(dot(input.localPosition, half3(0.56h, 0.49h, 0.66h)) +
                    (grain - 0.5h) * 0.15h + (seed - 0.5h) * 0.75h);
                half rime = (1.0h - smoothstep(0.022h, 0.17h, fault)) * smoothstep(0.24h, 0.70h, grain);
                half frost = smoothstep(0.39h, 0.76h, grain * 0.46h + bubbles * 0.54h);
                half glint = pow(saturate(dot(normal, half3(-0.28h, 0.27h, -0.92h))), 9.0h);

                half facet = smoothstep(0.11h, 0.87h, light);
                half3 core = lerp(half3(0.18h, 0.27h, 0.35h), half3(0.40h, 0.55h, 0.63h), facet);
                half scatter = saturate(frost * (0.29h + facet * 0.37h) + rime * 0.41h + glint * 0.09h);
                half3 ice = lerp(core, half3(0.67h, 0.77h, 0.81h), scatter);
                half alpha = input.tint.a * (lerp(0.72h, 0.97h, frost) + rime * 0.08h);
                return fixed4(ice * input.tint.rgb, alpha);
            }
            ENDCG
        }
    }
}
