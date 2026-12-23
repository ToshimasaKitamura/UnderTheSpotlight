# Claude Code ルール

## コーディング規約

### エラーハンドリング
- エラーハンドリングをしっかり記述すること
- フォールバック処理を安易に作らない
- 問題が発生した場合は明確なエラーメッセージを出力し、原因を特定しやすくする（どのオブジェクト・設定が問題かまで書く）
- 「とりあえず動く」コードではなく、「正しく動く」コードを書く

### デバッグ
- 問題の原因を正確に特定してから修正する
- 推測で修正を重ねない
- 「直したはずなのに変わらない」ときは、まず Unity が変更を反映できているかを疑う（下記「コンパイルとアセンブリ」参照）

## 修正のPDCA（Checkが通るまで繰り返す）

非自明な修正は **Plan → Do → Check → Act** で回す。詳細は [docs/修正PDCA.md](docs/修正PDCA.md)、`/pdca` で開始。

- **Plan**: 症状を再現し原因を*特定*（推測しない）。期待結果と検証方法を先に決める。
- **Do**: 原因に対する最小の1手だけ入れる。
- **Check**: `bash Tools/check_all.sh`（フォルダ構成＋仕様整合性＋コンパイル痕跡）＋ 症状の再現→解消＋デグレ無しを確認。
  - **不合格なら Plan に戻る**（＝繰り返す）。試行ログに仮説・変更・失敗理由を残し、同じ手を重ねない。
- **Act**: 下記「修正フロー」に従い記録・ルール昇格・再発防止を行う。

Check 合格かつ Act 完了で初めて「完了」。

## 修正フロー（ナレッジの更新）＝ PDCA の Act

**非自明なバグを直したら、修正の一部として必ず次を行う。これを省略した修正は「完了」ではない。**

1. [docs/開発ナレッジ.md](docs/開発ナレッジ.md) の先頭（新しい順）に、テンプレートに沿ってエントリを追記する
   - 症状 / 原因（推測でなく特定したもの）/ 対処 / 再発防止 / 関連ファイル
   - `/log-fix` スラッシュコマンドでテンプレートを呼び出せる
2. その教訓が **他の場面でも再発しうる一般的なもの** なら、下記「Unity 固有の注意点」に**ルールとして 1 行追記/更新**し、エントリ側に「CLAUDE.md 昇格済み」と記す
3. 単発・その場限りの事情なら、ナレッジログへの記録のみでよい（CLAUDE.md は膨らませない）

目的: 同じ罠に二度はまらないこと。ルールは簡潔に保ち、詳細な経緯はナレッジログに置く。

## Git 運用（ブランチ）

正典は [docs/Git運用.md](docs/Git運用.md)。要点:
- **`main` はリリース専用**（タグ付き・確実に動く版）。オーナーの指示なしに main へコミット/マージ/プッシュしない
- 作業は **`develop` から `feature/<内容>` / `fix/<内容>` を切って行い**、PR で develop へ取り込む（Claude が自分でマージしてよい）
- 1コミット＝1つの変更理由。無関係な変更を同梱しない

## フォルダ構成（きっちり維持する）

正式なフォルダ構成と配置ルールは [docs/フォルダ構成.md](docs/フォルダ構成.md) に定義。新規ファイルは必ずそれに従う。

要点:
- ランタイム .cs → `Assets/Src/<カテゴリ>/`（Assets 直下・Src 直下に直接置かない）
- エディタ専用 .cs（`using UnityEditor;` 等）→ `Assets/Editor/` 配下（必須。でないとビルドが壊れる）
- `.unity` → `Assets/Scenes/` / `.prefab` → `Assets/Prefabs/` / `Resources.Load` するものだけ `Assets/Resources/`
- 開発補助スクリプトは `Tools/`、ドキュメントは `docs/`

**維持の仕組み**:
- ファイル追加/移動をしたら `bash Tools/check_folder_structure.sh` で逸脱がないか確認する（違反があれば終了コード 1）
- `.claude/settings.json` の PostToolUse フックで、Write/Edit のたびに自動チェックが走る
- 構成を変更した場合（新カテゴリ追加等）は、[docs/フォルダ構成.md](docs/フォルダ構成.md) と `Tools/check_folder_structure.sh` の**両方**を更新する

## ゲーム仕様の記述（矛盾を防ぐ）

仕様書の索引と正典（Single Source of Truth）は [docs/README.md](docs/README.md)。**1トピック＝1正典**を厳守する。

- 同じ事実を複数の文書に書かない。他所からは**リンクで参照**（再掲しない）。再掲は必ず矛盾を生む。
- ゲームの挙動を変えたら、[docs/README.md](docs/README.md) の「トピック→正典」表で該当する**正典を必ず更新**する（更新しない変更は未完了）。
- 新トピックは、まず正典をどこにするか決めて索引表に1行足してから書く。
- コードと仕様がずれていたら、正しい方に合わせて**両方を同期**する（放置しない）。

