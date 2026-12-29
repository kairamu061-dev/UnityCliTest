# Unity CLI × Claude Code 検証ログ

環境: Unity 6000.3.28f1 / Unity CLI 1.0.0-beta.13 (最新 1.4.0) / com.unity.pipeline 1.2.0 / Claude Code 2.1.358 / Windows 11

## 1. 接続・状態取得 — OK
- `unity pipeline list --json` で Editor(port 7800) と Safe Mode 有無を確認
- `unity command editor status` で ready / playMode / autoTick 等を取得
- `unity command` 単体はタグ別件数の一覧（約 300 コマンド）。タグ名とコマンドグループ名は別物
  - 例: タグ `gameobjects` / グループ `gameobject`
- パラメーターは `unity command --query "<説明文の一部>" --detail full --json` で取得できる
  （`unity command <group>` には引数が出ない）

## 2. シーン操作 — OK
- `job batch` で Plane 作成 → Sphere 作成 → Rigidbody 追加 → 位置設定 を 1 回で実行（約 1.7 秒）
- `$1.instanceId` で前の結果を参照できる。`--dry-run true` で事前検証
- `scene get_hierarchy` で結果確認、`editor save_all` で保存

## 3. スクリプト作成・コンパイル — OK
- `Assets/Scripts/BounceCounter.cs` を作成 → `script recompile` → `script recompile_status --id` をポーリング
- beta.13 には `--wait` がない（スキルの記述は新しい CLI 前提）
- `component add --type BounceCounter` で自作コンポーネントを付けられる
- `console status` でエラー 0 を確認

## 4. Play Mode・実行時の値・キャプチャ — OK
- `editor.playmode start` → `script eval` で `bounceCount` と座標を取得（"1 / y=0.5"）
- `capture game_view --output-path` で PNG 保存 → Claude が画像を見て確認できる
- `console get` で `Debug.Log` を取得

## ハマりどころ
- PowerShell 5.1 は外部コマンドへの JSON 引数のダブルクォートを落とす → Bash を使う
- Git Bash は `/Ball` のような引数を Windows パスに変換する → `MSYS_NO_PATHCONV=1`
- `unity projects create` は非対話モードだと `--template` 必須

## CLI 1.4.0 へ更新
- `unity self-update --yes` で 1.0.0-beta.13 → 1.4.0。`unity skill refresh --yes` でローカルスキルも更新
- `script recompile --wait` が使えるようになった（1 回の呼び出しで完了まで待てる）

## 5. テスト — OK
- Test Framework 1.6.0 は依存として導入済みだったため、パッケージの追加は不要
- `Assets/Scripts/Game.asmdef`（本体）と、テスト用の asmdef を EditMode / PlayMode で 1 つずつ作成
- `test list` で 2 本認識
- `test run --mode editor`: Passed（約 1 秒）
- `test run --mode playmode --async-tests true --wait`: 1/1 Passed（約 14 秒。ドメインリロードを含む）

## 6. 失敗するテスト → 原因の特定 → 修正 — OK（CLI の不具合あり）
- `OnCollisionEnter` を `OnTriggerEnter` に書き換えてバグを入れた → PlayMode テストが失敗
- **不具合**: `--result-only` を付けると、失敗時に `test status: Unknown error` と返り、結果が取れない
  - `--json` または人間向けの出力なら、失敗メッセージ（`Expected >= 1 / But was: 0`）、スタックトレース、行番号が取れる
- 失敗時の終了コードは **6**（スキルの説明では 8）。CLI 1.4.0 / pipeline 1.2.0 で確認
- 失敗メッセージから「コールバックが呼ばれていない」→ コライダーがトリガーではない、と原因を特定し、`OnCollisionEnter` に戻した
- 再コンパイル後、PlayMode と EditMode のテストがどちらも Passed（終了コード 0）
- 教訓: テストの実行には `--result-only` を使わず `--json` を使う

## 7. ビルド — OK
- `build run --dry-run true` を実行したら `scenes: []` だった → `scene add_to_build` で SampleScene を追加
- `build run --target StandaloneWindows64 --output-path Builds/Windows/UnityProject.exe --confirm true --wait --json`
  - Succeeded / 約 75 秒 / 93 MB / エラー 0・警告 0（設定を指定しないと開発用ビルドになる）
- ビルドしたゲームを起動 → Player.log に `Ball hit Ground (count: 1)` が出た
- 起動中のゲームへの CLI 接続（`--runtime`）は失敗した。Pipeline の Runtime サポートが無効だったため

## 8. 起動中のゲームへの接続 — OK
- **訂正**: `build run` で `options` を指定しないと、Build Settings の Development 設定に従う（初期値はオフ）。7 のビルドは開発用ビルドではなかった
- `settings.runtime_pipeline set --settings '{"enable-in-development-builds":true}' --confirm true` で Runtime サポートを有効化（`--dry-run` で事前確認可）
- `build run ... --options '["Development","DetailedBuildReport"]'` でビルド（差分ビルドで約 26 秒）→ Managed に Unity.Pipeline*.dll が入った
- 起動すると exe の横に `.unity-pipeline-runtime-port` ができ、`--runtime-path <ビルドフォルダ>` で接続できた
- `runtime status`: FPS、フレーム時間、CPU/GPU 時間、ロード中のシーンなどが取れる
- `script eval`: 起動中のゲームの値の読み取りも書き換えもできる（ボールを y=5 に戻す → bounceCount が 2 になった）
- `console get`: ゲーム側のログが取れる
- ゲーム側で使えるコマンドグループは console / pipeline / runtime / script の 4 つだけ（capture は使えない）
- 注意: 開発用ビルドが起動している間は、同じ PC のプロセスがゲーム内でコードを実行できる

