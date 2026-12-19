/*{
  "ISFVSN": "2",
  "CATEGORIES": ["Geometry Adjustment", "Stylize"],
  "DESCRIPTION": "Classic DVD-style bouncing logo with automatic alpha bounding-box detection so logos of any aspect ratio hit edges and corners cleanly while shifting hue on every bounce.",
  "INPUTS": [
    {"NAME":"inputImage", "TYPE":"image"},
    {"NAME":"logoScale", "LABEL":"Logo Size", "TYPE":"float", "DEFAULT":0.25, "MIN":0.05, "MAX":0.95},
    {"NAME":"speed", "LABEL":"Speed", "TYPE":"float", "DEFAULT":0.35, "MIN":0.0, "MAX":2.0},
    {"NAME":"cornerChance", "LABEL":"Corner Hit Assist", "TYPE":"float", "DEFAULT":0.5, "MIN":0.0, "MAX":1.0},
    {"NAME":"autoTrim", "LABEL":"Auto Trim Transparent Margin", "TYPE":"bool", "DEFAULT":true},
    {"NAME":"colorMode", "LABEL":"Color Mode", "TYPE":"long", "VALUES":[0,1,2], "LABELS":["Hue Shift", "Tint (White Logo)", "Off"], "DEFAULT":0},
    {"NAME":"randomHue", "LABEL":"Random Hue on Bounce", "TYPE":"bool", "DEFAULT":true},
    {"NAME":"hueStep", "LABEL":"Hue Step", "TYPE":"float", "DEFAULT":0.17, "MIN":0.0, "MAX":1.0},
    {"NAME":"tintSaturation", "LABEL":"Tint Saturation", "TYPE":"float", "DEFAULT":0.85, "MIN":0.0, "MAX":1.0},
    {"NAME":"bgColor", "LABEL":"Background Color", "TYPE":"color", "DEFAULT":[0.0,0.0,0.0,0.0]},
    {"NAME":"reset", "LABEL":"Reset", "TYPE":"event"}
  ],
  "PASSES": [
    {"TARGET":"wProbe", "WIDTH":"$WIDTH", "HEIGHT":1},
    {"TARGET":"hProbe", "WIDTH":1, "HEIGHT":"$HEIGHT"},
    {"TARGET":"colBounds", "FLOAT":true, "WIDTH":256, "HEIGHT":1},
    {"TARGET":"boundsBuf", "PERSISTENT":true, "FLOAT":true, "WIDTH":1, "HEIGHT":1},
    {"TARGET":"stateBuf", "PERSISTENT":true, "FLOAT":true, "WIDTH":2, "HEIGHT":1},
    {}
  ]
}*/

const float PI = 3.14159265359;
const float QUARTER_PI = 0.78539816339;
const int SCAN_STEPS = 256;
const float ALPHA_THRESHOLD = 0.02;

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

void readBounds(out vec2 boundsMin, out vec2 boundsMax) {
  if (!autoTrim) {
    boundsMin = vec2(0.0);
    boundsMax = vec2(1.0);
    return;
  }
  vec4 b = IMG_NORM_PIXEL(boundsBuf, vec2(0.5));
  boundsMin = clamp(b.rg, 0.0, 1.0);
  boundsMax = clamp(b.ba, 0.0, 1.0);
  if (boundsMax.x <= boundsMin.x + 0.004 || boundsMax.y <= boundsMin.y + 0.004) {
    boundsMin = vec2(0.0);
    boundsMax = vec2(1.0);
  }
}

void computeLayout(vec2 outSize, vec2 boundsMin, vec2 boundsMax, out vec2 boxPx, out vec2 travelPx) {
  vec2 imgSize = max(IMG_SIZE(inputImage), vec2(1.0));
  vec2 visibleImgPx = max((boundsMax - boundsMin) * imgSize, vec2(1.0));
  float visAspect = visibleImgPx.x / visibleImgPx.y;
  float outAspect = outSize.x / outSize.y;

  vec2 boxNormSize = (visAspect > outAspect)
    ? vec2(logoScale, logoScale * (outAspect / visAspect))
    : vec2(logoScale * (visAspect / outAspect), logoScale);

  boxPx = min(max(boxNormSize * outSize, vec2(1.0)), outSize);
  travelPx = max(outSize - boxPx, vec2(0.0));
}

