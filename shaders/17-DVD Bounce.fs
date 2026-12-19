/*{
  "ISFVSN": "2",
  "CATEGORIES": ["Geometry Adjustment", "Stylize"],
  "DESCRIPTION": "Classic DVD-style bouncing logo that shifts hue on every wall bounce and occasionally hits the corners.",
  "INPUTS": [
    {"NAME":"inputImage", "TYPE":"image"},
    {"NAME":"logoScale", "LABEL":"Logo Size", "TYPE":"float", "DEFAULT":0.25, "MIN":0.05, "MAX":0.95},
    {"NAME":"speed", "LABEL":"Speed", "TYPE":"float", "DEFAULT":0.35, "MIN":0.0, "MAX":2.0},
    {"NAME":"cornerChance", "LABEL":"Corner Hit Assist", "TYPE":"float", "DEFAULT":0.5, "MIN":0.0, "MAX":1.0},
    {"NAME":"colorMode", "LABEL":"Color Mode", "TYPE":"long", "VALUES":[0,1,2], "LABELS":["Hue Shift", "Tint (White Logo)", "Off"], "DEFAULT":0},
    {"NAME":"randomHue", "LABEL":"Random Hue on Bounce", "TYPE":"bool", "DEFAULT":true},
    {"NAME":"hueStep", "LABEL":"Hue Step", "TYPE":"float", "DEFAULT":0.17, "MIN":0.0, "MAX":1.0},
    {"NAME":"tintSaturation", "LABEL":"Tint Saturation", "TYPE":"float", "DEFAULT":0.85, "MIN":0.0, "MAX":1.0},
    {"NAME":"trimX", "LABEL":"Trim Margin X", "TYPE":"float", "DEFAULT":0.0, "MIN":0.0, "MAX":0.45},
    {"NAME":"trimY", "LABEL":"Trim Margin Y", "TYPE":"float", "DEFAULT":0.0, "MIN":0.0, "MAX":0.45},
    {"NAME":"bgColor", "LABEL":"Background Color", "TYPE":"color", "DEFAULT":[0.0,0.0,0.0,0.0]},
    {"NAME":"reset", "LABEL":"Reset", "TYPE":"event"}
  ],
  "PASSES": [
    {"TARGET":"wProbe", "WIDTH":"$WIDTH", "HEIGHT":1},
    {"TARGET":"hProbe", "WIDTH":1, "HEIGHT":"$HEIGHT"},
    {"TARGET":"stateBuf", "PERSISTENT":true, "FLOAT":true, "WIDTH":2, "HEIGHT":1},
    {}
  ]
}*/

const float PI = 3.14159265359;
const float QUARTER_PI = 0.78539816339;

float hash1(float n) {
  return fract(sin(n * 127.1 + 311.7) * 43758.5453123);
}

vec3 rgb2hsv(vec3 c) {
  vec4 K = vec4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
  vec4 p = mix(vec4(c.bg, K.wz), vec4(c.gb, K.xy), step(c.b, c.g));
  vec4 q = mix(vec4(p.xyw, c.r), vec4(c.r, p.yzx), step(p.x, c.r));
  float d = q.x - min(q.w, q.y);
  float e = 1.0e-10;
  return vec3(abs(q.z + (q.w - q.y) / (6.0 * d + e)), d / (q.x + e), q.x);
}

vec3 hsv2rgb(vec3 c) {
  vec4 K = vec4(1.0, 2.0 / 3.0, 1.0 / 3.0, 3.0);
  vec3 p = abs(fract(c.xxx + K.xyz) * 6.0 - K.www);
  return c.z * mix(K.xxx, clamp(p - K.xxx, 0.0, 1.0), c.y);
}

void computeLayout(vec2 outSize, out vec2 logoPx, out vec2 boxPx, out vec2 travelPx) {
  vec2 imgSize = max(IMG_SIZE(inputImage), vec2(1.0));
  float imgAspect = imgSize.x / imgSize.y;
  float outAspect = outSize.x / outSize.y;

  vec2 logoNormSize = (imgAspect > outAspect)
    ? vec2(logoScale, logoScale * (outAspect / imgAspect))
    : vec2(logoScale * (imgAspect / outAspect), logoScale);

  logoPx = max(logoNormSize * outSize, vec2(1.0));
  vec2 visFrac = max(vec2(1.0 - 2.0 * trimX, 1.0 - 2.0 * trimY), vec2(0.05));
  boxPx = min(logoPx * visFrac, outSize);
  travelPx = max(outSize - boxPx, vec2(0.0));
}

