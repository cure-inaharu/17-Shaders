/*{
  "ISFVSN": "2",
  "CATEGORIES": ["Color Effect", "Compositing"],
  "DESCRIPTION": "Make a selected color transparent, with adjustable threshold and edge softness.",
  "INPUTS": [
    {"NAME":"inputImage", "TYPE":"image"},
    {"NAME":"keyColor", "LABEL":"Transparent Color", "TYPE":"color", "DEFAULT":[0.0,0.0,0.0,1.0]},
    {"NAME":"threshold", "LABEL":"Threshold", "TYPE":"float", "DEFAULT":0.1, "MIN":0.0, "MAX":1.0},
    {"NAME":"edgeSoftness", "LABEL":"Edge Softness", "TYPE":"float", "DEFAULT":0.0, "MIN":0.0, "MAX":0.5}
  ]
}*/

void main() {
  vec4 source = IMG_NORM_PIXEL(inputImage, isf_FragNormCoord);
  vec3 difference = abs(source.rgb - keyColor.rgb);
  float colorDistance = max(difference.r, max(difference.g, difference.b));

  // Pixels within the threshold disappear. Softness fades pixels just outside it.
  float visibility = colorDistance > threshold ? 1.0 : 0.0;
  if (edgeSoftness > 0.0) {
    visibility = smoothstep(threshold, threshold + edgeSoftness, colorDistance);
  }

  gl_FragColor = vec4(source.rgb, source.a * visibility);
}