## 9. UI Toolkit のスクロールリスト（公式スキル create-ui）— OK
- 6000.3 には Panel Renderer がない → UI Document を使用。UI Test Framework 6.3.0 は 6000.3 でも入れられた
- シーン構成: `Launcher`（初期シーン、`SceneCatalog` アセットから項目を生成）→ `Verification/UnitList`。SampleScene は削除
- **ハマりどころ**: `script eval` 内で `EditorSceneManager.NewScene(Single)` を呼ぶと、その前に読み込んだアセットが解放される → 参照が空のまま保存される。アセットはシーンを開いた後で読み込む
- `RuntimeUITestFixture` のテストで、仮想化（150 件で行要素は 40 未満）、並び替え・絞り込み・行選択のクリック、末尾までのスクロールを確認
- 最初のキャプチャが水色一色 → 撮影前に数フレーム待つと直った
- 見た目の調整 2 回（スクロールバー・ホバー・バッジ位置 → 詳細欄の未選択表示）
- Play Mode で `NavigationSubmitEvent` をボタンに送り、Launcher ⇄ UnitList の行き来を確認
- 日本語はデフォルトのフォントで表示できた（CJK フォントの設定は不要だった）

## 10. Unity 6000.7.1f1 (LTS) へ更新 — OK
- `unity projects close` → `unity projects upgrade --to 6000.7.1f1 --yes --no-cloud`（Windows では `--wait` が使えない）
- 更新後もテストはすべて成功し、UI の見た目も同じ。パッケージは 6.7 系になった（Input System 6.7.0、UI Test Framework 6.7.0）。Pipeline は 1.2.0 のまま
- コンソールに 1 件だけ、更新中の一時的なエラーが残った: `Package Manager Window ... install.db is denied`
- **注意**: Editor を閉じると `Temp/` は消える → スキル付属のスクリプトは `AgentScripts/`（Assets の外）に移した
- UI Document から Panel Renderer に移行した。要素は `RegisterUIReloadCallback` で受け取り、version で重複を防ぐ。テスト側は `SetPanelRenderer`

## 11. UI 演出 — OK
- ユニット一覧: 画面の登場（フェードしながらせり上がる）、行が順番に出る演出、詳細欄のスライドとアイコンのポップ（ease-out-back）、ステータスのカウントアップ、SSR バッジの光の帯、SR/SSR のリング（Painter2D）
- 別シーン UiEffects: ダブルクリックで背景をぼかしたモーダルが拡大しながら開く。お気に入り登録で Painter2D のパーティクルが弾ける。キャンセル操作でも閉じる
- **ハマりどころ**:
  - テストで `PanelSimulator.IncrementCurrentTime` を使うと USS トランジションが一気に終わる → `simulate.timePerSimulatedFrameMs` で時間を進める
  - Label に子要素を足すと、子要素の大きさで寸法が決まり、高さが 0 になる → 外側を枠の要素で包む
  - Built-in レンダーパイプラインでは `backdrop-filter`（URP 専用）が使えない → 後ろにある要素に `filter: blur()` をかけた。`filter` のトランジションは Built-in でも動く
  - `script recompile` は、コンパイルエラーが残っていると中身を返さない → `console get --json` で読む
- テスト: UnitListMotionTest（数値で判定 + 連続撮影）、UiEffectsScreenTest。PlayMode 4 件・EditMode 1 件がすべて成功

## 12. UI Toolkit の新機能（記事の「uGUI より自由度が低い」点の検証）— OK
- **AnimationClip + Animator**: Panel Renderer と同じ GameObject の Animator で UI 要素を動かせた
  - バインディングの書式はドキュメントに書かれていない → 実行中に `AnimationUtility.GetAnimatableBindings` で調べた
  - 指定先は `PanelRenderer` 型、パスは空、プロパティ名は `#screen/#card/#icon/Scale.x` の形（名前の付いた要素を親からたどる）
  - 使えるチャンネル: `Translate.y.value`、`Rotate`、`Opacity`、`Filter.0.p0` など
  - Idle と Claim のステート遷移（トリガー）まで動いた
- **UIAnimationClip**: 中身はただの AnimationClip（非公開の `animationClip` プロパティ）。指定先は `PanelRenderer` 型、パスは空、プロパティ名は `Rotate` など（割り当てた要素から見た相対パス）
  - 作成は内部の `UIAnimationClipFactory.CreateNewAsset` を使った
  - USS の `animation: url(...) 2s infinite` で再生でき、`animation-play-state: paused` で止まる
- **カスタムフィルター**: 自作のウェーブシェーダーと FilterFunctionDefinition を作り、Built-in レンダーパイプラインでも動いた。引数は C# から毎フレーム更新
- **パーティクルを UI と UI の間に出す**: RenderTexture を使う回避策で動いた
  - **落とし穴**: 標準のパーティクル用マテリアルはアルファを書き込まない → UI 側では透明になり見えない → アルファも書き込むシェーダー（FX/ParticleToUI）を作った
  - ピクセル数での判定: カードの上 1,557 / ポップアップの下 0
- **ワールドスペース UI**: Panel Settings を WorldSpace にして 3D 空間に置けた。奥のパーティクルは看板に隠れる（看板の内側 0 / 外側 6,070 ピクセル）。手前のパーティクルは看板の上に出る
- **文字化け**: テキストのフォント設定が初期のままだと、日本語は OS のフォント（中国語用の Microsoft YaHei）で描かれる。アトラスが 4 枚に増えたところで、文字が欠けて崩れた
  - → Noto Sans JP（OFL ライセンス）をプロジェクトに入れ、PanelTextSettings の標準フォントにした（アトラス 4096）
  - 残った問題: 可変フォントのため太字が効かない
- `d3d12: failed to wait for fence` は 1 回だけ。自作フィルターを作る前に出ており、その後は再現していない

## 13. 残りの項目（太字・Timeline・URP）— OK
- **太字**: Noto Sans JP の可変フォントは、Unity では一番細い Thin として読み込まれる。FontEngine には太さを選ぶ API がない
  - → 通常の太さと太字のファイルが分かれた BIZ UDPGothic（OFL）に切り替えた
  - 太字版は通常版の `fontWeightTable[7]` に登録（配列の要素を直接書き換える）。`-unity-font-style: bold` が効くようになった
  - ttc の書体番号の指定は効かず、0 番の BIZ UDGothic のまま
  - `NotoSansJP-VF.ttf` は Editor が使用中で削除できず、残っている
