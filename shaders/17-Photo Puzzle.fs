/*{
  "ISFVSN": "2",
  "CATEGORIES": ["Geometry Adjustment", "Tile Effect", "Stylize"],
  "DESCRIPTION": "Wii Photo Channel style tile puzzle effect. Splits live video into rectangular tiles and automatically shuffles and solves using 15-puzzle sliding, lifted pick-and-place swapping with optional rotation, or alternating between both.",
  "INPUTS": [
    {"NAME":"inputImage", "TYPE":"image"},
    {"NAME":"mode", "LABEL":"Mode", "TYPE":"long", "VALUES":[0,1,2], "LABELS":["Slide (15-Puzzle)", "Swap (Pick & Place)", "Alternate (Slide / Swap)"], "DEFAULT":2},
    {"NAME":"gridCols", "LABEL":"Columns", "TYPE":"float", "DEFAULT":4.0, "MIN":2.0, "MAX":8.0},
    {"NAME":"gridRows", "LABEL":"Rows", "TYPE":"float", "DEFAULT":3.0, "MIN":2.0, "MAX":8.0},
    {"NAME":"moveSteps", "LABEL":"Move Steps", "TYPE":"float", "DEFAULT":14.0, "MIN":2.0, "MAX":48.0},
    {"NAME":"cycleSeconds", "LABEL":"Cycle (seconds)", "TYPE":"float", "DEFAULT":12.0, "MIN":2.0, "MAX":40.0},
    {"NAME":"holdSolved", "LABEL":"Hold Solved", "TYPE":"float", "DEFAULT":0.14, "MIN":0.0, "MAX":0.45},
    {"NAME":"holdScrambled", "LABEL":"Hold Scrambled", "TYPE":"float", "DEFAULT":0.10, "MIN":0.0, "MAX":0.45},
    {"NAME":"swapRotation", "LABEL":"Swap Rotation", "TYPE":"long", "VALUES":[0,1,2], "LABELS":["Off", "180 deg", "90 deg"], "DEFAULT":2},
    {"NAME":"rotationChance", "LABEL":"Rotation Chance", "TYPE":"float", "DEFAULT":0.45, "MIN":0.0, "MAX":1.0},
    {"NAME":"liftAmount", "LABEL":"Swap Lift & Shadow", "TYPE":"float", "DEFAULT":0.65, "MIN":0.0, "MAX":1.0},
    {"NAME":"tileGap", "LABEL":"Tile Gap", "TYPE":"float", "DEFAULT":0.015, "MIN":0.0, "MAX":0.12},
    {"NAME":"tileBevel", "LABEL":"Tile Bevel", "TYPE":"float", "DEFAULT":0.55, "MIN":0.0, "MAX":1.0},
    {"NAME":"solveFlash", "LABEL":"Solve Flash", "TYPE":"float", "DEFAULT":0.45, "MIN":0.0, "MAX":1.0},
    {"NAME":"emptyColor", "LABEL":"Empty / Gap Color", "TYPE":"color", "DEFAULT":[0.06, 0.07, 0.09, 1.0]},
    {"NAME":"seed", "LABEL":"Pattern Seed", "TYPE":"float", "DEFAULT":1.0, "MIN":0.0, "MAX":100.0},
    {"NAME":"autoRandomize", "LABEL":"New Pattern Each Cycle", "TYPE":"bool", "DEFAULT":true},
    {"NAME":"autoPlay", "LABEL":"Auto Play", "TYPE":"bool", "DEFAULT":true},
    {"NAME":"manualProgress", "LABEL":"Manual Progress", "TYPE":"float", "DEFAULT":0.0, "MIN":0.0, "MAX":1.0}
  ],
  "PASSES": [
    {"TARGET":"movesBuf", "FLOAT":true, "WIDTH":64, "HEIGHT":2},
    {}
  ]
}*/

const float PI = 3.14159265359;
const float HALF_PI = 1.57079632679;
const int MAX_STEPS = 48;
const float MOVES_BUF_W = 64.0;

