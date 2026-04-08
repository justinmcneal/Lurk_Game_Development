Shader "UI/CCTVGlitch"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _GlitchIntensity ("Glitch Intensity", Range(0, 1)) = 0.1
        _ScanlineIntensity ("Scanline Intensity", Range(0, 1)) = 0.2
        _NoiseIntensity ("Noise Intensity", Range(0, 1)) = 0.1
        _TimeOffset ("Time", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
            };

            sampler2D _MainTex;
            float _GlitchIntensity;
            float _ScanlineIntensity;
            float _NoiseIntensity;
            float _TimeOffset;

            // Hash function for noise
            float hash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            // Value noise
            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float a = hash(i);
                float b = hash(i + float2(1.0, 0.0));
                float c = hash(i + float2(0.0, 1.0));
                float d = hash(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float time = _TimeOffset;

                // Scanlines
                float scanline = sin(uv.y * 800.0 + time * 10.0) * 0.5 + 0.5;
                scanline = pow(scanline, 0.8);
                float scanlineEffect = lerp(1.0, scanline, _ScanlineIntensity);

                // Horizontal glitch offset
                float glitchLine = step(0.99 - _GlitchIntensity * 0.5, hash(float2(floor(uv.y * 50.0), floor(time * 20.0))));
                float horizontalOffset = (hash(float2(floor(uv.y * 30.0), floor(time * 15.0))) - 0.5) * _GlitchIntensity * 0.1 * glitchLine;

                // Noise
                float noiseVal = noise(uv * 200.0 + time * 50.0);
                noiseVal = (noiseVal - 0.5) * _NoiseIntensity;

                // Vertical sync distortion (VHS-style)
                float vSyncOffset = sin(time * 2.0 + uv.y * 5.0) * _GlitchIntensity * 0.02;

                // Color separation (chromatic aberration style)
                float chromaOffset = _GlitchIntensity * 0.005;

                // Combine effects
                float2 distortedUV = uv + float2(horizontalOffset + vSyncOffset, 0.0);

                // Base color with slight color separation
                fixed4 col = fixed4(0, 0, 0, 0);

                // Add scanline darkening
                float darkness = (1.0 - scanlineEffect) * _ScanlineIntensity * 0.5;

                // Add noise
                float noiseAlpha = abs(noiseVal) * 2.0;

                // Glitch flash on strong glitches
                float flashIntensity = glitchLine * _GlitchIntensity * 0.3;

                // Rolling bar effect (like old CRT)
                float rollBar = smoothstep(0.0, 0.1, frac(uv.y - time * 0.1)) * smoothstep(0.2, 0.1, frac(uv.y - time * 0.1));
                rollBar *= _GlitchIntensity * 0.2;

                // Final alpha combines all effects
                float finalAlpha = darkness + noiseAlpha + flashIntensity + rollBar;
                finalAlpha = saturate(finalAlpha);

                // Output dark overlay with effects
                col = fixed4(noiseVal * 0.5 + 0.1, noiseVal * 0.5 + 0.1, noiseVal * 0.5 + 0.12, finalAlpha);

                // Add slight color tint during glitches
                col.rgb += fixed3(0.0, 0.02, 0.03) * _GlitchIntensity;

                return col;
            }
            ENDCG
        }
    }
}
