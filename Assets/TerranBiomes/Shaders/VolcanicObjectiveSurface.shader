Shader "EventHorizon/Volcanic Objective Surface"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Basalt detail", 2D) = "gray" {}
    }

    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.5
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            struct Attributes
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                half2 surface : TEXCOORD1;
                fixed4 color : COLOR;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half2 surface : TEXCOORD2;
                half strata : TEXCOORD3;
                fixed4 color : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.normal = UnityObjectToWorldNormal(input.normal);
                output.surface = input.surface;
                output.strata = input.vertex.z * 36.0 + input.vertex.x * 5.0;
                output.color = input.color;
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                half3 grain = tex2D(_MainTex, input.uv).rgb;
                half detail = dot(grain, half3(0.25h, 0.60h, 0.15h));
                half lighting = 0.50h + 0.95h * saturate(dot(normalize(input.normal), half3(-0.49h, 0.53h, -0.69h)));
                half strata = 0.93h + 0.10h * sin(input.strata + detail * 9.0h);
                half3 basalt = (grain * 1.16h + half3(0.026h, 0.027h, 0.026h)) * lighting * strata * input.color.rgb;

                half flow = 0.91h + 0.09h * sin(input.uv.x * 15.0 + input.uv.y * 8.0 + detail * 14.0 - _Time.y * 0.88);
                half heat = smoothstep(0.076h, 0.28h, detail) * flow;
                half3 molten = lerp(half3(0.38h, 0.072h, 0.026h), half3(0.97h, 0.48h, 0.125h), heat);
                half3 surface = lerp(basalt, molten, input.surface.x);
                surface = lerp(surface, half3(0.035h, 0.027h, 0.026h), input.surface.y);
                return fixed4(surface * input.color.a, input.color.a);
            }
            ENDCG
        }
    }
}