float hash1(float n) {
  return fract(sin(n * 127.1 + 311.7) * 43758.5453123);
}

float hash2(float a, float b) {
  return fract(sin(a * 127.1 + b * 269.5 + 19.19) * 43758.5453123);
}

float easeInOutCubic(float x) {
  x = clamp(x, 0.0, 1.0);
  return (x < 0.5)
    ? 4.0 * x * x * x
    : 1.0 - pow(-2.0 * x + 2.0, 3.0) * 0.5;
}

float stepEase(float rawT) {
  // Brief hold at both ends of each move gives a crisp tile snap feel.
  float t = clamp((rawT - 0.06) / 0.88, 0.0, 1.0);
  return easeInOutCubic(t);
}

bool sameCell(vec2 a, vec2 b) {
  return dot(abs(a - b), vec2(1.0)) < 0.25;
}

vec2 rot2(vec2 p, float angle) {
  float c = cos(angle);
  float s = sin(angle);
  return vec2(c * p.x - s * p.y, s * p.x + c * p.y);
}

float sdRoundBox(vec2 p, vec2 halfSize, float radius) {
  vec2 q = abs(p) - max(halfSize - vec2(radius), vec2(0.0));
  return length(max(q, vec2(0.0))) + min(max(q.x, q.y), 0.0) - radius;
}

vec4 blendOver(vec4 top, vec4 bottom) {
  float aTop = clamp(top.a, 0.0, 1.0);
  float aBot = clamp(bottom.a, 0.0, 1.0);
  float outA = aTop + aBot * (1.0 - aTop);
  vec3 outRgb = vec3(0.0);
  if (outA > 0.0001) {
    outRgb = (top.rgb * aTop + bottom.rgb * aBot * (1.0 - aTop)) / outA;
  }
  return vec4(outRgb, outA);
}

void computeCycleState(out int activeMode, out float effSeed, out float scrambleP, out float flashAmt) {
  float cycSec = max(cycleSeconds, 0.5);
  float cycPos = TIME / cycSec;
  float cycIdx = floor(cycPos);
  float phase = fract(cycPos);

  if (mode == 2) {
    activeMode = (autoPlay && mod(cycIdx, 2.0) >= 0.5) ? 1 : 0;
  } else {
    activeMode = mode;
  }

  effSeed = (autoPlay && autoRandomize) ? (seed + cycIdx * 13.37) : seed;
  flashAmt = 0.0;

  if (!autoPlay) {
    scrambleP = clamp(manualProgress, 0.0, 1.0);
    return;
  }

  float hSolved = clamp(holdSolved, 0.0, 0.45);
  float hScram = clamp(holdScrambled, 0.0, 0.45);
  float totalHold = min(hSolved + hScram, 0.88);
  if (hSolved + hScram > 0.88) {
    float scale = 0.88 / max(hSolved + hScram, 0.001);
    hSolved *= scale;
    hScram *= scale;
  }

  float h1 = hSolved * 0.5;
  float moveDur = max(0.05, (1.0 - totalHold) * 0.5);
  float t1 = h1;
  float t2 = t1 + moveDur;
  float t3 = t2 + hScram;
  float t4 = t3 + moveDur;

  if (phase < t1) {
    scrambleP = 0.0;
  } else if (phase < t2) {
    scrambleP = (phase - t1) / moveDur;
  } else if (phase < t3) {
    scrambleP = 1.0;
  } else if (phase < t4) {
    scrambleP = 1.0 - (phase - t3) / moveDur;
  } else {
    scrambleP = 0.0;
  }

  // Trigger a brief shimmer right after solving completes.
  float flashLen = max(0.055, min(h1, 0.09));
  if (phase >= t4 && phase < t4 + flashLen) {
    flashAmt = (phase - t4) / flashLen;
  }
}

vec2 indexToCell(float idx, float cols) {
  float y = floor(idx / cols);
  float x = idx - y * cols;
  return vec2(x, y);
}