- **Timeline**: PlayableDirector と AnimationTrack 3 本で、帯・星・キャプションを時間をずらして再生
  - Animator は UI の親 GameObject に置く。カーブのパスは子 GameObject の名前
  - 同じ PanelRenderer を、報酬ボックスの Animator と同時に動かせた
  - **落とし穴**: name の付いていない要素はパスに含まれない（`tl-stars` に name を付けるまで星が動かなかった）
- **URP**: com.unity.render-pipelines.universal 17.7.0 を追加。URP アセットを作り、GraphicsSettings に設定（Quality の上書きは外した）
  - ワールドスペースのパーティクルを URP の ParticlesUnlit に替えた。自作の CG シェーダー（ParticleToUI・WaveFilter）はそのまま動いた
  - 既存のテスト 6 件はすべて成功
- **UI Shader Graph**: Shader Graph の「UI Toolkit Shaders」サンプルを取り込んだ。Tech Grid（背景）、SciFi Button、Progress Circle を、サンプルの Manipulator で要素に適用（`style.unityMaterial`）
- **backdrop-filter**: 流れる背景の上で `blur(12px)` と、サンプルの Pixelation フィルターを試した
  - ピクセルでの判定: 輪郭の強さ 0.049 → 0.012、隣と同じ色の割合 0.78 → 0.96
  - 要素ごとぼかす `filter: blur` と並べて比べられる
- PlayMode テスト 7 件・EditMode テスト 1 件がすべて成功

## 14. デバッグ表示（FPS・描画回数など）— OK
- `DebugStatsOverlay`: `RuntimeInitializeOnLoadMethod` で自動的に作られ、DontDestroyOnLoad で全シーンに出る。`Debug.isDebugBuild` のときだけ（Editor と開発用ビルド）
- 表示項目: FPS、1 フレームの時間（平均・最大）、CPU メインスレッドの時間、GPU の時間（FrameTimingManager。Player Settings の Frame Timing Stats をオン）、Draw Calls、SetPass、Triangles、メモリ、GC 確保量（1 フレームあたり）
  - 計測値は `ProfilerRecorder` で取得。F3 キーで表示を切り替え。すべての要素が `pickingMode = Ignore` なので、下の UI をクリックできる
- 専用の PanelSettings（`Resources/DebugOverlay`、sort order 1000）で最前面に表示
- **ハマりどころ**:
  - URP では "Batches Count" が常に 0 → 表示から外した
  - Unity 6.7 では `DEVELOPMENT_BUILD` の記号が非推奨（UAC0009）→ `Debug.isDebugBuild` で判定
  - 背景が半透明だとゲーム側の文字が透けて見える（合成がリニア空間で行われるため、見た目では強めに透ける）→ 不透明度 0.95
  - オーバーレイがピクセルで判定するテストの計測範囲に重なって、テストが失敗した → 計測中は非表示にする
  - CLI はテストが失敗すると `test status: Unknown error` を返す（`--json` でも返った）
- 表示の更新間隔を 0.5 秒にした
- 後から変更: デフォルトは非表示（F3 で表示）。テストは終わったら非表示に戻す
- **Batches**: URP には実行時に読める Batches の計測値がない（"Batches Count" はハンドルの一覧に存在しない。Dynamic/Static/Instanced の各値は 0）。Frame Debugger の Batches は Editor 専用
  - → Editor のときだけ `UnityStats.srpBatcherDrawCalls` と `srpBatcherInstances` を「SRP Batcher*」として表示
  - 立方体 40 個: SRP Batcher の描画数 42 / オブジェクト 42、SetPass は 6 → 11 にとどまる（SRP Batcher は描画回数を減らすのではなく、描画ごとの準備を減らす仕組み）

## 15. 編成（6 スロット・ドラッグ＆ドロップ）— OK
- ユニット一覧の上に 6 スロットの編成バーを追加。左側に編成数・コスト（上限 80 とゲージ）・総戦力を表示。保存はメモリ上だけ（シーンを出入りすると空に戻る）
- 構成:
  - `Formation`（UI を持たないモデル。配置・入れ替え・外す・コスト判定）
  - `UnitDragManipulator`（PointerManipulator）
  - `FormationDragController`（ゴースト・当たり判定・ハイライト）
  - `FormationBar`（表示とドロップ時のルール）
- 操作:
  - 一覧からスロットへドラッグ: 配置。埋まっているスロットに落とすと置き換え。編成済みのユニットなら移動になり、重複しない
  - スロットから別のスロットへ: 入れ替え
  - スロットからスロットの外へ: 編成から外す
  - コストが上限を超えるドロップ: スロットが赤くなり、離すとスロットが揺れてトーストを表示
- **設計のポイント**:
  - ListView の行は再利用されるので、マニピュレーターは `makeItem` で 1 回だけ付ける。ユニットは押した時点で `row.userData` から読む
  - 8px 動くまではポインターをキャプチャしない → 普通のクリックで行の選択がそのまま効く
  - ゴーストは画面全体を覆う drag-layer（`picking-mode="Ignore"`）に置き、`translate` で動かす。当たり判定は `worldBound.Contains`
- **テストで見つかったバグ**: キャプチャ前の素早い移動で 1 回目の移動イベントがもう行の外だと、行がイベントを受け取れずドラッグが始まらない
  - → 押してから閾値を超えるまでは、パネルのルートで TrickleDown の移動とアップを監視するよう修正
  - UI Test Framework の `MouseMove(from, to)` は 9 段階で動かすので、距離が長いと再現した
- レビューで直したところ:
  - 画面右端でゴーストがはみ出す → 画面内に収める（傾きの分も考えて余白 12px）
  - 前回の拒否トーストが次のドラッグ中も残る → ドラッグ開始時に消す
- テスト:
  - EditMode `FormationTests`（8 件、ルール）
  - PlayMode `FormationDragTest`（UI Test Framework の疑似マウスで 8 つの手順）
  - 全体: EditMode 9/9、PlayMode 9/9

