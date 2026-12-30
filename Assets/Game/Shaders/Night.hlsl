#ifndef GAME_NIGHT
#define GAME_NIGHT
// Gecenin rengi: doğudan batıya yürür, yakındaki ateşler deler. Bütün harita katmanları kendini bununla çarpar.
float4 _Night;       // saat, güç, yakınlık (0 uzak, 1 yakın), ışık resmi var mı
float4 _NightView;   // ışık resminin sol alt köşesi ve 1/boyu
float4 _NightTurn;   // haritanın dönüşü: kosinüs, sinüs
TEXTURE2D(_NightLights); SAMPLER(sampler_NightLights);

float darkAt (float x)
{
    float h = frac((_Night.x + (x - 3.5) * .1) / 24) * 24;
    return h > 12 ? smoothstep(18.4, 20.4, h) : 1 - smoothstep(4.8, 6.8, h);
}

float3 nightColor (float2 w)
{
    if (_Night.y <= 0) return 1;
    float d = darkAt(w.x), dusk = max(0, 1 - abs(d - .38) / .38) * .55 * _Night.y;
    d *= _Night.y;
    float3 c = lerp(1, lerp(float3(.44, .48, .69), float3(.285, .34, .55), _Night.z), d) + dusk * float3(.06, -.1, -.24);
    if (_Night.w > 0) c += SAMPLE_TEXTURE2D(_NightLights, sampler_NightLights, (float2(dot(w, _NightTurn.xy), dot(w, float2(-_NightTurn.y, _NightTurn.x))) - _NightView.xy) * _NightView.zw).rgb * d;
    c = saturate(c);
#ifndef UNITY_COLORSPACE_GAMMA
    c = c * (c * (c * .305306011 + .682171111) + .012522878);
#endif
    return c;
}
#endif
