// PlaneWar · 发光混合精灵 Shader（Phase 10）
// 用途：敌人子弹的「发光能量弹」外观——用加色混合（Additive）让子弹在深色背景上
//       像灯一样发亮，弹体颜色越亮越醒目，彻底解决「敌弹太小太暗、分辨不清」的问题。
// 原理：Blend One One 把源像素 RGB 直接累加到目标（加色发光）；
//       ZTest Always 保证发光弹不被 3D 环境（树/岩石）深度遮挡，与 SpriteDepthAlways 一致。
Shader "PlaneWar/SpriteAdditive"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest Always
        Blend One One          // 加色发光：src.rgb + dst.rgb

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, IN.texcoord) * IN.color;
                c.rgb *= c.a;   // 预乘 alpha：加色混合下中心亮、边缘淡
                return c;
            }
            ENDCG
        }
    }

    Fallback "Sprites/Default"
}
