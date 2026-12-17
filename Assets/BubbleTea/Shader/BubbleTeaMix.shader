Shader "BubbleTea/BubbleTeaMix"
{
    Properties
    {
        [Header(Colors)]
        _TeaColor ("Tea Color", Color) = (0.20, 0.065, 0.025, 1)
        _MilkColor ("Milk Color", Color) = (0.95, 0.85, 0.68, 1)

        [Header(Mixing)]
        _MilkRatio ("Milk Ratio", Range(0, 1)) = 0
        _MixAmount ("Mix Amount", Range(0, 1)) = 0
        _SwirlScale ("Swirl Scale", Range(1, 30)) = 6
        _SwirlStrength ("Swirl Strength", Range(0, 1)) = 0.8
        _FlowSpeed ("Flow Speed", Range(0, 1)) = 0.15
        _Layering ("Milk Layering", Range(0, 1)) = 0.3
        _CupHeight ("Cup Height (m)", Float) = 0.15

        [Header(Alpha)]
        _Alpha ("Alpha Multiplier", Range(0, 1)) = 1
        _TeaDensity ("Tea Density", Range(0, 8)) = 1.2
        _MilkDensity ("Milk Density", Range(0, 12)) = 4
        _MinAlpha ("Min Alpha", Range(0, 1)) = 0.3

        [Header(Surface)]
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.25
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
    }

    SubShader
    {
        // 液體在杯子裡面，要比杯壁先畫
        Tags
        {
            "Queue"="Transparent-10"
            "RenderType"="Transparent"
            "IgnoreProjector"="True"
        }

        // Pass 1：只寫深度。
        // 讓下一個 Pass 只畫最靠近鏡頭的那一層，
        // 避免封閉 Mesh 的前後表面重複混合造成角度變暗。
        Pass
        {
            Name "DepthPrepass"

            ZWrite On
            ColorMask 0
            Cull Off

            CGPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth

            #include "UnityCG.cginc"

            struct appdataD
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2fD
            {
                float4 pos : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2fD vertDepth(appdataD v)
            {
                v2fD o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2fD, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                o.pos = UnityObjectToClipPos(v.vertex);
                return o;
            }

            fixed4 fragDepth(v2fD i) : SV_Target
            {
                return 0;
            }
            ENDCG
        }

        // Pass 2：上色與透明度
        Pass
        {
            Name "Liquid"

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "UnityCG.cginc"

            fixed4 _TeaColor;
            fixed4 _MilkColor;

            float _MilkRatio;
            float _MixAmount;
            float _SwirlScale;
            float _SwirlStrength;
            float _FlowSpeed;
            float _Layering;
            float _CupHeight;

            float _Alpha;
            float _TeaDensity;
            float _MilkDensity;
            float _MinAlpha;

            float _RimStrength;
            float _RimPower;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 localPos : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float3 viewDir : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                o.pos = UnityObjectToClipPos(v.vertex);

                // 用物件空間座標做 3D 噪聲：
                // 沒有 UV 接縫，而且液面升降時紋路不會跟著伸縮。
                o.localPos = v.vertex.xyz;

                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.viewDir = UnityWorldSpaceViewDir(worldPos);

                return o;
            }

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise3(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = Hash31(i);
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));

                return lerp(
                    lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                    lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y),
                    f.z
                );
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float r = saturate(_MilkRatio);
                float mixAmt = saturate(_MixAmount);

                // k = 還沒混合的程度（1 = 完全分層，0 = 完全均勻）
                float k = 1.0 - smoothstep(0.0, 1.0, mixAmt);

                // ---------- 牛奶濃度場 ----------
                float3 q = i.localPos * (_SwirlScale * 10.0);
                q.y *= 0.6; // 紋路稍微縱向拉長，像牛奶往下拖出的絲

                // 未混合時緩慢流動，混合後靜止
                float t = _Time.y * _FlowSpeed * k;

                // Domain warp：先把座標扭曲，才會有彎曲的旋渦而不是雲霧
                float3 warp = float3(
                    Noise3(q * 0.7 + float3(0.0, t, 3.1)),
                    Noise3(q * 0.7 + float3(7.7, 1.3, t)),
                    Noise3(q * 0.7 + float3(t, 5.2, 9.4))
                ) - 0.5;

                q += warp * (1.0 + 2.5 * _SwirlStrength) * k;

                // 大尺度結構先消失，細絲最後才消失
                float o0 = Noise3(q) - 0.5;
                float o1 = Noise3(q * 2.03 + 11.7) - 0.5;
                float o2 = Noise3(q * 4.11 + 23.1) - 0.5;

                float variation =
                    o0 * 0.60 * k +
                    o1 * 0.30 * pow(k, 0.7) +
                    o2 * 0.15 * pow(k, 0.5);

                // 純茶、純奶不會有紋路
                float mask = saturate(4.0 * r * (1.0 - r));

                // 分層：未混合時牛奶偏上層
                float y01 = saturate(i.localPos.y / max(_CupHeight, 0.001));
                float layer = (y01 - 0.5) * _Layering * 2.0 * k;

                float localMilk = saturate(
                    r + (variation * _SwirlStrength * 2.5 + layer) * mask
                );

                // ---------- 顏色 ----------
                float3 col = lerp(_TeaColor.rgb, _MilkColor.rgb, localMilk);

                float3 N = normalize(i.worldNormal);
                float3 V = normalize(i.viewDir);
                float ndv = saturate(abs(dot(N, V)));

                // 邊緣微亮，增加液體的立體感
                float rim = pow(1.0 - ndv, _RimPower) * _RimStrength;
                col += rim * 0.3;

                // ---------- 動態透明度 ----------
                // 牛奶越濃越不透明；ndv 近似視線穿過液體的厚度
                // （圓柱中央最厚，邊緣最薄）
                float density = lerp(_TeaDensity, _MilkDensity, localMilk);
                float alpha = 1.0 - exp(-density * ndv);
                alpha = saturate(max(alpha, _MinAlpha) * _Alpha);

                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
}