// Foto recortada (PNG con transparencia) que gira para mirar siempre a la camara, solo alrededor
// del eje vertical, como los arboles de los juegos de N64: nunca se ve de canto ni se inclina.
// Version Built-in para VRChat (la original era de URP); mismas propiedades, asi Estatua.mat sirve tal cual.
// En VR mira al punto medio entre los dos ojos, para que los dos vean la misma foto.
// El pivote del objeto es el pie de la foto; Scale X = ancho, Scale Y = alto. No marcarlo como estatico
// (el static batching junta las mallas y el giro dejaria de funcionar).
Shader "NoloSeNiyo/Billboard Foto"
{
    Properties
    {
        [MainTexture] _BaseMap ("Imagen", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Cutoff ("Recorte de transparencia", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
            "DisableBatching" = "True"
            "IgnoreProjector" = "True"
        }
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _BaseMap;
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_FOG_COORDS(1)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 CamaraCentro()
            {
                #if defined(USING_STEREO_MATRICES)
                    return (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]) * 0.5;
                #else
                    return _WorldSpaceCameraPos;
                #endif
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float4x4 m = unity_ObjectToWorld;
                float3 pivote = float3(m._m03, m._m13, m._m23);
                float escalaX = length(float3(m._m00, m._m10, m._m20));
                float escalaY = length(float3(m._m01, m._m11, m._m21));

                // Direccion horizontal hacia la camara y su perpendicular (la "derecha" de la foto).
                float3 haciaCamara = CamaraCentro() - pivote;
                haciaCamara.y = 0;
                float d = length(haciaCamara);
                float3 delante = d > 1e-4 ? haciaCamara / d : float3(0, 0, -1);
                float3 derecha = float3(-delante.z, 0, delante.x);

                float3 posWS = pivote + derecha * (v.vertex.x * escalaX) + float3(0, v.vertex.y * escalaY, 0);
                o.pos = mul(UNITY_MATRIX_VP, float4(posWS, 1.0));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            // La foto ya trae su luz: se pinta tal cual (sin iluminacion), con la niebla de la escena.
            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 c = tex2D(_BaseMap, i.uv) * _BaseColor;
                clip(c.a - _Cutoff);
                c.a = 1;
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }

    FallBack Off
}
