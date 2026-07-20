Shader "TrapCollector/UIAlphaOutline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _OutlineColor ("Outline Color", Color) = (1,0.96,0.72,1)
        _OutlineWidth ("Outline Width", Range(0, 12)) = 3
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
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _OutlineColor;
            float _OutlineWidth;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 source = tex2D(_MainTex, i.texcoord) * i.color;
                float2 stepUv = _MainTex_TexelSize.xy * _OutlineWidth;

                fixed outlineAlpha = 0;
                outlineAlpha = max(outlineAlpha, tex2D(_MainTex, i.texcoord + float2( stepUv.x, 0)).a);
                outlineAlpha = max(outlineAlpha, tex2D(_MainTex, i.texcoord + float2(-stepUv.x, 0)).a);
                outlineAlpha = max(outlineAlpha, tex2D(_MainTex, i.texcoord + float2(0,  stepUv.y)).a);
                outlineAlpha = max(outlineAlpha, tex2D(_MainTex, i.texcoord + float2(0, -stepUv.y)).a);
                outlineAlpha = max(outlineAlpha, tex2D(_MainTex, i.texcoord + float2( stepUv.x,  stepUv.y)).a);
                outlineAlpha = max(outlineAlpha, tex2D(_MainTex, i.texcoord + float2(-stepUv.x,  stepUv.y)).a);
                outlineAlpha = max(outlineAlpha, tex2D(_MainTex, i.texcoord + float2( stepUv.x, -stepUv.y)).a);
                outlineAlpha = max(outlineAlpha, tex2D(_MainTex, i.texcoord + float2(-stepUv.x, -stepUv.y)).a);

                fixed outlineOnlyAlpha = saturate(outlineAlpha - source.a);
                fixed4 outline = _OutlineColor;
                outline.a *= outlineOnlyAlpha;

                return lerp(outline, source, source.a);
            }
            ENDCG
        }
    }
}