## 16. ユニット一覧をカードのグリッドに — OK
- 一覧の要素を TCG 風の縦長カード（156×232）にして、横に並べた
  - カードに表示する内容: 左上にコスト、右上にレア度、属性色のアート枠、名前、ロール・属性、Lv と戦力
  - 枠の色: レア度の色。選択中のカードは水色
- **UI Toolkit にはグリッド表示のコレクションビューがない**（6.7 の公開型を調べても `ListView`/`TreeView`/`MultiColumn*` のみ）
  - → ListView の 1 項目を「カード N 枚の行」にする方式（`UnitGridPresenter`）
  - 見えている行だけが作られる仕組み（virtualization）はそのまま。150 体で行の要素 5 個、カード 30 枚
- 列の数は ListView の `GeometryChangedEvent` で幅から計算する（今の画面では 6 列）
  - 列の数が変わると行を作り直し、先頭に見えていたユニットへスクロールし直す
- 選択は ListView ではなくプレゼンター側で持つ（`selection-type="None"`）。カードを押した時点で選択し、ダブルクリックで ItemChosen
  - 押した時点で選択するので、ドラッグを始めたカードの詳細も表示される
- 登場の演出: カードが斜めに順番に出てくる（列 + 行で遅らせる）
- ドラッグ＆ドロップの編成はカード単位でそのまま使える（マニピュレーターはカードを作るときに 1 回だけ付ける）
- UiEffects の画面は今までの 1 行リスト（`UnitListPresenter` と `UnitRow.uxml`）のまま
- 制約: ListView のキーボード操作（上下キーで選択を移す）は使えなくなった
- テスト: EditMode 9/9、PlayMode 9/9（一覧のテストはカードに合わせて書き換えた）

## 17. 並び替え・絞り込みを別ウィンドウに（タブ付きモーダル）— OK
- 一覧の上のボタン列を「絞り込み」「並び替え：○○」「降順 ▼」の 3 つにした
  - 絞り込みのボタンは絞り込みタブ、並び替えのボタンは並び替えタブでウィンドウを開く
  - 降順・昇順はウィンドウを開かずに切り替えられる
  - 絞り込み中は左に「絞り込み中：ヒーラー / 火・水」のように表示し、絞り込みボタンが黄色になる
- ウィンドウ（`UnitViewDialog`）はモーダルで、タブには **UI Toolkit 標準の `TabView` / `Tab`** を使った
  - 並び替え: 8 項目（戦力・レベル・レア度・コスト・HP・攻撃・防御・入手順）と、降順か昇順か
  - 絞り込み: ロール・属性・レア度の複数選択。グループごとに「すべて選択／すべて解除」
  - 同じグループ内の値はどれかに当てはまれば表示、グループ同士はすべてに当てはまるものだけ表示
  - 下に該当数を表示。0 体のときは「条件に合うユニットがいません」と出して、決定を押せなくする
  - 変更は控えに対して行い、決定で反映。キャンセル・×・背景を押すと何も変えずに閉じる
  - 開くときはフェードと拡大で表示
- 条件は UI を持たない `UnitViewSettings` にまとめた（EditMode テスト 6 件）
- **TabView のハマりどころ**:
  - ヘッダーの行は横スクロールの入れ物なので、`flex-grow` でヘッダーを広げられない（幅 0 になってクリックできなかった）→ 固定幅にする
  - スクロール用の ◀▶ ボタンは TabView がコードで `style.display` を設定する。インラインのスタイルなので USS では消せない
    - → TabView が触らない `visibility` を Hidden にする
  - 選択中のタブは `.unity-tab__header:checked` で装飾できる
- USS は属性セレクター（`[name^=…]`）も `:not()` も使えない
- テスト: EditMode 15/15、PlayMode 9/9
  - 状態のテストで次を確認: 開く／タブの切り替え／決定前は反映されない／0 体だと決定できない／キャンセル／背景で閉じる

## 18. ストーリーマップ（タップで物語、道が伸びて次のステージ）— OK
- 新しいシーン `StoryMap`（ランチャーから開く）
  - 2D のマップに 5 つのステージのアイコンが一直線につながる。分岐はなし。進行はメモリ上だけ
- 流れ:
  1. 光っているアイコンをタップすると物語ウィンドウが開く
  2. 1 行ずつ文字送りで表示し、タップで進む。スキップあり
  3. 終わるとそのステージをクリアにし、CLEAR のスタンプが付く
  4. アイコンから次のステージへ道が伸びる（0.9 秒）
  5. 道の先に次のアイコンがポップする
  - 5 つ目まで終わると「全ステージクリア！」。「最初から」でやり直せる
- 描画はすべて UI Toolkit:
  - マップ（海・格子・大陸・森・砂漠・川・山）は Painter2D の `StoryMapBackground`
  - 道は `StoryPathLine`。Painter2D には線を途中まで描く機能がないので、曲線を 48 点に分けて、長さの割合まで描く。先端に白い点
  - 位置はアイコンも道も 0〜1 の同じ座標なので、画面サイズが変わってもずれない（テストで道の終点とアイコンの中心の差 < 4px を確認）
- **設計のポイント**:
  - 進行（`StoryProgress`、UI なし）を先に確定し、演出は見た目だけ。リセットやリロードのときは演出を止めて、進行から表示を作り直す
  - 道が伸び終わるまで、次のアイコンは `display: none` にしてタップできないようにする。演出中のタップは無視する
  - アイコンの位置は大きさ 0 のアンカーで決めて、中身はその周りに置く → ポップは scale と opacity だけで済む（中央に寄せるための translate とぶつからない）
  - 動きはすべてパネル時間（`schedule` の `deltaTime`）で動かすので、テストで時間を少しずつ進めて途中の値を確認できる
- ハマりどころ:
  - Painter2D の `QuadraticCurveTo` で閉じた形の最後に `ClosePath` を呼ぶと、要素の角から余分な線が描かれた → 曲線が始点に戻っているので ClosePath は呼ばない
  - タップしたボタンにフォーカスが残り、共通スタイルの青い枠が付く → `:focus` を上書き
