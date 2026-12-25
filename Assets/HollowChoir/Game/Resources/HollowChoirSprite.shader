// ภาพพิกเซลจาก atlas สิ่งที่บังตัวละครโปร่งเป็นลายจุดรอบตัว และทุกอย่างมืดลงตอนกลางคืนยกเว้นไฟในบ้านกับแสงตะเกียง
Shader "Hollow Choir/Sprite"
{
    Properties
    {
        _MainTex ("Atlas", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            // xyz = กลางตัวละคร, w = รัศมีของวงที่มองทะลุได้ (0 = ปิด)
            float4 _HollowPlayer;
            // rgb = แสงตามเวลาในวัน 1 = กลางวัน
            float4 _HollowLight;
            // xyz = ตำแหน่งตะเกียง, w = สว่างออกไปกี่หน่วย (0 = ไม่มีตะเกียง)
            float4 _HollowLantern;
            // rgb = สีของแสงตะเกียง มาจาก camera.json
            float4 _HollowLanternColor;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                // xy = ระยะบนจอจากตัวละคร, z = อยู่หลังตัวละครเท่าไร, w = โปร่งได้หรือไม่
                float4 offset : TEXCOORD1;
                // 0 ถึง 1 = สว่างจากตะเกียงแค่ไหน
                float lantern : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.offset.xyz = world - _HollowPlayer.xyz;
                o.offset.w = v.color.a;
                o.lantern = _HollowLantern.w <= 0 ? 0 : saturate(1 - length(world - _HollowLantern.xyz) / _HollowLantern.w);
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
                fixed4 texel = tex2D(_MainTex, i.uv);
                clip(texel.a - 0.5);

                float nearPlayer = 1 - smoothstep(_HollowPlayer.w * 0.7, _HollowPlayer.w + 0.0001, length(i.offset.xy));
                float hidden = i.offset.w * nearPlayer * step(i.offset.z, 0) * 0.9;
                uint2 pixel = (uint2)i.pos.xy % 4;
                clip(Dither[pixel.y * 4 + pixel.x] / 16 - hidden);

                // ไฟในบ้านมี alpha ต่ำกว่า 1 ใน atlas จึงสว่างเสมอ ส่วนที่เหลือมืดตามเวลาและสว่างขึ้นเมื่ออยู่ใกล้ตะเกียง
                float3 light = texel.a < 0.9 ? float3(1, 1, 1) : saturate(_HollowLight.rgb + i.lantern * _HollowLanternColor.rgb);
                #ifndef UNITY_COLORSPACE_GAMMA
                light = GammaToLinearSpace(light);
                #endif
                return fixed4(texel.rgb * light, 1);
            }
            ENDCG
        }
    }
}
