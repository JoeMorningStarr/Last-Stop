Shader "LastStop/Menu Cutout"
{
    Properties { [PerRendererData] _MainTex ("Texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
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

            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            sampler2D _MainTex;

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                fixed4 pixel = tex2D(_MainTex, input.uv);
                half white = min(pixel.r, min(pixel.g, pixel.b));
                half opacity = 1.0h - smoothstep(0.77h, 0.985h, white);
                pixel.rgb = saturate((pixel.rgb - (1.0h - opacity)) / max(0.04h, opacity));
                pixel.a *= opacity;
                return pixel * input.color;
            }
            ENDCG
        }
    }
}