- テスト:
  - EditMode `StoryProgressTests`（5 件）
  - PlayMode `StoryMapTest`。確認したこと:
    - 最初は 1 つだけ表示
    - 隠れたステージはタップできない
    - 文字送りの途中の値、タップで行を最後まで表示、次の行へ進む
    - スキップでクリア、演出中のタップは無視
    - 道の進み具合: 0.11 → 0.31 → 0.55 → 0.79 → 0.95
    - 次のアイコンのポップ
    - クリア済みを再生しても進まない
    - 5 つ目のあとの全クリア表示、最初から
  - 全体: EditMode 20/20、PlayMode 10/10

## 19. ストーリーマップを量産できる形に（データで追加）— OK
- マップ 1 枚を `StoryMapAsset`（ScriptableObject）1 つで表す。中身:
  - 海の色
  - 地形レイヤー（Land / Area / River / Trees / Peaks を順に描く）
  - 話す人と色
  - ステージ（名前、0〜1 の位置、ひとつ前のステージからの道の曲がり具合と描き方（道 / 点線の航路）、物語の行）
  - → 新しいマップはアセットを足すだけで作れる。コードは変えない
  - （訂正: この時点ではマップの一覧がシーンに直接保存されていて、ゲームに出すにはシーン側でも登録が必要だった。20 章でカタログを用意して解決）
- 画面の上にある「第1部 / 第2部 / 第3部」のボタンでマップを切り替える。ボタンには各マップの進み具合（例: 1/7）を表示し、進行はマップごとに別々に持つ
- 作ったマップ（`Assets/Data/StoryMaps/`）:
  - 第1部「星見の塔へ」: 大陸がひとつ、5 ステージ（これまでの内容をデータに移した）
  - 第2部「群島をめぐる航海」: 島が 5 つ、7 ステージ。島から島へは点線の航路、同じ島の中は道
  - 第3部「雪嶺の頂へ」: 雪山、4 ステージ。ジグザグに登っていく
- アセットは `AgentScripts/setup-story-maps.cs` で作った（Inspector でも編集できる）。このスクリプトは再実行すると編集内容を上書きしてしまうため、20 章で削除した
- **量産のためのデータチェック**（EditMode `StoryMapAssetValidationTests`）: プロジェクトにある StoryMapAsset をすべて自動で調べる
  - アイコンが陸の上にあるか
  - 画面の端に寄りすぎていないか
  - アイコン同士が 130px 以上離れているか
  - どのステージにも物語の文章があるか
  - 話す人全員に色が決まっているか
- 見た目で直したところ:
  - 雪の上でステージ名が読めない → どの地形でも読めるよう、名前を暗い背景の上に置く
  - 「全ステージクリア！」が真ん中のアイコンと重なる → 下の端に移動
- ハマりどころ:
  - セットアップスクリプトで `OpenScene` の前に読み込んだアセットは、シーンを開くと読み込みが外れる。そのまま設定すると参照が空で保存され、実行時に NullReferenceException になった → シーンを開いた後にパスから読み込み直す（以前の NewScene と同じ問題）
  - `EditorUtility.CopySerialized` はオブジェクトの名前もコピーするので、新しく作ったインスタンスの空の名前で上書きされる → コピーした後に名前を設定し直す
- テスト: EditMode 33/33、PlayMode 10/10
  - `StoryMapTest` に追加したこと:
    - 3 つのマップでアイコンの数が違う
    - 点線と道の使い分け
    - マップごとに進行が別々
    - 道が伸びている途中で切り替えても、進行はそのまま残る

## 20. Story Map Editor（StoryMapAsset を見ながら編集するエディタツール）— OK
- シーンではなく **EditorWindow** にした（アセットの編集なので、Play せずに使えて、Undo と保存もそのまま効く）
  - 開き方: メニューの Tools > Story Map Editor、マップのアセットをダブルクリック（`[OnOpenAsset]`、6000.7 では `EntityId` 版）、Inspector の「Story Map Editor で開く」ボタン
- 左側の地図: ゲームと同じ `StoryMapBackground` と `StoryPathLine` を、ゲームと同じ大きさ（1856×920）で描き、ウィンドウに合わせて縮小する。道や海岸線の太さとアイコンの間隔がゲームと同じ割合で見える
  - ステージ: ドラッグで移動
  - ◆: ドラッグで道の曲がり具合を変える。曲線の中間点から曲がり具合を逆算する: `Bend = 2·dot(p − 中点, 横方向) / |横方向|²`
  - 地形: レイヤーを選ぶと点と元の形（直線でつないだ線）が出る。点はドラッグで移動、地図をダブルクリックで一番近い辺に追加、Delete で削除
  - 問題のあるステージは赤い枠
- 右側のパネル:
  - チェック（クリックするとそのステージを選ぶ）
  - マップ設定（部の名前・タイトル・海の色・話す人と色）
  - ステージと地形レイヤーの一覧（ドラッグで並べ替え、＋で追加、−で削除）
  - 選んだもの（ステージまたはレイヤー）の詳細。項目名とドロップダウンの選択肢は日本語（`InspectorName`）
  - 物語の行は専用の表示（PropertyDrawer）で、「話す人＋文章」を 1 段で編集できる
- 新規マップ…: 問題のない雛形（島がひとつ、ステージ 2 つ、仮の文章）を作って **カタログに追加** する → ゲームに次の部として出る
- 準備として直したこと:
  - **`StoryMapCatalog`**（ScriptableObject）を作った。ゲームはこのカタログからマップを読む。テストでは、カタログにすべてのマップが入っていることも確認する
  - チェックのルールを **`StoryMapValidator`**（Game アセンブリ）に移した。エディタの警告とテストが同じルールを使う。ルールが正しく検出するかのテストも追加
  - `StoryPathLine` の From・To・Bend・Dashed を変えたら描き直すようにした
  - 再実行すると上書きしてしまう `setup-story-maps.cs` は削除し、カタログを作るだけの `setup-story-catalog.cs` に置き換えた（すでにあるデータは変えない）