float pickSwapRot(float rRoll, float rDir) {
  if (swapRotation == 0) return 0.0;
  if (rRoll >= clamp(rotationChance, 0.0, 1.0)) return 0.0;
  if (swapRotation == 1) return 2.0;
  return (rDir < 0.5) ? 1.0 : -1.0;
}

void computeMove(int targetStep, int activeMode, float effSeed, float cols, float rows, out vec2 cellA, out vec2 cellB, out float dRotA, out float dRotB) {
  cellA = vec2(0.0);
  cellB = vec2(0.0);
  dRotA = 0.0;
  dRotB = 0.0;

  if (activeMode == 0) {
    // Mode A: 15-puzzle sliding move sequence starting with blank at bottom-right.
    vec2 blank = vec2(cols - 1.0, 0.0);
    vec2 prevBlank = vec2(-1.0, -1.0);

    for (int k = 0; k < MAX_STEPS; ++k) {
      vec2 c0 = vec2(0.0);
      vec2 c1 = vec2(0.0);
      vec2 c2 = vec2(0.0);
      vec2 c3 = vec2(0.0);
      int count = 0;

      vec2 cand;
      // Right
      cand = blank + vec2(1.0, 0.0);
      if (cand.x < cols - 0.5 && !sameCell(cand, prevBlank)) {
        if (count == 0) c0 = cand; else if (count == 1) c1 = cand; else if (count == 2) c2 = cand; else c3 = cand;
        count += 1;
      }
      // Left
      cand = blank + vec2(-1.0, 0.0);
      if (cand.x > -0.5 && !sameCell(cand, prevBlank)) {
        if (count == 0) c0 = cand; else if (count == 1) c1 = cand; else if (count == 2) c2 = cand; else c3 = cand;
        count += 1;
      }
      // Up
      cand = blank + vec2(0.0, 1.0);
      if (cand.y < rows - 0.5 && !sameCell(cand, prevBlank)) {
        if (count == 0) c0 = cand; else if (count == 1) c1 = cand; else if (count == 2) c2 = cand; else c3 = cand;
        count += 1;
      }
      // Down
      cand = blank + vec2(0.0, -1.0);
      if (cand.y > -0.5 && !sameCell(cand, prevBlank)) {
        if (count == 0) c0 = cand; else if (count == 1) c1 = cand; else if (count == 2) c2 = cand; else c3 = cand;
        count += 1;
      }

      float r = clamp(hash2(effSeed * 1.73 + 3.1, float(k) * 7.19 + 0.5), 0.0, 0.9999);
      int pick = int(floor(r * float(max(count, 1))));
      vec2 chosen = c0;
      if (pick == 1) chosen = c1;
      else if (pick == 2) chosen = c2;
      else if (pick == 3) chosen = c3;

      if (k == targetStep) {
        // Piece at chosen slides into blank.
        cellA = chosen;
        cellB = blank;
        return;
      }

      prevBlank = blank;
      blank = chosen;
    }
    return;
  }

  // Mode B: Arbitrary two-tile swap with optional 90/180-degree rotation.
  float totalCells = cols * rows;
  float prevA = -1.0;
  float prevB = -1.0;

  for (int k = 0; k < MAX_STEPS; ++k) {
    float fk = float(k);
    float r1 = clamp(hash2(effSeed * 2.17 + 1.3, fk * 11.31 + 0.17), 0.0, 0.9999);
    float r2 = clamp(hash2(effSeed * 3.41 + 5.7, fk * 17.83 + 2.41), 0.0, 0.9999);

    float idxA = floor(r1 * totalCells);
    float offset = 1.0 + floor(r2 * max(totalCells - 1.0, 1.0));
    float idxB = mod(idxA + offset, totalCells);

    // Avoid immediately undoing the exact pair from the previous step.
    bool repeatPair = (abs(idxA - prevA) < 0.25 && abs(idxB - prevB) < 0.25)
                   || (abs(idxA - prevB) < 0.25 && abs(idxB - prevA) < 0.25);
    if (repeatPair && totalCells > 2.5) {
      idxB = mod(idxB + 1.0, totalCells);
      if (abs(idxB - idxA) < 0.25) {
        idxB = mod(idxB + 1.0, totalCells);
      }
    }

    if (k == targetStep) {
      cellA = indexToCell(idxA, cols);
      cellB = indexToCell(idxB, cols);
      float raRoll = hash2(effSeed * 4.13 + 9.2, fk * 23.17 + 0.31);
      float raDir  = hash2(effSeed * 5.29 + 2.8, fk * 29.41 + 1.13);
      float rbRoll = hash2(effSeed * 6.07 + 4.5, fk * 31.73 + 0.77);
      float rbDir  = hash2(effSeed * 7.61 + 8.1, fk * 37.19 + 3.09);
      dRotA = pickSwapRot(raRoll, raDir);
      dRotB = pickSwapRot(rbRoll, rbDir);
      return;
    }

    prevA = idxA;
    prevB = idxB;
  }
}