void main() {
  if (PASSINDEX == 0 || PASSINDEX == 1) {
    gl_FragColor = vec4(0.0);
    return;
  }

  vec2 outSize;
  if (PASSINDEX == 2) {
    // RENDERSIZE in stateBuf is 2x1; read the real output dimensions from the 1D probe passes.
    outSize = vec2(IMG_SIZE(wProbe).x, IMG_SIZE(hProbe).y);
    if (outSize.x <= 2.0 || outSize.y <= 2.0) {
      outSize = max(IMG_SIZE(inputImage), vec2(1.0));
    }
  } else {
    outSize = max(RENDERSIZE, vec2(1.0));
  }

  vec2 logoPx;
  vec2 boxPx;
  vec2 travelPx;
  computeLayout(outSize, logoPx, boxPx, travelPx);

  if (PASSINDEX == 2) {
    // Texel 0: (pos.x, pos.y, dir.x, dir.y)
    // Texel 1: (hue, bounceCount, bouncesSinceCorner, prevTime)
    vec4 prevMotion = IMG_NORM_PIXEL(stateBuf, vec2(0.25, 0.5));
    vec4 prevInfo = IMG_NORM_PIXEL(stateBuf, vec2(0.75, 0.5));

    bool uninitialized = length(prevMotion.ba) < 0.5;
    vec2 pos;
    vec2 dir;
    float hue;
    float bounceCount;
    float bouncesSinceCorner;

    if (uninitialized || reset) {
      pos = vec2(0.28, 0.62);
      float initAng = 43.5 * (PI / 180.0);
      dir = vec2(cos(initAng), sin(initAng));
      hue = 0.0;
      bounceCount = 0.0;
      bouncesSinceCorner = 0.0;
    } else {
      pos = clamp(prevMotion.rg, 0.0, 1.0);
      dir = normalize(prevMotion.ba);
      hue = prevInfo.r;
      bounceCount = prevInfo.g;
      bouncesSinceCorner = prevInfo.b;

      float dt = TIME - prevInfo.a;
      if (dt < 0.0 || dt > 0.25) {
        dt = 0.0;
      }

      float speedPx = max(speed, 0.0) * min(outSize.x, outSize.y);
      vec2 posPx = pos * travelPx;
      vec2 nextPx = posPx + dir * (speedPx * dt);

      bool hitX = false;
      bool hitY = false;

      if (travelPx.x > 0.5) {
        if (nextPx.x <= 0.0) {
          hitX = true;
          nextPx.x = -nextPx.x;
          dir.x = abs(dir.x);
        } else if (nextPx.x >= travelPx.x) {
          hitX = true;
          nextPx.x = 2.0 * travelPx.x - nextPx.x;
          dir.x = -abs(dir.x);
        }
        nextPx.x = clamp(nextPx.x, 0.0, travelPx.x);
      } else {
        nextPx.x = 0.0;
      }

      if (travelPx.y > 0.5) {
        if (nextPx.y <= 0.0) {
          hitY = true;
          nextPx.y = -nextPx.y;
          dir.y = abs(dir.y);
        } else if (nextPx.y >= travelPx.y) {
          hitY = true;
          nextPx.y = 2.0 * travelPx.y - nextPx.y;
          dir.y = -abs(dir.y);
        }
        nextPx.y = clamp(nextPx.y, 0.0, travelPx.y);
      } else {
        nextPx.y = 0.0;
      }

      if (hitX || hitY) {
        float cornerEps = max(3.0, speedPx * dt * 1.25);
        bool nearLeft = (travelPx.x > 0.5) && (nextPx.x <= cornerEps);
        bool nearRight = (travelPx.x > 0.5) && (nextPx.x >= travelPx.x - cornerEps);
        bool nearBottom = (travelPx.y > 0.5) && (nextPx.y <= cornerEps);
        bool nearTop = (travelPx.y > 0.5) && (nextPx.y >= travelPx.y - cornerEps);
        bool hitCorner = (hitX && hitY) || (hitX && (nearBottom || nearTop)) || (hitY && (nearLeft || nearRight));

        bounceCount += 1.0;

        if (randomHue) {
          // Jump at least 0.18 around the hue wheel so every bounce visibly changes color.
          float r = hash1(bounceCount * 17.31 + fract(TIME) * 97.13);
          hue = fract(hue + 0.18 + 0.64 * r);
        } else {
          hue = fract(hue + hueStep);
        }

        if (hitCorner) {
          if (nearLeft) {
            nextPx.x = 0.0;
            dir.x = abs(dir.x);
          } else if (nearRight) {
            nextPx.x = travelPx.x;
            dir.x = -abs(dir.x);
          }
          if (nearBottom) {
            nextPx.y = 0.0;
            dir.y = abs(dir.y);
          } else if (nearTop) {
            nextPx.y = travelPx.y;
            dir.y = -abs(dir.y);
          }

          bouncesSinceCorner = 0.0;
          // Return to ~45 deg with a subtle angle variation so each corner cycle is unique.
          float sx = (dir.x >= 0.0) ? 1.0 : -1.0;
          float sy = (dir.y >= 0.0) ? 1.0 : -1.0;
          float jitterSign = (hash1(bounceCount * 5.13 + 1.1) >= 0.5) ? 1.0 : -1.0;
          float jitterDeg = jitterSign * (1.2 + 2.3 * hash1(bounceCount * 3.17 + 0.73));
          float ang = (45.0 + jitterDeg) * (PI / 180.0);
          dir = vec2(sx * cos(ang), sy * sin(ang));
        } else {
          bouncesSinceCorner += 1.0;

          // Occasionally align a near-corner trajectory cleanly onto the exact corner.
          float minBounces = 14.0 - 10.0 * clamp(cornerChance, 0.0, 1.0);
          if (cornerChance > 0.001 && bouncesSinceCorner >= minBounces && travelPx.x > 1.0 && travelPx.y > 1.0) {
            float targetX = (dir.x > 0.0) ? travelPx.x : 0.0;
            float targetY = (dir.y > 0.0) ? travelPx.y : 0.0;
            vec2 toCorner = vec2(targetX - nextPx.x, targetY - nextPx.y);

            if (abs(toCorner.x) > 0.15 * travelPx.x && abs(toCorner.y) > 0.15 * travelPx.y) {
              float cornerAng = atan(abs(toCorner.y), abs(toCorner.x));
              float angleDiff = abs(cornerAng - QUARTER_PI);
              float maxNudge = clamp(cornerChance, 0.0, 1.0) * (14.0 * PI / 180.0);
              float aimRoll = hash1(bounceCount * 11.73 + 2.9);
              if (angleDiff <= maxNudge && aimRoll < (0.35 + 0.65 * clamp(cornerChance, 0.0, 1.0))) {
                dir = normalize(toCorner);
              }
            }
          }
        }
      }

      pos.x = (travelPx.x > 0.5) ? clamp(nextPx.x / travelPx.x, 0.0, 1.0) : 0.5;
      pos.y = (travelPx.y > 0.5) ? clamp(nextPx.y / travelPx.y, 0.0, 1.0) : 0.5;
    }

    if (isf_FragNormCoord.x < 0.5) {
      gl_FragColor = vec4(pos, dir);
    } else {
      gl_FragColor = vec4(hue, bounceCount, bouncesSinceCorner, TIME);
    }
    return;
  }

  vec4 motion = IMG_NORM_PIXEL(stateBuf, vec2(0.25, 0.5));
  vec4 info = IMG_NORM_PIXEL(stateBuf, vec2(0.75, 0.5));

  vec2 pos = clamp(motion.rg, 0.0, 1.0);
  float hue = info.r;

  vec2 boxCenterPx = pos * travelPx + 0.5 * boxPx;
  vec2 fragPx = isf_FragNormCoord * outSize;
  vec2 logoUV = (fragPx - boxCenterPx) / logoPx + 0.5;

  vec4 logo = vec4(0.0);
  if (logoUV.x >= 0.0 && logoUV.x <= 1.0 && logoUV.y >= 0.0 && logoUV.y <= 1.0) {
    vec4 src = IMG_NORM_PIXEL(inputImage, logoUV);
    vec3 rgb = src.rgb;

    if (colorMode == 0) {
      vec3 hsv = rgb2hsv(rgb);
      hsv.x = fract(hsv.x + hue);
      rgb = hsv2rgb(hsv);
    } else if (colorMode == 1) {
      vec3 tint = hsv2rgb(vec3(hue, clamp(tintSaturation, 0.0, 1.0), 1.0));
      rgb = rgb * tint;
    }

    logo = vec4(rgb, clamp(src.a, 0.0, 1.0));
  }

  float bgA = clamp(bgColor.a, 0.0, 1.0);
  float outA = logo.a + bgA * (1.0 - logo.a);
  vec3 outRgb = vec3(0.0);
  if (outA > 0.0001) {
    outRgb = (logo.rgb * logo.a + bgColor.rgb * bgA * (1.0 - logo.a)) / outA;
  }

  gl_FragColor = vec4(outRgb, outA);
}