- **作り方のポイント**:
  - 変更はすべて 1 つの SerializedObject を通し、`TrackSerializedObjectValue` で更新する。地図・パネル・Undo が同じ経路を通る
  - 1 回のドラッグを 1 回の Undo にまとめる（`Undo.IncrementCurrentGroup` と `CollapseUndoOperations`）
  - 地図がポインターの入力をまとめて受け、ハンドルとの当たり判定は自分で行う。そのため、ドラッグの途中でハンドルを作り直してもドラッグが続く
  - ウィンドウを開いているマップは `[SerializeField]` で持つので、再コンパイル後も同じマップが開いたまま
  - アセンブリは `Assets/Editor/StoryMap/Game.Editor.asmdef`（Editor 専用）
- ハマりどころ:
  - ゲーム用の USS は Editor で読み込まれないので、道の要素の大きさが 0 になって描かれなかった → 大きさをコードで直接設定する
  - 配列をバインドした ListView には配列の大きさの欄が出る → `showBoundCollectionSize = false`
  - リストの＋は最後の要素をコピーする → 追加したステージは名前と物語を空にする（テストで確認）
- テスト: EditMode `StoryMapEditorWindowTest`（`EditorWindowUITestFixture`、メモリ上のマップを使う）6 件
  - 雛形に問題がないこと
  - ステージのドラッグと、1 回の Undo で元に戻ること
  - ◆のドラッグで曲がり具合が変わること
  - 地形の点の移動・追加・削除
  - 海に出したステージに警告が出て、警告をクリックするとそのステージを選ぶこと
  - 追加したステージが空で始まること
- 通しの確認: 新規マップ…（`CreateMap`）で第4部を作る → 実際の StoryMap シーンに「第4部 0/2」が出て遊べた → 確認後、カタログとプロジェクトから削除
- 全体: EditMode 35/35、PlayMode 10/10

## 21. ストーリーマップのカメラ（拡大・ドラッグ移動・ホイール）と解放演出

- 依頼: マップに入ったら最新のノードに寄せて、全体の約 40% が見えるように拡大する。ドラッグで見える範囲を動かし、ホイールで拡大縮小する。次のノードを解放するときは、カメラが伸びる線を追い、アイコンが上から Y 軸に 1 回転しながら落ちてくるようにする
- 決めたこと（相談済み）: 40% は横幅で測る（2.5 倍）。ピンチ操作は後回し。演出はタップで飛ばせる
- 作ったもの: `StoryMapCamera`（カメラ本体）と `StoryMapPanManipulator`（入力）
  - マップを「ワールド」要素（`map-world`）に入れ、枠（`map-frame`）で切り取る
  - 拡大するときは、ワールドの **大きさそのもの** を変える。Painter2D の地形と道がその大きさで描き直されるので、拡大してもぼやけない（transform の scale で拡大すると、輪郭のアンチエイリアスまで引き伸ばされる）
  - 移動は translate だけで行う（レイアウトの再計算が起きない）
  - アイコンと道の太さは √拡大率 で大きくする（2.5 倍のとき約 1.58 倍）。マップほどは大きくしないので、寄っても数ステージ分が収まる
  - 地図の外は映さない。ドラッグで端を越えると、動きが鈍くなる（ラバーバンド）。指を離すと戻る。離したあとは少し滑る（慣性）
  - ホイールはマウスの位置を中心に拡大縮小する（1〜3 倍）
  - 最初に表示する位置: 今のステージから、次のステージの方向へ 1/4 寄せた点。クリア済みのマップは全体を表示する
- 解放演出の流れ:
  1. 物語を読み終える
  2. 必要ならカメラがクリアしたステージに戻る（最大 450ms）
  3. 道が伸び、カメラが線の先を少し遅れて追う。伸びる時間は道の長さで決まる（0.6 px/ms、700〜1600ms）
  4. 新しいアイコンが上から落ちる（650ms）
  5. 着地する（420ms）：つぶれて跳ね、地面に輪が広がり、カメラが少し揺れる
  6. カメラが次の休み位置へ移る
  - 最後のステージをクリアすると、マップ全体まで引いてからバナーを出す
- **Y 軸回転について**: UI Toolkit は 2D の回転しかできない。そこで、横幅を |cos(角度)| で縮めたり広げたりし、裏を向いている間は無地の裏面（`story-node--back`）を見せている。1 回転の中で、真横を向く瞬間が 2 回ある
- ハマりどころ:
  - アイコンのボタンがポインターをつかんでいると、指を離したイベントが枠に届かないことがある。そのため、押している状態が残ってしまった（次の押下も無視された） → 押すたびに状態を最初からやり直す。ボタンが押されていない移動が来たら、押していた状態を終える
  - 枠は押下を TrickleDown で先に受ける。演出中のタップはスキップに使い、その押下ではアイコンが開かないようにする（`PressWasConsumed`）
  - **追記**: 1 回のタップでスキップされると驚く、との指摘を受けて、**ダブルタップ** でスキップするように変えた。1 回目のタップでは何も起きない。判定には UI Toolkit の `clickCount` を使い、取れない場合は 400ms 以内・40px 以内の 2 回目の押下で判定する。テストでは、1 回のタップでは演出が続くこと、`DoubleClick` でスキップされること、どちらでもアイコンが開かないことを確認
  - 道を 48 本の LineTo で描くと、つなぎ目に 1 ピクセルの穴が開いた（等倍でもあったが、拡大で目立つようになった）。角の結合を Miter に変えても直らなかった → 区間ごとに同じ 2 次曲線を切り出し、`QuadraticCurveTo` 1 回で描く（制御点はブロッサムで求める）。キャプチャで穴が 0 になったことを確認
  - ホイールのテストをマップの端で行うと、端で止まる正しい動きのせいで、マウスの下の点がずれた → テストはマップの中央で行う
