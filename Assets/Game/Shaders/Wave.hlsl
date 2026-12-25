#ifndef GAME_WAVE
#define GAME_WAVE
// Bir şehirden yayılan rengin kenarı: içeride eksi, dışarıda artı. wave = merkez, yarıçap, saklanan taraf (1 dış, -1 iç).
float waveEdge (float2 w, float4 wave)
{
    float2 d = w - wave.xy;
    float a = atan2(d.y, d.x), r = wave.z;
    return length(d) - r * (1 + .07 * sin(a * 3 + 1) + .05 * sin(a * 7 + r * 1.9) + .025 * sin(a * 17 + r * 3.1));
}
#endif
