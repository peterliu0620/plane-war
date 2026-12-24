// PlaneWar · 战斗实体专用精灵 Shader（Phase 9）
// 目的：在 3D 纵深战场里，让玩家/敌人/子弹这些 Transparent 精灵
//       永远绘制在 3D 环境（Opaque 树/岩石/山）前面，不再被深度缓冲遮挡。
// 原理：把 ZTest 从默认的 LEqual 改为 Always —— 不看深度缓冲，无条件通过深度测试，
//       因此即使有 Opaque 物体挡在前面，精灵也会被画出来（弹幕游戏的标准做法）。
Shader "PlaneWar/SpriteDepthAlways"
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
        Blend One OneMinusSrcAlpha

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
                c.rgb *= c.a;   // 预乘 alpha，与 Sprites/Default 一致
                return c;
            }
            ENDCG
        }
    }

    Fallback "Sprites/Default"
}
