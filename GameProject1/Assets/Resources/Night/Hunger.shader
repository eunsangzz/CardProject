Shader "CardProject/Hunger"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Desaturate ("Desaturate", Range(0,1)) = 0
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment HungerFrag
            #include "UnitySprites.cginc"
            half _Desaturate;
            fixed4 HungerFrag(v2f input) : SV_Target
            {
                fixed4 c = SpriteFrag(input);
                half gray = dot(c.rgb, half3(.299, .587, .114));
                c.rgb = lerp(c.rgb, gray.xxx, _Desaturate);
                return c;
            }
            ENDCG
        }
    }
}