- テスト（`StoryMapTest` に追加）:
  - 開いたときの拡大率が 2.5、見える範囲が 0.4、最初のステージが画面内にある
  - 200px のドラッグで、中心が計算どおり動く（0.200 → 0.248）
  - アイコンの上から始めたドラッグでは物語が開かない
  - 端を越えて引っ張ると戻る
  - ホイールで、マウスの下の点が動かない（0.54, 0.53 → 0.54, 0.53）。最小 1・最大 3 で止まる
  - 線の先が、伸びている間ずっと画面内にある
  - 落下の高さ: -360 から 0 まで、上に戻らずに落ちる
  - 落下中の横幅: 一度 0.2 未満（真横）になり、裏面も表示される
  - 着地後は状態が元に戻る
  - カメラが休み位置に止まる
  - 演出中のタップでスキップでき、そのタップではアイコンが開かない
  - クリア後は拡大率 1 になる
- 全体: EditMode 35/35、PlayMode 10/10（全体実行では、`DebugStatsOverlayTest` の CPU 時間が 0 になって 1 回失敗した。単体で再実行すると通った。Editor がバックグラウンドにあったときのタイミングの問題で、今回の変更とは関係ない）

## 22. Story Map Editor: コピーを編集し、Apply で保存する

- 依頼: エディタでアセットを直接変えずに、一時的に保持して Apply ボタンで保存したい（あわせて、エディタで試しにいじった第1部の変更は破棄：`git checkout` のあと強制再インポートして、メモリ上も元に戻したことを確認）
- 仕組み:
  - 開いたマップの **コピー**（`Instantiate`、`HideFlags.DontSave`）を作り、地図・サイドパネル・Undo はすべてコピーの SerializedObject を通す。アセットは Apply まで変わらない
  - **Apply（保存）**: `JsonUtility.FromJsonOverwrite` で、コピーの内容をアセットに書き込む（スクリプトのフィールドだけを写す。`CopySerialized` と違い、名前と HideFlags は写らない）。そのあと `SaveAssetIfDirty` で保存する。Apply 自体も 1 回の Undo で戻せる
  - **Revert（破棄）**: コピーを、保存されている状態に戻す
  - 未保存かどうかは「コピーとアセットの中身が違うか」で判定する（JSON を比べる）。Undo で保存時の状態に戻せば、未保存ではなくなる
  - 未保存の間は、タブ名に「*」が付き、Apply が青くなる。`hasUnsavedChanges` を立てるので、ウィンドウや Unity を閉じるときは Unity 標準の確認が出る（保存を選ぶと `SaveChanges` から Apply する）
  - 別のマップを開く（ダブルクリック、欄で選ぶ、新規マップ）ときに未保存の変更があれば、「保存して開く／保存せずに開く／キャンセル」を聞く
  - コピーはウィンドウにシリアライズして持つので、再コンパイル（ドメインリロード）しても未保存の編集が残る（codeLoadCount 213→214 で確認）
- 実アセットでの確認（第3部）: 名前を変えるとタブが「*」になる → この時点でファイルは変わっていない（git で差分なし） → Apply すると、ファイルのその 1 行だけが変わり、名前とフラグもそのまま → 確認後、git で元に戻した
- ハマりどころ: `TrackSerializedObjectValue` は次の Editor 更新で通知される。そのため、変更した直後に読むと、まだ未保存になっていない
- テスト: `StoryMapEditorWindowTest` に 1 件追加（合計 7 件）
  - 編集はコピーだけに入る
  - 未保存の表示が出る（`hasUnsavedChanges`、タブ名の「*」、Apply が押せる）
  - Undo で戻すと未保存ではなくなる
  - Revert で保存時の状態に戻る（地図の表示も戻る）
  - Apply でマップに反映され、名前とフラグはそのまま
- 全体: EditMode 36/36、PlayMode 10/10

## 23. アドベンチャーゲームの画面（Adventure シーン）

- 依頼: 左上に情報、背景、下にテキストエリア、中央にキャラの一枚絵。キャラはいろいろなアニメーションをする
- シーン: `Assets/Scenes/Verification/Adventure.unity`（Launcher に「アドベンチャー」として追加し、ビルドにも入れた）。作成は `AgentScripts/setup-adv-scene.cs`（シナリオはまだ無いときだけ作るので、編集した内容は消えない）
- **絵は仮のもの**: プロジェクトに使える絵がなかったので、`AgentScripts/generate-adv-art.cs` で、オリジナルの仮の絵をスクリプトで描いた（符号付き距離でアンチエイリアス付き）
  - キャラ「ミナ」の立ち絵: 768x1152、透過、5 表情（normal / smile / surprised / angry / sad）
  - 背景: 1920x1080、教室（夕方）・夜の通り・屋上の 3 枚
  - 置き場所は `Assets/Data/Adventure/Art/`（Sprite）。本物の絵にするには、シナリオアセットの立ち絵・背景の Sprite を差し替えるだけでよい
- データ: `AdvScenario`（ScriptableObject）
  - 登場人物: 名前・色・表情ごとの立ち絵。声だけの人物は立ち絵なしでよい
  - 背景: id と画像
  - 行: 次の項目を持つ。空の項目は「そのまま」。項目名と選択肢は日本語（`InspectorName`）
    - 話す人・文章
    - 背景・切り替え方（クロスフェード／暗転／すぐ切り替え）
    - 場所・時刻
    - キャラの登場・退場・位置（左・中央・右）・表情・動き
    - 画面効果（フラッシュ・画面の揺れ）
  - サンプル `Episode1.asset`（第1話　放課後の約束、26 行）で、すべての動き・効果・切り替えを使っている
  - `AdvScenarioValidator`: 知らない話す人・ない背景・ない表情・登場前の動き・空の文章・1 行目に背景がない、を検出する。EditMode テストで、すべてのシナリオに対して実行する