void main() {
  if (PASSINDEX == 0 || PASSINDEX == 1) {
    gl_FragColor = vec4(0.0);
    return;
  }

  // Pass 2: Scan each column of inputImage to find vertical alpha bounds.
  if (PASSINDEX == 2) {
    if (!autoTrim) {
      gl_FragColor = vec4(1.0, 0.0, 1.0, 1.0);
      return;
    }
    float u = isf_FragNormCoord.x;
    float hasAlpha = 0.0;
    float colMinV = 1.0;
    float colMaxV = 0.0;
    float invSteps = 1.0 / float(SCAN_STEPS);

    for (int j = 0; j < SCAN_STEPS; j++) {
      float v = (float(j) + 0.5) * invSteps;
      float a = IMG_NORM_PIXEL(inputImage, vec2(u, v)).a;
      if (a > ALPHA_THRESHOLD) {
        hasAlpha = 1.0;
        colMinV = min(colMinV, v);
        colMaxV = max(colMaxV, v);
      }
    }

    gl_FragColor = vec4(hasAlpha, colMinV, colMaxV, 1.0);
    return;
  }

  // Pass 3: Reduce column scan into a single 1x1 tight UV bounding box (minU, minV, maxU, maxV).
  if (PASSINDEX == 3) {
    if (!autoTrim) {
      gl_FragColor = vec4(0.0, 0.0, 1.0, 1.0);
      return;
    }
    float minU = 1.0;
    float minV = 1.0;
    float maxU = 0.0;
    float maxV = 0.0;
    bool found = false;
    float invSteps = 1.0 / float(SCAN_STEPS);

    for (int i = 0; i < SCAN_STEPS; i++) {
      float u = (float(i) + 0.5) * invSteps;
      vec4 col = IMG_NORM_PIXEL(colBounds, vec2(u, 0.5));
      if (col.r > 0.5) {
        found = true;
        minU = min(minU, u);
        maxU = max(maxU, u);
        minV = min(minV, col.g);
        maxV = max(maxV, col.b);
      }
    }

    if (found) {
      float halfCell = 0.5 * invSteps;
      minU = clamp(minU - halfCell, 0.0, 1.0);
      minV = clamp(minV - halfCell, 0.0, 1.0);
      maxU = clamp(maxU + halfCell, 0.0, 1.0);
      maxV = clamp(maxV + halfCell, 0.0, 1.0);
      if (maxU - minU < 0.005 || maxV - minV < 0.005) {
        gl_FragColor = vec4(0.0, 0.0, 1.0, 1.0);
      } else {
        gl_FragColor = vec4(minU, minV, maxU, maxV);
      }
    } else {
      // Preserve last valid bounds across blank/faded frames.
      vec4 prevBounds = IMG_NORM_PIXEL(boundsBuf, vec2(0.5));
      if (prevBounds.z > prevBounds.x + 0.004 && prevBounds.w > prevBounds.y + 0.004) {
        gl_FragColor = prevBounds;
      } else {
        gl_FragColor = vec4(0.0, 0.0, 1.0, 1.0);
      }
    }
    return;
  }

  vec2 outSize;
  if (PASSINDEX == 4) {
    // RENDERSIZE in stateBuf is 2x1; read the real output dimensions from the 1D probe passes.
    outSize = vec2(IMG_SIZE(wProbe).x, IMG_SIZE(hProbe).y);
    if (outSize.x <= 2.0 || outSize.y <= 2.0) {
      outSize = max(IMG_SIZE(inputImage), vec2(1.0));
    }
  } else {
    outSize = max(RENDERSIZE, vec2(1.0));
  }

  vec2 boundsMin;
  vec2 boundsMax;
  readBounds(boundsMin, boundsMax);

  vec2 boxPx;
  vec2 travelPx;
  computeLayout(outSize, boundsMin, boundsMax, boxPx, travelPx);

  // Pass 4: Update persistent bounce physics and hue state.
  if (PASSINDEX == 4) {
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

          // Occasionally align a near-corner trajectory cleanly onto the exact corner for any aspect ratio.
          float c = clamp(cornerChance, 0.0, 1.0);
          float minBounces = 14.0 - 10.0 * c;
          if (c > 0.001 && bouncesSinceCorner >= minBounces && travelPx.x > 1.0 && travelPx.y > 1.0) {
            float targetX = (dir.x > 0.0) ? travelPx.x : 0.0;
            float targetY = (dir.y > 0.0) ? travelPx.y : 0.0;
            vec2 toCorner = vec2(targetX - nextPx.x, targetY - nextPx.y);
            float minTravel = min(travelPx.x, travelPx.y);

            if (abs(toCorner.x) > 0.25 * minTravel && abs(toCorner.y) > 0.25 * minTravel) {
              float cornerAng = atan(abs(toCorner.y), abs(toCorner.x));
              float angleDiff = abs(cornerAng - QUARTER_PI);
              float overdue = max(bouncesSinceCorner - minBounces, 0.0);
              float maxNudge = (c * 14.0 + min(overdue * 0.5, 8.0)) * (PI / 180.0);
              float aimProb = min(1.0, 0.35 + 0.65 * c + overdue * 0.08);
              float aimRoll = hash1(bounceCount * 11.73 + 2.9);
              if (angleDiff <= maxNudge && aimRoll < aimProb) {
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

  // Pass 5: Final render.
  vec4 motion = IMG_NORM_PIXEL(stateBuf, vec2(0.25, 0.5));
  vec4 info = IMG_NORM_PIXEL(stateBuf, vec2(0.75, 0.5));

  vec2 pos = clamp(motion.rg, 0.0, 1.0);
  float hue = info.r;

  vec2 boxOriginPx = pos * travelPx;
  vec2 fragPx = isf_FragNormCoord * outSize;
  vec2 boxUV = (fragPx - boxOriginPx) / boxPx;
  vec2 logoUV = mix(boundsMin, boundsMax, boxUV);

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
