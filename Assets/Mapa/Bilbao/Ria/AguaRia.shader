// Agua de la ria (version Built-in para VRChat; la original era de URP). Lamina opaca (debajo no hay
// nada) con ondas animadas, reflejo del cielo, brillo del sol y sombras. Barata: 3 lecturas de una
// textura de normales pequena (AguaOndas), sin transparencia ni texturas de profundidad.
// Mismas propiedades que la de URP, asi el material AguaRia.mat sirve tal cual.
Shader "NoloSeNiyo/Agua Ria"
{
    Properties
    {
        _ColorAgua ("Color del agua", Color) = (0.13, 0.22, 0.19, 1)
        _ColorHondo ("Color mirando hacia abajo", Color) = (0.05, 0.10, 0.09, 1)
        [NoScaleOffset] _Ondas ("Ondas (normales)", 2D) = "bump" {}
        _Escala ("Tamano de las ondas (m)", Float) = 7
        _Velocidad ("Velocidad de las ondas", Float) = 1
        _Fuerza ("Fuerza de las ondas", Range(0, 2)) = 0.45
        _Reflejo ("Reflejo del cielo", Range(0, 1)) = 0.9
        _Brillo ("Brillo del sol", Range(0, 4)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "FORWARD"
            Tags { "LightMode" = "ForwardBase" }

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            half4 _ColorAgua;
            half4 _ColorHondo;
            float _Escala;
            float _Velocidad;
            half _Fuerza;
            half _Reflejo;
            half _Brillo;
            sampler2D _Ondas;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                UNITY_FOG_COORDS(1)
                SHADOW_COORDS(2)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                TRANSFER_SHADOW(o);
                return o;
            }

            half2 Onda(float2 uv)
            {
                return tex2D(_Ondas, uv).xy * 2.0 - 1.0;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 pos = i.worldPos;
                float t = _Time.y * _Velocidad;
                float escala = max(_Escala, 0.1);

                // Tres capas de ondas que se cruzan a distinta escala y direccion.
                float2 p0 = pos.xz / escala;
                float2 p1 = float2(0.8 * pos.x - 0.6 * pos.z, 0.6 * pos.x + 0.8 * pos.z) / (escala * 0.43);
                float2 p2 = pos.xz / (escala * 3.7);
                half2 inclinacion = Onda(p0 + float2(0.031, 0.047) * t)
                                  + Onda(p1 + float2(-0.061, 0.029) * t) * 0.7
                                  + Onda(p2 + float2(0.012, -0.017) * t) * 0.8;

                float distancia = distance(_WorldSpaceCameraPos, pos);
                half fuerza = _Fuerza * lerp(1.0, 0.4, saturate(distancia / 700.0));   // lejos, mas calma
                half3 n = normalize(half3(inclinacion.x * fuerza, 1.0, inclinacion.y * fuerza));

                half3 v = normalize(UnityWorldSpaceViewDir(pos));
                half nv = saturate(dot(n, v));
                half fresnel = 0.02 + 0.98 * pow(1.0 - nv, 5.0);

                half3 r = reflect(-v, n);
                r.y = abs(r.y);                                   // nunca refleja "el suelo" del cielo
                half mip = 0.04 * (1.7 - 0.7 * 0.04) * UNITY_SPECCUBE_LOD_STEPS;
                half3 cielo = DecodeHDR(UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, r, mip), unity_SpecCube0_HDR);

                half3 dirSol = normalize(_WorldSpaceLightPos0.xyz);
                half sombra = SHADOW_ATTENUATION(i);
                half3 luz = _LightColor0.rgb * (saturate(dirSol.y) * lerp(0.35, 1.0, sombra));
                half3 ambiente = ShadeSH9(half4(0.0, 1.0, 0.0, 1.0));
                half3 cuerpo = lerp(_ColorHondo.rgb, _ColorAgua.rgb, saturate(1.0 - nv * nv)) * (ambiente + luz * 0.6);

                half3 h = normalize(dirSol + v);
                half nh = saturate(dot(n, h));
                half3 destello = _LightColor0.rgb * sombra * _Brillo * (pow(nh, 1200.0) * 20.0 + pow(nh, 140.0) * 0.35);

                half4 color = half4(lerp(cuerpo, cielo, saturate(fresnel * _Reflejo)) + destello, 1.0);
                UNITY_APPLY_FOG(i.fogCoord, color);
                return color;
            }
            ENDCG
        }

        // Para salir en la textura de profundidad de la camara (de ahi salen las sombras que recibe).
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vertSombra
            #pragma fragment fragSombra
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct v2fSombra
            {
                V2F_SHADOW_CASTER;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2fSombra vertSombra(appdata_base v)
            {
                v2fSombra o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2fSombra, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 fragSombra(v2fSombra i) : SV_Target
            {
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }

    FallBack Off
}
