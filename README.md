# 17-Shaders

VDMXで使うISFシェーダーのコレクションです。シェーダーは `shaders/` フォルダに順次追加します。

## シェーダー

- [17-Resize Glitch.fs](shaders/17-Resize%20Glitch.fs) — VIDVOXのResize Glitchをベースに、グリッチの発生頻度、表示時間、変化速度、倍率などを調整できるエフェクト。Frequencyは1秒あたりの発生回数（Hz）、Durationは1周期に対する表示時間の割合（0〜1）です。
- [17-Strobe.fs](shaders/17-Strobe.fs) — 白→黒→元映像、色反転、白の3モードを切り替えられるストロボ。Frequencyで速度、Intensityで強さを調整します。白→黒→元映像は各状態を周期の3分の1ずつ、ほかのモードは効果と元映像を半分ずつ表示します。
- [17-Ignore Alpha.fs](shaders/17-Ignore%20Alpha.fs) — 透過部分を指定した下地色で埋め、出力を完全不透明にするエフェクト。Duotoneと同じ色見本付きのピッカーから下地色をRGB/HSVで調整できます。初期色は黒です。
- [17-Color to Alpha.fs](shaders/17-Color%20to%20Alpha.fs) — 指定した色を透明にするエフェクト。Transparent Colorの初期値は黒です。Thresholdは各RGB成分の差の許容範囲（0〜1）で、値を上げるほど近い色も透明になります。Edge Softnessを上げると境界が滑らかになります。
- [17-Origami.fs](shaders/17-Origami.fs) — Modeで折り鶴（Origami Crane）と紙飛行機（Paper Plane）を切り替えられる折り紙ループ。右上へ飛び去り、左下から戻って開きます。折り鶴は羽ばたき、紙飛行機は左右の角折り→辺を2回ずつ折り込み→中央を折って翼を開く手順で組み上がり、翼を固定して滑空します。戻った後は逆順に開きます。周期、Paper Size、Motion、陰影を調整できます。Plane Widthで紙飛行機の翼幅を調整でき、初期値は幅広で短めの形です。Auto Flyを切るとManual Progressで動きを手動操作できます。映像の外側は透明です。
- [17-Drop Shadow.fs](shaders/17-Drop%20Shadow.fs) — ロゴなどの透過素材にドロップシャドウを付けるエフェクト。Shadow Color、Opacity、Angle、Distance、Blur、Spreadを調整でき、Shadow Onlyで影のみを出力することもできます。
- [17-DVD Bounce.fs](shaders/17-DVD%20Bounce.fs) — DVDスクリーンセーバーのようにロゴが画面端で跳ね返り、たまに角にぴったり当たるエフェクト。画像の透過余白を自動で検出・トリミングするため、縦長・横長・正方形などどんなアスペクト比のロゴでも手動調整なしで画面端や角にぴったり当たります。壁に当たるたびに色相が変化します（色付きロゴ向けのHue Shift、白ロゴ向けのTintモードに対応）。Logo Size、Speed、Corner Hit Assist、Auto Trim Transparent Margin、背景色（初期値は透過）を調整できます。
- [17-Photo Puzzle.fs](shaders/17-Photo%20Puzzle.fs) — Wiiの写真チャンネル風に、再生中の映像を四角タイルへ分割して自動でシャッフル⇔解決をループするエフェクト。Modeで15パズル風のスライド（Slide）、浮き上がり＋ドロップシャドウ＋90°/180°回転付きの入れ替え（Swap）、サイクルごとの交互切替（Alternate）を選べます。Columns/Rows、Move Steps、周期、タイルの隙間・ベベル、完成フラッシュを調整でき、Auto Playを切るとManual Progress（0=完成〜1=シャッフル）でLFOやフェーダーから手動操作できます。

## 使い方

`.fs` ファイルをVDMXのISFエフェクトとして読み込み、映像に適用します。各パラメーターはVDMX上で調整できます。

Changes per Secondが0のときは、グリッチ発生中はサイズと位置を固定します。値を上げると、発生中にもサイズや位置が変化します。
初期設定では4秒ごとにサイズが滑らかに変わり、次の変化までそのサイズを保ちます。Durationを1未満にすると、周期の残りは元の映像に戻ります。

## クレジット

Resize GlitchはVIDVOXのResize Glitchをベースにしています。元のシェーダーのクレジットはファイル内にも記載しています。

元の作品のライセンスは [VIDVOX-LICENSE.txt](VIDVOX-LICENSE.txt) を参照してください（出典：[VIDVOX ISF-Files](https://github.com/Vidvox/ISF-Files)）。
