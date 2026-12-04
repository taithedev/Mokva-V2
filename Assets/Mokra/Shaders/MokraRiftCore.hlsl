#ifndef MOKRA_RIFT_CORE
#define MOKRA_RIFT_CORE
float RiftHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}
float RiftNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(RiftHash(i), RiftHash(i + float2(1,0)), f.x),
                lerp(RiftHash(i + float2(0,1)), RiftHash(i + 1.0), f.x), f.y);
}
float2 RiftRotate(float2 p, float angle)
{
    float s, c; sincos(angle, s, c);
    return float2(c*p.x-s*p.y,s*p.x+c*p.y);
}
float4 RiftSurface(float2 uv, float seconds)
{
    float2 p = uv * 2.0 - 1.0;
    float r = length(p);
    float t = seconds * _Speed;
    float2 direction = p / max(r, 0.001);
    float rimNoise = RiftNoise(direction * 5.0 + float2(t*0.17,-t*0.11));
    float boundary = 0.88 + (rimNoise-0.5)*_EdgeChaos;
    float d = r - boundary;
    float aa = max(fwidth(r), 0.004);
    float interior = 1.0 - smoothstep(-aa, aa, d);
    float halo = (1.0-smoothstep(0.0, 0.105, abs(d))) * _HaloStrength;
    float rim = 1.0-smoothstep(_RimWidth*0.22, _RimWidth+aa, abs(d));
    float2 q = RiftRotate(p, -r*_Twist + t*0.38);
    float n = RiftNoise(q*5.0 + float2(t*0.15, -t*0.19));
    float m = RiftNoise(q*11.0 + n*2.8 + float2(-t*0.17,t*0.12));
    float2 v = RiftRotate(direction, -r*_Twist + t*0.38 + n*0.9);
    float stream = 0.5+0.5*sin(dot(v,float2(7.3,4.1)) + r*15.0 + n*5.0 - t*1.4);
    float veins = pow(saturate(stream), 8.0) * smoothstep(0.25,0.72,m);
    float abyss = smoothstep(0.13,0.83,r);
    float3 color = lerp(_VoidColor.rgb, _BodyColor.rgb, saturate((n*0.65+m*0.35)*abyss));
    color += _RimColor.rgb * veins * _VeinStrength * abyss;
    float ember = smoothstep(0.75,0.95,RiftNoise(q*22.0 + float2(t*0.11,-t*0.2))) * abyss;
    color += _RimColor.rgb * ember * _EmberStrength;
    float pulse = 0.92 + 0.08*sin(t*0.75);
    float edgeAlpha = saturate(interior + rim*0.6 + halo*0.35);
    float alpha = saturate(edgeAlpha * _Opacity * _Activation);
    float3 premul = color * interior * alpha;
    premul += _RimColor.rgb * (rim*_RimIntensity*pulse + halo*0.22) * _Opacity * _Activation;
    return float4(premul, alpha);
}
#endif