- キャラの表示（`AdvCharacterView`）: 役割ごとに入れ子の要素に分けたので、動きが打ち消し合わずに足し算になる
  - slot: 立ち位置、登場（少し下から浮き上がりつつフェードイン）、退場
  - action: 1 回だけの動き
    - ジャンプ、はしゃぐ（2 回跳ねる）、うなずく、首を振る、びっくり、ぷるぷる、近づく、しょんぼり、くるっと回る
    - くるっと回るのは、横幅を cos で縮めたり広げたりして見せている（裏返る間は左右が反転する）
  - idle: 呼吸（足元から少し伸び縮み）と、わずかな揺れ。止まることはない
  - image: 表情のクロスフェード（180ms）と、色合い（ほかの人が話している間は少し暗くする）
  - 回転と拡大の中心はすべて足元（`transform-origin: 50% 100%`）。これらのプロパティは毎フレームコードで直接設定し、USS のトランジションは付けていない
  - 立ち絵の高さは画面の高さの 96% で、画面の下端に立つ。そのため画面の縦横比が変わっても収まる
  - 動き・効果は、すべてパネル時間のスケジューラで動く
- タップ: 文章を表示している途中なら、全文を表示する。表示し終わっていれば、次の行へ進む
  - **タップしても、キャラの動きは途中で止まらない**（前回、スキップでびっくりすると言われたことを反映した）
  - 次の行の動きは、今のポーズからなめらかにつなぐ（150ms）
  - 暗転の間だけ、タップを受け付けない
- そのほかの機能:
  - 左上の情報: 話数・場所・時刻。変わるとスライドして入ってくる
  - ログ: それまでの行の一覧
  - オート: 読み終わってから 1.1 秒＋1 文字 25ms で、次の行へ進む
  - 非表示: ウィンドウを隠す。次のタップで元に戻り、行は進まない
  - **演出テスト**: すべての動き・表情・登場と退場・位置・暗くする・画面効果・背景を、ボタン 1 つずつで試せるパネル
- 共通化: StoryMap の物語ウィンドウにあった文字送りの処理を、`UiTypewriter` に切り出した。ストーリーマップとアドベンチャーの両方で使う（StoryMapTest も通っている）
- ハマりどころ:
  - 最初の行は、テストがパネル時間を制御し始める前に表示が始まっていた。そのため、最初の更新で大きな時間が一度に進み、全文がすぐ表示されてしまった → テストでは、制御を始めてから `Restart()` する
  - 立ち絵の大きさを `worldBound` で測ると、呼吸による拡大まで含まれてしまう → 拡大のかからない slot の大きさで測る
  - USS トランジションは、クラスを変えた次の更新から始まる → 大きく時間を進める前に、1 フレーム進める
- テスト:
  - PlayMode `AdventureTest`:
    - 最初の行（背景・場所・時刻・ナレーション）
    - 登場の途中（presence 0.55、20px 下）と、完了後
    - 立ち絵の大きさと位置（顔がウィンドウより上にあること）
    - ほかの人が話す間は暗くなること
    - タップでポーズが飛ばず、動きも止まらないこと
    - 動きの途中で次の動きを始めても、つながること
    - 9 種類の動きが静止状態から動き出して、ちょうど静止状態に戻ること。その間も呼吸が続くこと
    - 表情のクロスフェードと、位置の移動
    - 暗転中はタップを受け付けないこと、暗転で背景と場所が変わること
    - ログ・非表示・オート
    - 終わりの表示と、もう一度
  - EditMode `AdvScenarioTests`: すべてのシナリオに問題がないこと、検証ルールが各種のミスを検出すること、すべての動きが静止状態で始まって静止状態で終わること
- 実際の Play でもキャプチャして確認した（左上の情報が最初から出ること、コンソールのエラー 0）
- 全体: EditMode 39/39、PlayMode 11/11

## 24. 文章の一部の色を変える（リッチテキストと【】の強調）

- 依頼: テキストの一部だけ色を変えたい。さらに、【】で囲むと強調される書き方も入れたい
- UI Toolkit の Label はリッチテキストに対応している（`<color=#…>`、`<b>`、`<size=…>`、`<mark=…>` など。`enableRichText` は最初から有効）
- 問題点: 文字送りは文字列を先頭から 1 文字ずつ切り出していた。そのため、入力の途中でタグの書きかけ（`<col` など）が見えてしまう
- `UiRichText` を追加した:
  - `Format`: `【流星群】` を、かっこごと強調色（#ffd54a）の `<color>` で囲む。手で書いたタグはそのまま残す。閉じていない【はそのまま表示する
  - `VisibleLength` と `Slice`: タグを文字数に数えずに、「見える文字が n 文字目まで」の部分を、それより前のタグも含めて切り出す
    - 開いたまま閉じていないタグは、そのまま行の最後まで効く。そのため、色付きの部分は最初の 1 文字目から色付きで表示される
    - `<` の直後が空白・改行の場合や、40 文字以内に `>` がない場合は、ただの文字として扱う
- `UiTypewriter` は、これを使って文字を送るようにした（タグは時間を使わずに一度に入る）。ストーリーマップの物語ウィンドウ、アドベンチャーのテキストウィンドウ、ログの 3 か所すべてに効く
- チェック: `【` と `】` の数、`<color` と `</color>` の数が合わない行を、エラーとして検出するようにした
- サンプル（Episode1）の文章を変更した: 7 行目 `【流星群】`、14 行目 `<color=#ff9cc6>7時に正門</color>`、24 行目 `<b>一緒に</b>`
- 反省: Play 中だと確認しないまま、再コンパイルとアセットの書き換えをしてしまった。以後は、再コンパイルやテストと同じコマンドの中で playMode を確認し、Play 中なら何もしない
- テスト:
  - EditMode:
    - `Format` の変換
    - `Slice` で、どの文字数で切ってもタグの書きかけが残らないこと（ただの `<` は文字として数えること）
    - チェックがかっこの閉じ忘れとタグの閉じ忘れを検出すること
  - PlayMode: 【流星群】の行を入力している間、32ms ごとに表示を確認する。タグの書きかけが一度も出ず、強調部分は打ち始めから色付きであること
- 見た目: ウィンドウでもログでも、強調（黄）と手書きの色（ピンク）が表示された。ログの後ろにウィンドウが透けて読みにくかったので、ログの背景の不透明度を 0.97 にした
- 全体: EditMode 41/41、PlayMode 11/11
