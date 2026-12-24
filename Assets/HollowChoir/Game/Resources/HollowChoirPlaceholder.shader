// สีจากจุดของ mesh ไม่มีแสง กำแพงที่บังตัวละครจะโปร่งเป็นลายจุดรอบตัว
Shader "Hollow Choir/Placeholder"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            // xyz = กลางตัวละคร, w = รัศมีของวงที่มองทะลุได้ (0 = ปิด)
            float4 _HollowPlayer;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                // xy = ระยะบนจอจากตัวละคร, z = อยู่ใกล้กล้องกว่าตัวละครเท่าไร วัดตามพื้น
                float3 offset : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 fromPlayer = mul(unity_ObjectToWorld, v.vertex).xyz - _HollowPlayer.xyz;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.offset.xy = mul((float3x3)UNITY_MATRIX_V, fromPlayer).xy;
                o.offset.z = dot(fromPlayer.xz, normalize(UNITY_MATRIX_V[2].xz));
                return o;
            }

            static const float Dither[16] =
            {
                0.5, 8.5, 2.5, 10.5,
                12.5, 4.5, 14.5, 6.5,
                3.5, 11.5, 1.5, 9.5,
                15.5, 7.5, 13.5, 5.5
            };

            fixed4 frag(v2f i) : SV_Target
            {
                float nearPlayer = 1 - smoothstep(_HollowPlayer.w * 0.7, _HollowPlayer.w + 0.0001, length(i.offset.xy));
                float hidden = i.color.a * nearPlayer * smoothstep(0, 0.3, i.offset.z) * 0.9;
                uint2 pixel = (uint2)i.pos.xy % 4;
                clip(Dither[pixel.y * 4 + pixel.x] / 16 - hidden);

                fixed3 color = i.color.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                color = GammaToLinearSpace(color);
                #endif
                return fixed4(color, 1);
            }
            ENDCG
        }
    }
}
