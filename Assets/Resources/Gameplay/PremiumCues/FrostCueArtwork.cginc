// Hide the two baked-on shaft snowflakes, preserving the handle crest and shaft.
fixed4 FrostCueSample(float2 uv)
{
    float2 sampleUV=uv;
    // Sample the adjacent undecorated shaft at the same height, including its transparent edge.
    if(uv.y>.59 && ((uv.x>.348 && uv.x<.406)||(uv.x>.73 && uv.x<.79)))sampleUV.x+=.09;
    return tex2D(_MainTex,sampleUV);
}
