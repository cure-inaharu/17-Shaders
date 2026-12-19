/*{
  "ISFVSN": "2",
  "CATEGORIES": ["Stylize", "Compositing"],
  "DESCRIPTION": "Add a customizable drop shadow behind transparent images such as logos.",
  "INPUTS": [
    {"NAME":"inputImage", "TYPE":"image"},
    {"NAME":"shadowColor", "LABEL":"Shadow Color", "TYPE":"color", "DEFAULT":[0.0,0.0,0.0,1.0]},
    {"NAME":"opacity", "LABEL":"Opacity", "TYPE":"float", "DEFAULT":0.75, "MIN":0.0, "MAX":1.0},
    {"NAME":"angle", "LABEL":"Angle", "TYPE":"float", "DEFAULT":45.0, "MIN":0.0, "MAX":360.0},
    {"NAME":"distance", "LABEL":"Distance", "TYPE":"float", "DEFAULT":16.0, "MIN":0.0, "MAX":200.0},
    {"NAME":"blurSize", "LABEL":"Blur", "TYPE":"float", "DEFAULT":12.0, "MIN":0.0, "MAX":100.0},
    {"NAME":"spread", "LABEL":"Spread", "TYPE":"float", "DEFAULT":0.0, "MIN":0.0, "MAX":1.0},
    {"NAME":"shadowOnly", "LABEL":"Shadow Only", "TYPE":"bool", "DEFAULT":false}
  ],
  "PASSES": [
    {"TARGET":"shadowPassH", "FLOAT":true},
    {"TARGET":"shadowPassV", "FLOAT":true},
    {}
  ]
}*/

const float PI = 3.14159265359;
const int BLUR_RADIUS = 16;

float sampleAlphaOutOfBoundsZero(vec2 uv) {
  if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) {
    return 0.0;
  }
  return clamp(IMG_NORM_PIXEL(inputImage, uv).a, 0.0, 1.0);
}

float samplePassHOutOfBoundsZero(vec2 uv) {
  if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) {
    return 0.0;
  }
  return clamp(IMG_NORM_PIXEL(shadowPassH, uv).r, 0.0, 1.0);
}

void main() {
  vec2 uv = isf_FragNormCoord;
  vec2 texelSize = 1.0 / max(RENDERSIZE, vec2(1.0));

  if (PASSINDEX == 0) {
    // 0 deg = right, 90 deg = down in screen space (OpenGL UV has +Y up)
    float rad = angle * PI / 180.0;
    vec2 dir = vec2(cos(rad), -sin(rad));
    vec2 shadowUV = uv - dir * distance * texelSize;

    if (blurSize <= 0.001) {
      float a = sampleAlphaOutOfBoundsZero(shadowUV);
      gl_FragColor = vec4(a, a, a, 1.0);
      return;
    }

    float sigma = float(BLUR_RADIUS) * 0.4;
    float stepX = (blurSize / float(BLUR_RADIUS)) * texelSize.x;
    float sum = 0.0;
    float weightSum = 0.0;

    for (int i = -BLUR_RADIUS; i <= BLUR_RADIUS; i++) {
      float fi = float(i);
      float w = exp(-0.5 * (fi * fi) / (sigma * sigma));
      sum += sampleAlphaOutOfBoundsZero(shadowUV + vec2(fi * stepX, 0.0)) * w;
      weightSum += w;
    }

    float blurredH = sum / max(weightSum, 0.0001);
    gl_FragColor = vec4(blurredH, blurredH, blurredH, 1.0);
  } else if (PASSINDEX == 1) {
    if (blurSize <= 0.001) {
      float a = samplePassHOutOfBoundsZero(uv);
      gl_FragColor = vec4(a, a, a, 1.0);
      return;
    }

    float sigma = float(BLUR_RADIUS) * 0.4;
    float stepY = (blurSize / float(BLUR_RADIUS)) * texelSize.y;
    float sum = 0.0;
    float weightSum = 0.0;

    for (int i = -BLUR_RADIUS; i <= BLUR_RADIUS; i++) {
      float fi = float(i);
      float w = exp(-0.5 * (fi * fi) / (sigma * sigma));
      sum += samplePassHOutOfBoundsZero(uv + vec2(0.0, fi * stepY)) * w;
      weightSum += w;
    }

    float blurredV = sum / max(weightSum, 0.0001);
    gl_FragColor = vec4(blurredV, blurredV, blurredV, 1.0);
  } else {
    float rawShadowAlpha = clamp(IMG_NORM_PIXEL(shadowPassV, uv).r, 0.0, 1.0);
    float spreadLimit = max(1.0 - spread * 0.92, 0.08);
    float shapedShadowAlpha = smoothstep(0.0, spreadLimit, rawShadowAlpha);
    float shadowAlpha = clamp(shapedShadowAlpha * shadowColor.a * opacity, 0.0, 1.0);

    if (shadowOnly) {
      gl_FragColor = vec4(shadowColor.rgb, shadowAlpha);
      return;
    }

    vec4 source = IMG_NORM_PIXEL(inputImage, uv);
    float srcA = clamp(source.a, 0.0, 1.0);
    float outA = srcA + shadowAlpha * (1.0 - srcA);

    vec3 outRgb = vec3(0.0);
    if (outA > 0.0001) {
      outRgb = (source.rgb * srcA + shadowColor.rgb * shadowAlpha * (1.0 - srcA)) / outA;
    }

    gl_FragColor = vec4(outRgb, outA);
  }
}
