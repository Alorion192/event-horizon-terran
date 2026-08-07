Shader "EventHorizon/Terran Procedural Background"
{
    Properties
    {
        _MainTex ("Surface", 2D) = "white" {}
        _DetailTex ("Surface Detail", 2D) = "gray" {}
        _DetailStrength ("Detail Strength", Range(0, 0.25)) = 0.0

        _CloudsTex ("Clouds", 2D) = "white" {}
        _CloudStrength ("Cloud Strength", Range(0, 1)) = 0.0

        _Color ("Color", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
        }

        LOD 150

        CGPROGRAM

        #pragma surface surf Lambert noforwardadd
        #pragma target 2.0

        sampler2D _MainTex;
        sampler2D _DetailTex;
        sampler2D _CloudsTex;

        float4 _DetailTex_ST;
        float4 _CloudsTex_ST;

        fixed4 _Color;

        half _DetailStrength;
        half _CloudStrength;

        struct Input
        {
            float2 uv_MainTex;
        };

        void surf(
            Input IN,
            inout SurfaceOutput o)
        {
            float2 uv =
                IN.uv_MainTex;

            fixed4 surface =
                tex2D(
                    _MainTex,
                    uv);

            fixed detail =
                tex2D(
                    _DetailTex,
                    uv * _DetailTex_ST.xy).r;

            half detailValue =
                (detail - 0.5h) *
                2.0h;

            half detailMultiplier =
                1.0h +
                detailValue *
                _DetailStrength;

            fixed clouds =
                tex2D(
                    _CloudsTex,
                    uv * _CloudsTex_ST.xy).r;

            half cloudMultiplier =
                lerp(
                    1.0h,
                    0.85h + clouds * 0.3h,
                    _CloudStrength);

            o.Albedo =
                surface.rgb *
                detailMultiplier *
                _Color.rgb *
                cloudMultiplier;

            o.Alpha = 1.0h;
        }

        ENDCG
    }

    Fallback "Mobile/VertexLit"
}
