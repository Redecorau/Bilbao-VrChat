// Pared de campo de fuerza para cerrar el mapa (Built-in, VR single pass instanced).
// De lejos no se ve; al acercarse aparece una rejilla de hexagonos azul alrededor del punto mas cercano.
// El dibujo va en metros del mundo, asi que no se estira al alargar o subir la pared.
// _CampoFuerzaEditor (global) solo lo pone la herramienta del editor (Tools > Bilbao > Poner paredes) para ver
// las paredes desde lejos mientras se colocan; en VRChat vale 0.
Shader "Bilbao/Campo de fuerza"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.25, 0.7, 1.8, 1)
        _Lejos ("Empieza a verse a (metros)", Float) = 25
        _Cerca ("Se ve entera a (metros)", Float) = 4
        _Celda ("Tamano de los hexagonos (metros)", Float) = 1.2
        _Opacidad ("Opacidad", Range(0, 1)) = 0.6
        _DeLejos ("Visible de lejos (0 = nada)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" "PreviewType"="Plane" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma target 3.0
            #include "UnityCG.cginc"

            float4 _Color;
            float _Lejos, _Cerca, _Celda, _Opacidad, _DeLejos;
            float _CampoFuerzaEditor;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wpos : TEXCOORD0;
                float3 cam : TEXCOORD1;
                float2 plano : TEXCOORD2;   // x: metros a lo largo de la pared, y: metros hasta el borde de arriba
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz;
                float3 ejeX = unity_ObjectToWorld._m00_m10_m20;
                float altoObjeto = length(unity_ObjectToWorld._m01_m11_m21);
                o.pos = UnityWorldToClipPos(w);
                o.wpos = w;
                o.cam = _WorldSpaceCameraPos;   // por vertice: en VR ya es el del ojo que toca
                o.plano = float2(dot(w, normalize(ejeX)), (0.5 - v.vertex.y) * altoObjeto);
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                // Rejilla de hexagonos en metros
                float2 p = float2(i.plano.x, i.wpos.y) / _Celda;
                const float2 s = float2(1.0, 1.7320508);
                float4 hc = floor(float4(p, p - float2(0.5, 1.0)) / s.xyxy) + 0.5;
                float4 h = float4(p - hc.xy * s, p - (hc.zw + 0.5) * s);
                bool primero = dot(h.xy, h.xy) < dot(h.zw, h.zw);
                float2 gv = primero ? h.xy : h.zw;
                float2 id = primero ? hc.xy : hc.zw + 0.5;
                float2 a = abs(gv);
                float d = max(dot(a, float2(0.5, 0.8660254)), a.x);      // 0 en el centro, 0.5 en el borde
                float aa = fwidth(d) + 1e-4;
                float linea = smoothstep(0.46 - aa, 0.46 + aa, d);

                // Celdas que brillan un poco, cada una a su ritmo
                float azar = frac(sin(dot(id, float2(12.9898, 78.233))) * 43758.5453);
                float brillo = pow(saturate(sin(_Time.y * 1.3 + azar * 6.2831) * 0.5 + 0.5), 6);
                float relleno = 0.05 + 0.22 * brillo;

                // Bandas que suben despacio
                float banda = pow(saturate(sin(i.wpos.y * 0.5 - _Time.y * 1.6)), 16);

                // Aparece al acercarse
                float dist = distance(i.wpos, i.cam);
                float vis = 1.0 - smoothstep(_Cerca, _Lejos, dist);
                vis = max(vis * vis, max(_DeLejos, _CampoFuerzaEditor * 0.6));

                // Se difumina en los ultimos metros de arriba
                float arriba = saturate(i.plano.y / 4.0);

                float k = (linea * 0.9 + relleno + banda * (0.15 + 0.6 * linea)) * vis * arriba;
                return float4(_Color.rgb * k, saturate(k * _Opacidad));
            }
            ENDCG
        }
    }
    Fallback Off
}