void readMove(int k, out vec2 cellA, out vec2 cellB, out float dRotA, out float dRotB) {
  float u = (float(k) + 0.5) / MOVES_BUF_W;
  vec4 c = IMG_NORM_PIXEL(movesBuf, vec2(u, 0.25));
  vec4 m = IMG_NORM_PIXEL(movesBuf, vec2(u, 0.75));
  cellA = floor(c.xy + 0.5);
  cellB = floor(c.zw + 0.5);
  dRotA = floor(m.x + 0.5) - 4.0;
  dRotB = floor(m.y + 0.5) - 4.0;
}

void traceBackward(vec2 startCell, int completedSteps, out vec2 origCell, out float totalRot) {
  vec2 cur = startCell;
  float rotSum = 0.0;

  for (int i = 0; i < MAX_STEPS; ++i) {
    int k = completedSteps - 1 - i;
    if (k < 0) break;

    vec2 a;
    vec2 b;
    float dRotA;
    float dRotB;
    readMove(k, a, b, dRotA, dRotB);

    if (sameCell(cur, b)) {
      cur = a;
      rotSum += dRotA;
    } else if (sameCell(cur, a)) {
      cur = b;
      rotSum += dRotB;
    }
  }

  origCell = cur;
  totalRot = rotSum;
}

vec2 cellCenterAspect(vec2 cell, vec2 cellSize) {
  return (cell + 0.5) * cellSize;
}

vec4 evalEmptySlot(vec2 fragAspect, vec2 center, vec2 cellSize, float borderStrength) {
  vec4 base = emptyColor;
  if (borderStrength <= 0.001) return base;

  vec2 d = fragAspect - center;
  vec2 edgeDist = max(0.5 * cellSize - abs(d), vec2(0.0));
  float minEdge = min(edgeDist.x, edgeDist.y);
  float insetW = min(cellSize.x, cellSize.y) * 0.14;
  float inset = 1.0 - smoothstep(0.0, max(insetW, 0.0001), minEdge);

  // Subtle recessed inner shadow inside empty slots.
  float shade = mix(1.0, 0.62, inset * borderStrength * (0.4 + 0.6 * tileBevel));
  return vec4(base.rgb * shade, base.a);
}

