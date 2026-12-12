/*{
  "ISFVSN": "2",
  "CATEGORIES": ["Color Effect", "Compositing"],
  "DESCRIPTION": "Composite the source over a selectable background color and output fully opaque pixels.",
  "INPUTS": [
    {"NAME":"inputImage", "TYPE":"image"},
    {"NAME":"backgroundColor", "LABEL":"Background Color", "TYPE":"color", "DEFAULT":[0.0,0.0,0.0,1.0]}
  ]
}*/

void main() {
  vec4 source = IMG_NORM_PIXEL(inputImage, isf_FragNormCoord);
  gl_FragColor = vec4(mix(backgroundColor.rgb, source.rgb, clamp(source.a, 0.0, 1.0)), 1.0);
}
