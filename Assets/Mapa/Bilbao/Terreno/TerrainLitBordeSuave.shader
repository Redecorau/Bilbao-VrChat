// Terreno con el borde de los huecos (la ria) suave. Version Built-in para VRChat del shader de URP del
// proyecto de Unity 6: es el "Nature/Terrain/Standard" de Unity con un unico cambio, el recorte de los
// huecos: en vez de la escalera de casillas del heightmap dibuja una curva suave (B-spline cubica de la
// mascara de huecos con 4 lecturas bilineales, cortada a 0.5), la misma que siguen los muros de la ria.
// La colision sigue usando las casillas.
Shader "NoloSeNiyo/Terrain Lit Borde Suave"
{
    Properties
    {
        // usados por el base map y en tarjetas viejas
        [HideInInspector] _MainTex ("BaseMap (RGB)", 2D) = "white" {}
        [HideInInspector] _Color ("Main Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _TerrainHolesTexture ("Holes Map (RGB)", 2D) = "white" {}
        _HuecosRes ("Resolucion de la mascara de huecos", Float) = 4096
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Geometry-100"
            "RenderType" = "Opaque"
            "TerrainCompatible" = "True"
        }

        CGPROGRAM
        #pragma surface surf Standard vertex:SplatmapVert finalcolor:SplatmapFinalColor finalgbuffer:SplatmapFinalGBuffer addshadow fullforwardshadows
        #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap forwardadd
        #pragma multi_compile_fog
        #pragma target 3.0
        #include "UnityPBSLighting.cginc"

        #pragma multi_compile_local_fragment __ _ALPHATEST_ON
        #pragma multi_compile_local __ _NORMALMAP

        #define TERRAIN_STANDARD_SHADER
        #define TERRAIN_INSTANCED_PERPIXEL_NORMAL
        #define TERRAIN_SURFACE_OUTPUT SurfaceOutputStandard

        // Los huecos los recorta este shader (borde suave) y no el include de Unity (escalera).
        #if defined(_ALPHATEST_ON)
            #define BORDE_SUAVE_HUECOS 1
            #undef _ALPHATEST_ON
        #endif
        #include "TerrainSplatmapCommon.cginc"

        half _Metallic0;
        half _Metallic1;
        half _Metallic2;
        half _Metallic3;

        half _Smoothness0;
        half _Smoothness1;
        half _Smoothness2;
        half _Smoothness3;

        float _HuecosRes;

        #if defined(BORDE_SUAVE_HUECOS)
            #if defined(SHADER_TARGET_SURFACE_ANALYSIS)
                float MascaraHuecos(float2 uv) { return 1.0; }
            #else
                Texture2D _TerrainHolesTexture;
                // Sampler bilineal propio: el de la textura de huecos no tiene por que filtrar.
                SamplerState huecos_linear_clamp_sampler;
                float MascaraHuecos(float2 uv) { return _TerrainHolesTexture.SampleLevel(huecos_linear_clamp_sampler, uv, 0).r; }
            #endif

            // B-spline cubica de la mascara de huecos (1 = suelo, 0 = hueco) con 4 lecturas bilineales
            // (GPU Gems 2, cap. 20). Cortada a 0.5 da un borde curvo, sin la escalera de las casillas.
            float MascaraHuecosSuave(float2 uv)
            {
                float2 res = max(float2(_HuecosRes, _HuecosRes), float2(1.0, 1.0));
                float2 st = uv * res - 0.5;
                float2 i = floor(st);
                float2 f = st - i;
                float2 f2 = f * f;
                float2 f3 = f2 * f;
                float2 w0 = (1.0 - 3.0 * f + 3.0 * f2 - f3) / 6.0;
                float2 w1 = (4.0 - 6.0 * f2 + 3.0 * f3) / 6.0;
                float2 w2 = (1.0 + 3.0 * f + 3.0 * f2 - 3.0 * f3) / 6.0;
                float2 w3 = f3 / 6.0;
                float2 g0 = w0 + w1;
                float2 g1 = w2 + w3;
                float2 p0 = (i - 0.5 + w1 / g0) / res;
                float2 p1 = (i + 1.5 + w3 / g1) / res;
                float a = MascaraHuecos(float2(p0.x, p0.y));
                float b = MascaraHuecos(float2(p1.x, p0.y));
                float c = MascaraHuecos(float2(p0.x, p1.y));
                float d = MascaraHuecos(float2(p1.x, p1.y));
                return g0.y * (g0.x * a + g1.x * b) + g1.y * (g0.x * c + g1.x * d);
            }
        #endif

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            #if defined(BORDE_SUAVE_HUECOS)
                clip(MascaraHuecosSuave(IN.tc.xy) - 0.5);
            #endif
            half4 splat_control;
            half weight;
            fixed4 mixedDiffuse;
            half4 defaultSmoothness = half4(_Smoothness0, _Smoothness1, _Smoothness2, _Smoothness3);
            SplatmapMix(IN, defaultSmoothness, splat_control, weight, mixedDiffuse, o.Normal);
            o.Albedo = mixedDiffuse.rgb;
            o.Alpha = weight;
            o.Smoothness = mixedDiffuse.a;
            o.Metallic = dot(splat_control, half4(_Metallic0, _Metallic1, _Metallic2, _Metallic3));
        }
        ENDCG

        UsePass "Hidden/Nature/Terrain/Utilities/PICKING"
        UsePass "Hidden/Nature/Terrain/Utilities/SELECTION"
    }

    Dependency "AddPassShader"    = "Hidden/TerrainEngine/Splatmap/Standard-AddPass"
    Dependency "BaseMapShader"    = "Hidden/TerrainEngine/Splatmap/Standard-Base"
    Dependency "BaseMapGenShader" = "Hidden/TerrainEngine/Splatmap/Standard-BaseGen"

    Fallback "Nature/Terrain/Diffuse"
}