vec4 evalTile(
  vec2 fragAspect,
  vec2 center,
  vec2 cellSize,
  float angle,
  float scale,
  vec2 origCell,
  vec2 gridSize,
  float borderStrength,
  float aa
) {
  vec2 lp = rot2(fragAspect - center, -angle);
  float s = sin(angle);
  float s2 = s * s;
  vec2 boxSize = mix(cellSize, cellSize.yx, s2) * scale;

  float minDim = min(boxSize.x, boxSize.y);
  float gap = clamp(tileGap, 0.0, 0.12) * minDim * borderStrength;
  vec2 visSize = max(boxSize - vec2(gap), vec2(0.0001));
  float cornerR = minDim * 0.035 * borderStrength * step(0.0005, tileGap + tileBevel);

  float sdf = sdRoundBox(lp, 0.5 * visSize, cornerR);
  float mask = 1.0 - smoothstep(0.0, aa * 1.5, sdf);
  if (mask <= 0.0001) {
    return vec4(0.0);
  }

  vec2 localUV = clamp(lp / visSize + 0.5, 0.0, 1.0);
  vec2 srcUV = (origCell + localUV) / gridSize;
  vec4 src = IMG_NORM_PIXEL(inputImage, srcUV);

  vec3 rgb = src.rgb;
  float bevelAmt = clamp(tileBevel, 0.0, 1.0) * borderStrength;
  if (bevelAmt > 0.001) {
    vec2 halfVis = 0.5 * visSize;
    vec2 edgeDist = max(halfVis - abs(lp), vec2(0.0));
    float bevelW = max(min(visSize.x, visSize.y) * 0.085, aa * 2.0);
    vec2 edgeFactor = 1.0 - smoothstep(0.0, bevelW, edgeDist);

    vec2 nLocal = vec2(
      (lp.x >= 0.0 ? 1.0 : -1.0) * edgeFactor.x,
      (lp.y >= 0.0 ? 1.0 : -1.0) * edgeFactor.y
    );
    float nLen = length(nLocal);
    if (nLen > 0.001) {
      vec2 nScreen = rot2(nLocal / nLen, angle);
      float light = dot(nScreen, normalize(vec2(-0.7071, 0.7071)));
      float strength = clamp(max(edgeFactor.x, edgeFactor.y), 0.0, 1.0) * bevelAmt;
      // Top-left edge highlight, bottom-right edge shade.
      rgb += max(light, 0.0) * 0.24 * strength;
      rgb *= 1.0 - max(-light, 0.0) * 0.34 * strength;
    }

    // Crisp hairline rim around each tile.
    float rim = 1.0 - smoothstep(0.0, max(aa * 1.8, 0.0005), abs(sdf));
    rgb *= 1.0 - 0.14 * rim * bevelAmt;
  }

  return vec4(clamp(rgb, 0.0, 1.0), clamp(src.a, 0.0, 1.0) * mask);
}

float evalDropShadow(
  vec2 fragAspect,
  vec2 center,
  vec2 cellSize,
  float angle,
  float scale,
  float lift,
  float borderStrength
) {
  if (lift <= 0.001 || liftAmount <= 0.001) return 0.0;

  float minCell = min(cellSize.x, cellSize.y);
  vec2 shadowOffset = vec2(0.08, -0.11) * minCell * lift * liftAmount;
  vec2 lp = rot2(fragAspect - (center + shadowOffset), -angle);

  float s = sin(angle);
  float s2 = s * s;
  vec2 boxSize = mix(cellSize, cellSize.yx, s2) * scale;
  float gap = clamp(tileGap, 0.0, 0.12) * min(boxSize.x, boxSize.y) * borderStrength;
  vec2 visSize = max(boxSize - vec2(gap), vec2(0.0001));
  float cornerR = min(boxSize.x, boxSize.y) * 0.04 * borderStrength;

  float sdf = sdRoundBox(lp, 0.5 * visSize, cornerR);
  float blur = max(minCell * 0.12 * lift * liftAmount, 0.002);
  float shadow = 1.0 - smoothstep(-blur * 0.35, blur, sdf);
  return shadow * 0.45 * lift * liftAmount;
}