**維持の仕組み**:
- `bash Tools/check_spec_consistency.sh` で矛盾（リンク切れ／仕様が参照するシーン・型の不在／見出しの二重所有）を検出する
- PostToolUse フックで Write/Edit のたびに自動実行される

## Unity 固有の注意点

このプロジェクトで実際に何度もハマった点。修正前・修正後に必ず確認すること。

### スクリプト参照（Missing Script）
- シーン/プレハブの MonoBehaviour が指す `m_Script` の guid は、必ず実在する `.cs.meta` の guid と一致させる
- 仮の・でっち上げの guid（例: `b2c3d4e5f6789012...`）を使わない。Missing Script になり、その画面が丸ごと動かなくなる
- `.unity` / `.prefab` を直接編集して配線したら、その guid が実スクリプトに解決するか確認する
- **`.asset`(ScriptableObject) も同様**に偽 guid で Missing Script になり「表示されない/データが空」を招く。`bash Tools/check_missing_scripts.sh` で .unity/.prefab/.asset を一括検査（PostToolUse フックでも自動実行）

### コンパイルとアセンブリ
- コンパイルエラーが 1 つでもあると Unity は全スクリプトを更新できず、最後に成功したビルド（＝古いコード）で動き続ける
- 「変更が反映されない」ときは `~/Library/Logs/Unity/Editor.log` の `error CS` を確認する
- `#if UNITY_EDITOR` の中に製品でも必要な処理(素材の読み込み等)を書かない。製品ビルドではそのブロックごと消える。ランタイムの読み込みは Resources か Inspector 参照で行う
- 削除したクラス/シンボルへの参照を残さない（残るとプロジェクト全体がコンパイル不能になる）
- `Temp/`・`Library/`・`Logs/` は Unity 管理下。**Unity 起動中に消さない**（`FSTimeGet … folder exists no` 等の診断や全再インポートを誘発）。掃除は Unity を閉じてから

### シーン/プレハブの直接編集
- Unity は開いているシーンをメモリに保持するため、ディスクを直接書き換えても再読込まで反映されない
- 直接編集した後は、シーンを開き直す or Unity を再起動して反映を確認する
- 破壊的な置き換えの前に元ファイルを退避し、git 追跡済みか（＝復元可能か）を確認する

### フォント / IMGUI（Unity 6）
- IMGUI の `GUIStyle.font` に `Font.CreateDynamicFontFromOSFont`（動的OSフォント）を使うと、TextCore の `FontAsset.CreateFontAsset` で例外が出てラベルが壊れる
- 日本語ラベルはインポート済みフォント（`Resources/Fonts/misaki_gothic`）を使う。共通処理は `GameFont.Body()` を経由する
- 動的フォントを GL/低レベルで自前描画するときは **`RequestCharactersInTexture` → `material.SetPass(0)` → 描画** の順を厳守（逆順だと再構築前の古いアトラスをバインドし、新規文字だけ空描画＝「?」化する）

### テクスチャの所有
- 実行時に作った Texture2D/Sprite は所有者を1つに決め、所有者だけが破棄する。`PixelFontRenderer.RenderText` の戻り値は呼び出し側の所有(不要になったら `PixelFontRenderer.Release`)。毎フレーム同じ文字を描くなら `CachedTextTexture`、枠・星など複数の飾りなら `TextureMemo` を使う(OnGUI で毎回作って破棄しない)

### 時間(timeScale / fixedDeltaTime)
- `Time.timeScale` と `Time.fixedDeltaTime` はシーンを跨いで残るグローバル値。演出で変えたら、正常終了・`Exit`・`OnDestroy` のすべてで元に戻す(シーン直接切替では `Exit` が呼ばれない)

### シーンを跨ぐデータ
- シーンを跨いで残すデータ(進行・選択結果など)を、シーン内のコンポーネントに持たせない(シーン切替で破棄される)。常駐の1つ(`GameSceneManager.Instance` / `RunProgress.Instance`)に置き、`FindObjectOfType` ではなく `Instance` で取る

### シリアライズ
- `[SerializeField]` の既定値をコードで変えても、既にシーン/プレハブに保存済みのインスタンスには反映されない
- コード変更を必ず効かせたい調整値は、非シリアライズの private フィールドにする
- Inspector 参照は未割り当て(null)のことがある。`if (x == null) return;` 等のガードの**後ろ**に必須処理を書くと、その参照が外れている環境で丸ごとスキップされる。必ず効かせたい処理はガードの**前**に置く