void main() {
  float cols = clamp(floor(gridCols + 0.5), 2.0, 8.0);
  float rows = clamp(floor(gridRows + 0.5), 2.0, 8.0);
  int steps = int(clamp(floor(moveSteps + 0.5), 2.0, float(MAX_STEPS)));

  int activeMode;
  float effSeed;
  float scrambleP;
  float flashAmt;
  computeCycleState(activeMode, effSeed, scrambleP, flashAmt);

  // PASS 0: Deterministically bake the step move table into movesBuf (64x2).
  if (PASSINDEX == 0) {
    int targetStep = int(floor(isf_FragNormCoord.x * MOVES_BUF_W));
    if (targetStep >= MAX_STEPS) {
      gl_FragColor = vec4(0.0);
      return;
    }

    vec2 cellA;
    vec2 cellB;
    float dRotA;
    float dRotB;
    computeMove(targetStep, activeMode, effSeed, cols, rows, cellA, cellB, dRotA, dRotB);

    if (isf_FragNormCoord.y < 0.5) {
      gl_FragColor = vec4(cellA, cellB);
    } else {
      // Offset rotation deltas by +4 so all stored values stay strictly non-negative.
      gl_FragColor = vec4(dRotA + 4.0, dRotB + 4.0, 0.0, 1.0);
    }
    return;
  }

  // PASS 1: Render puzzle board, moving tiles, shadows, and solve shimmer.
  vec2 uv = isf_FragNormCoord;
  if (scrambleP <= 0.00001 && (flashAmt <= 0.00001 || solveFlash <= 0.00001)) {
    gl_FragColor = IMG_NORM_PIXEL(inputImage, uv);
    return;
  }

  float aspect = RENDERSIZE.x / max(RENDERSIZE.y, 1.0);
  float aa = 1.25 / max(RENDERSIZE.y, 1.0);
  vec2 fragAspect = vec2(uv.x * aspect, uv.y);
  vec2 gridSize = vec2(cols, rows);
  vec2 cellSize = vec2(aspect / cols, 1.0 / rows);
  vec2 initialEmpty = vec2(cols - 1.0, 0.0);

  // Unit 0..1 introduces grid borders (and empties the corner slot in Slide mode);
  // Units 1..(1 + steps) execute each puzzle move sequentially.
  float totalUnits = 1.0 + float(steps);
  float u = clamp(scrambleP, 0.0, 1.0) * totalUnits;
  float borderStrength = smoothstep(0.0, 1.0, u);
  float emptyReveal = easeInOutCubic(clamp(u, 0.0, 1.0));
  float movePos = max(u - 1.0, 0.0);

  int completedSteps = steps;
  bool isMoving = false;
  float moveT = 0.0;
  vec2 moveA = vec2(-1.0);
  vec2 moveB = vec2(-1.0);
  float moveRotA = 0.0;
  float moveRotB = 0.0;

  if (movePos <= 0.00001) {
    completedSteps = 0;
    isMoving = false;
  } else if (movePos < float(steps)) {
    completedSteps = int(floor(movePos));
    isMoving = true;
    moveT = stepEase(fract(movePos));
    readMove(completedSteps, moveA, moveB, moveRotA, moveRotB);
  }

  // 1. Static board layer (background + non-moving tiles).
  vec2 curCell = clamp(floor(uv * gridSize), vec2(0.0), gridSize - vec2(1.0));
  vec2 curCenter = cellCenterAspect(curCell, cellSize);
  vec4 outCol = evalEmptySlot(fragAspect, curCenter, cellSize, borderStrength);

  bool cellIsMoving = isMoving && (sameCell(curCell, moveA) || sameCell(curCell, moveB));
  if (!cellIsMoving) {
    vec2 origCell;
    float totalRot;
    traceBackward(curCell, completedSteps, origCell, totalRot);

    bool isSlideEmpty = (activeMode == 0) && sameCell(origCell, initialEmpty);
    if (isSlideEmpty) {
      // Smoothly shrink and fade the bottom-right corner tile as the puzzle starts/finishes.
      if (emptyReveal < 0.999) {
        float cornerScale = mix(1.0, 0.72, emptyReveal);
        vec4 cornerTile = evalTile(
          fragAspect,
          curCenter,
          cellSize,
          0.0,
          cornerScale,
          origCell,
          gridSize,
          borderStrength,
          aa
        );
        cornerTile.a *= (1.0 - emptyReveal);
        outCol = blendOver(cornerTile, outCol);
      }
    } else {
      vec4 staticTile = evalTile(
        fragAspect,
        curCenter,
        cellSize,
        totalRot * HALF_PI,
        1.0,
        origCell,
        gridSize,
        borderStrength,
        aa
      );
      outCol = blendOver(staticTile, outCol);
    }
  }

  // 2. Active moving tile(s) rendered over the board.
  if (isMoving) {
    vec2 cA = cellCenterAspect(moveA, cellSize);
    vec2 cB = cellCenterAspect(moveB, cellSize);

    if (activeMode == 0) {
      // Mode A: Single piece slides smoothly from moveA into blank moveB.
      vec2 origA;
      float rotA;
      traceBackward(moveA, completedSteps, origA, rotA);
      vec2 posA = mix(cA, cB, moveT);
      vec4 slideTile = evalTile(
        fragAspect,
        posA,
        cellSize,
        rotA * HALF_PI,
        1.0,
        origA,
        gridSize,
        borderStrength,
        aa
      );
      outCol = blendOver(slideTile, outCol);
    } else {
      // Mode B: Two pieces lift, arc past each other with drop shadows, and optionally rotate.
      vec2 origA;
      float rotA;
      traceBackward(moveA, completedSteps, origA, rotA);

      vec2 origB;
      float rotB;
      traceBackward(moveB, completedSteps, origB, rotB);

      vec2 delta = cB - cA;
      float dist = max(length(delta), 0.0001);
      vec2 perp = vec2(-delta.y, delta.x) / dist;
      float lift = sin(PI * moveT);
      float arcAmp = min(cellSize.x, cellSize.y) * 0.28 * clamp(liftAmount, 0.0, 1.0) * lift;

      // Piece B (lower lift, behind piece A when crossing).
      vec2 posB = mix(cB, cA, moveT) - perp * arcAmp;
      float scaleB = 1.0 + 0.07 * clamp(liftAmount, 0.0, 1.0) * lift;
      float angB = (rotB + moveRotB * moveT) * HALF_PI;
      float shadowB = evalDropShadow(fragAspect, posB, cellSize, angB, scaleB, lift * 0.75, borderStrength);
      outCol.rgb *= (1.0 - shadowB);
      vec4 tileB = evalTile(fragAspect, posB, cellSize, angB, scaleB, origB, gridSize, borderStrength, aa);
      outCol = blendOver(tileB, outCol);

      // Piece A (higher lift, casts shadow onto both board and piece B).
      vec2 posA = mix(cA, cB, moveT) + perp * arcAmp;
      float scaleA = 1.0 + 0.16 * clamp(liftAmount, 0.0, 1.0) * lift;
      float angA = (rotA + moveRotA * moveT) * HALF_PI;
      float shadowA = evalDropShadow(fragAspect, posA, cellSize, angA, scaleA, lift, borderStrength);
      outCol.rgb *= (1.0 - shadowA);
      vec4 tileA = evalTile(fragAspect, posA, cellSize, angA, scaleA, origA, gridSize, borderStrength, aa);
      outCol = blendOver(tileA, outCol);
    }
  }

  // 3. Completion shimmer flash.
  if (flashAmt > 0.0001 && solveFlash > 0.0001) {
    float diag = (uv.x + (1.0 - uv.y)) * 0.5;
    float sweep = mix(-0.35, 1.35, flashAmt);
    float band = exp(-pow((diag - sweep) * 5.2, 2.0));
    float pulse = sin(PI * clamp(flashAmt, 0.0, 1.0));
    float shine = clamp(solveFlash * pulse * (0.20 + 0.60 * band), 0.0, 0.85);
    outCol.rgb = mix(outCol.rgb, vec3(1.0), shine * outCol.a);
  }

  gl_FragColor = outCol;
}
