# ゲーム全体仕様書

## ゲーム概要

**タイトル:** アンダーザスポットライト（Under the Spotlight）

**ジャンル:** ターン制カードバトル × アクションコマンド × 弾幕STG

**コンセプト:**
- 最大4人のキャラクターでパーティを編成
- カード選択(＝部位選択を内包) → アクションコマンド → 弾幕回避のフェーズ制バトル
- レトロな8bitピクセルアート風グラフィック
- ホットシート方式（1台のデバイスで交代プレイ）

## プレイヤー数

- **基本人数:** 4人
- **可変人数:** 1〜4人（キャラクター選択の参加人数で決まる。未選択/直接再生時のみ GameTuning 既定）
- **プレイ形式:** ホットシート（ローカルマルチプレイ）

### 参加人数の募集（ワールドマップのロビー）

- **オフライン:** ローカル操作者＝P1（キーボードでカーソル移動・ナビ）。**ゲームパッドで A ボタン**を押すと席に座る（最初の1台は P1 のパッド、2台目以降は P2〜P4 として参加）、**B ボタン**で取消。割り当ての詳細は [Input_Design.md](../Design/Input_Design.md)（ホットシート＝P1がナビし、追加プレイヤーのカーソルはP1に追従）。かつての数字キー参加は廃止。
- **オンライン:** 右上の「オンライン」アイコン（`NetworkLobbyPanel`）から部屋を建てる/入る。
- 出撃時に `joined[]` が `GameSceneManager.joinedPlayers[]` へ引き継がれ、キャラ選択の参加者（`participating`）＝バトルの人数 n になる。
- **【デバッグ】** 出撃（ノードに集合）する瞬間に**数字キー 1〜4 を押していると、その人数（P1〜Pn）で強制的にプレイ**できる（`WorldMapSceneController.ReadDebugPlayerCountHeld`）。全員を1人で操作するホットシート確認用。

### 参加人数とパーティの決定（キャラクター選択 → バトル）

- バトルの実効人数とキャラは**キャラクター選択の結果**（`GameSceneManager.selectedParty[4]`、非参加=null）から決まる。
- 単一ソース `BattleParty`（`Assets/Src/Battle/BattleParty.cs`）が参加者を**前詰め**した配列と実効人数 n を提供し、各フェーズの `playerCount` はこれに従う（参加者0＝キャラ選択を経ない直接再生/デバッグ時のみ `GameTuning.playerCount` にフォールバック）。
- `BattleStateMachine.ApplySelectedParty()`（`Start` 内、BossIntro 前）が反映する: 先頭 n 人の `playerTransforms` に選択キャラの `characterSprite` を適用し、**n 人目以降の playerTransforms を非表示（＝空席）**、`PartyDeckController.InitializeFromCharacters(party)` でデッキを初期化。
- 空席は非アクティブなので `FindGameObjectsWithTag("Player")` から外れ、`ConfigureForPlayerCount(n)` が自動で効く。

### バトル画面でのキャラ配置（人数で切替）

`BattleFrameUI.ConfigureForPlayerCount(count)` が人数に応じて表示を決める（`BossIntroPhase` が味方配置の前に呼ぶ）。

- **人数に関わらず四隅の枠は常に表示**（P1左上/P2右上/P3左下/P4右下）。ソロでもボス下1枠にはしない。
- 人数を超えた枠は**グレーアウト**して空枠を示す（中身は空）。
- 参加者は**先頭から詰める**（P1,P2,…）。4人未満なら後ろの枠が空席になる。

## ゲームフロー

### メインループ
```
タイトル
  ↓
ワールドマップ（ステージ選択）
  ↓
キャラクター選択（4人編成）
  ↓
バトル（複数ボス戦）
  ├─ カード選択フェーズ（一人ずつ カード選択 → その場で部位選択）
  ├─ アクションコマンドフェーズ
  └─ 弾幕回避フェーズ
  ↓
リザルト
  ↓
ワールドマップに戻る
```

### バトルフェーズ詳細

#### 1. カード選択フェーズ (CardSelectPhase) ＝ カード選択＋部位選択
- **目的:** 各プレイヤーが「アクションカードを1枚選ぶ → その場で狙う敵部位を選ぶ」を一人ずつ行う
- **流れ:** 手番プレイヤーへカメラを寄せて手札を展開 → カード確定 → **ボスを画面に収めて部位選択** → 次のプレイヤー
- **制限時間:** 15秒（デフォルト、tuningで変更可）／ 手札枚数: 3枚
- **部位選択:** 生存部位から1つ狙う。候補0=スキップ / 候補1=自動確定。結果は ActionCommand へ引き継ぐ
  （旧 PartSelectPhase はスキップし、`SetTargetPartIds` で流し込む）
- **UI:** 手札はキャラの手前に展開。部位は**ボス上を自由に動く照準レティクル**で選ぶ（スティック/WASD/矢印で移動 → 最も近い部位がハイライト → Enter系/Aボタンで確定。`PartSelectView`）

#### 2. アクションコマンドフェーズ (ActionCommandPhase)
- **目的:** 全員参加のミニゲーム(リレー式)で、成功したプレイヤーの攻撃を即座にボスへ当てる
- **進行:** 横ゲージを人数分の領域に分け、P1→P2→…の順に1人ずつ自分の領域で操作。成功=HIT(攻撃命中)/失敗・時間切れ=MISS
- **種類:** フェーズのたびに順番に1つ(れんだ！→タイミング！→ためて はなせ！→じゅんばんに！→…)
- 種類ごとの操作・成功条件・難易度は正典 [ActionCommand_Design.md](../Design/ActionCommand_Design.md#3-横ゲージ方式grouprelaymicrogame) を参照

#### 3. 弾幕回避フェーズ (DodgePhase)
- **目的:** 敵の弾幕を回避して生き残る
- **操作:** 手番のプレイヤーが、自分のゲームパッド（またはキーボードのデバッグ操作）で自機を移動。割り当ては [Input_Design.md](../Design/Input_Design.md)
- **プレイヤー交代:** ターン制で1人ずつ操作
- **HP:** 全プレイヤー共有（デフォルト5、tuningで変更可）
- **終了条件:** 全員のターン終了 or HP0

**弾幕システム:**（詳細は正典 [Design/Danmaku_Design.md](../Design/Danmaku_Design.md)）
- 敵ごとに弾幕パターンを定義（BossDanmakuPattern）。弾数/弾速などの難易度値は EnemyData 側で定義
- 弾種は Normal（白黒）/ Fast（速弾）/ Heal（緑の回復弾）
- 移動パターンも定義可能（BossMovementPattern）
- 当たり判定: 自機と弾のコリジョン検出

## キャラクターシステム

### キャラクターデータ (CharacterData)
各キャラクターは以下の情報を持つ：
- **displayName:** 表示名
- **sprite:** キャラクター画像
- **initialDeck:** 初期デッキ（CardData配列）
- **color:** プレイヤーカラー（UI表示用）
- **description:** キャラクター説明

### 登場キャラクター
1. **イルカ** (Iruka)
2. **ネコ** (Neko)
3. **ヒツジ** (Hitsuji)
4. **ニシカワ** (Nishikawa)
5. **ラーテル** (Ratel)
6. **ピエロ** (Pierrot)
7. **アクマ** (Akuma)
8. **スガク先生** (SugakuSensei)

## カードシステム

### カードカテゴリ (CardCategory)
- **Attack:** 攻撃カード（敵にダメージ）
- **Defend:** 防御カード
- **Support:** サポートカード
- **Special:** 特殊カード

### カード攻撃範囲 (CardAttackRange)
- **Single:** 単体（1部位）
- **Upper:** 上半身全体
- **Lower:** 下半身全体
- **All:** 全体攻撃

### カードデータ (CardData)
- **displayName:** カード名
- **category:** カテゴリ
- **attackRange:** 攻撃範囲
- **basePower:** 基礎攻撃力
- **cost:** コスト（未使用）
- **description:** 説明文

### デッキシステム
- **DeckDefinition:** デッキ構成定義（カード種×枚数）
- **PlayerDeck:** ランタイムデッキ（山札/手札/捨札/強化Lv）
- **PartyDeckController:** パーティ全員のデッキ管理
- **ドロー枚数:** 3枚（デフォルト、tuningで変更可）

## 敵システム

### 敵データ (EnemyData)
- **displayName:** 敵名
- **sprite:** 敵画像
- **maxHp:** 最大HP
- **parts:** 部位リスト（EnemyPart[]）
- **danmakuPattern:** 弾幕パターン
- **movementPattern:** 移動パターン

### 部位システム (EnemyPart)
- **id:** 部位ID（ユニーク）
- **displayName:** 部位名
- **maxHp:** 部位HP（アセット値は**4人時の基準**。実効HPは参加人数でスケールする）
- **position:** 攻撃範囲（Upper/Lower/Core）
- **telegraphDialogue:** 予告セリフ（この部位を攻撃する予告）
- **破壊時:** 部位HPが0になると破壊（選択不可）

#### 参加人数によるボスHPスケール
- 実効最大HP ＝ `アセットの maxHp × 人数倍率`（`EnemyRuntimeState.ResetAll` で適用、最低1）。
- 人数倍率（1〜4人）＝ **0.25 / 0.5 / 0.75 / 1.0**。1人プレイはかなり低く（数発で撃破可能）、4人で元のHP。
- 敵HPゲージ・部位選択チップの表示・回復上限もこのスケール後HPで統一（`EnemyRuntimeState.GetMaxHp`）。

### ランタイム状態 (EnemyRuntimeState)
- 部位ごとの現在HP
- 破壊済み部位の記録
- 次の予告部位の管理

## UIシステム

### 8bitピクセル風デザイン
- **PixelFontRenderer:** カスタムピクセルフォント描画
- **美咲ゴシック:** 日本語フォント（8x8ピクセル）
- **GameColorScheme:** 統一カラーパレット
- **OnGUI:** IMGUIベースのUI描画

### UI要素
- **SharedHpGaugeUI:** 共有HPバー（弾幕フェーズのみ表示）
- **BombGaugeUI:** ボムゲージ
- **DanmakuFrameView:** 弾幕フレーム装飾
- **PlayerSwitchAnnouncer:** プレイヤー切替アナウンス
- **SpeechBubble:** セリフ吹き出し
- **CardHandView:** カード手札表示

### プレイヤーカラー
4人のプレイヤーをカラーで区別：
1. **赤系** (1f, 0.35f, 0.35f)
2. **青系** (0.35f, 0.6f, 1f)
3. **緑系** (0.35f, 1f, 0.4f)
4. **黄系** (1f, 0.85f, 0.35f)

## シーン構成

### 1. TitleScene
- タイトル画面
- スタートボタン → WorldMapSceneへ

### 2. WorldMapScene
- ステージ選択
- 進行状況表示（RunProgress）
- ステージ選択 → CharacterSelectSceneへ

### 3. CharacterSelectScene
- キャラクター選択（最大4人）
- スポットライト演出
- 決定 → BattleSceneへ

### 4. BattleScene
- バトルフェーズ実行
- ステージ内の複数ボス戦
- 勝利 → 次のボス or ResultSceneへ
- 敗北 → ResultSceneへ

### 5. ResultScene
- 勝敗表示
- WorldMapSceneへ戻る

## シーントランジション

### エフェクトの種類
- **Fade:** フェードイン/アウト（Title → WorldMap）
- **Slide:** スライド遷移（WorldMap → CharacterSelect）
- **Wipe:** ワイプ遷移（CharacterSelect → Battle）

### 実装
- **SceneTransitionManager:** シングルトン、遷移管理
- **Canvas:** フルスクリーンOverlay
- **AsyncOperation:** 非同期シーンロード

## データ管理

### GameTuning
ゲーム全体の調整値を一元管理：
- **playerCount:** プレイヤー人数
- **drawCount:** ドロー枚数
- **selectTimeLimit:** 選択制限時間
- **maxHp:** 最大HP
- **roundsPerActionCommand:** ACラウンド数
- **baseTimeLimit, timeLimitPerRound:** AC難易度パラメータ
- **playerColors:** プレイヤーカラー配列

### RunProgress
ステージ進行状況を記録：
- 現在のステージ
- 現在のボスインデックス
- クリア済みステージ
- ボス撃破時の処理

### GameSceneManager
シーン間のデータ受け渡し：
- 選択されたステージ
- 選択されたキャラクターパーティ
- 現在のボスインデックス

## 技術仕様

### Unity バージョン
- Unity 2022.3 LTS 以降推奨

### パッケージ
- **Universal RP:** 2Dレンダリング
- **Input System:** 新しい入力システム
- **TextMesh Pro:** テキスト描画（一部使用）

### アーキテクチャ
- **ステートマシン:** BattleStateMachine（フェーズ管理）
- **Singleton:** GameSceneManager, SceneTransitionManager
- **ScriptableObject:** データ定義（Card, Character, Enemy, Stage）
- **イベント駆動:** Action, event による疎結合

### 入力
- **キーボード:** 主要操作
- **対応キー:**
  - 矢印キー / WASD: 移動・選択
  - Enter / Space / Z: 決定
  - Escape: キャンセル（一部）

## ゲームバランス設計方針

### 難易度調整ポイント
1. **カード選択制限時間:** 短いほど判断が難しい
2. **ACラウンド数:** 多いほど難しい
3. **AC難易度パラメータ:** speedRamp, timeLimit減少
4. **弾幕パターン:** 密度、速度、パターン複雑さ
5. **共有HP:** 少ないほど厳しい
6. **敵部位HP:** 高いほどバトルが長引く

### 進行設計
- ステージごとに難易度上昇
- ステージ内で複数ボス戦（徐々に強化）
- カード強化システム（PlayerDeck.UpgradeLevel、未実装）

## 拡張予定機能

以下は現在未実装または将来追加予定：
- **カード強化システム:** デッキ強化レベルに応じた効果
- **アイテムシステム:** ドロー枚数増加、HP回復など
- **ボムシステム:** 弾消し、無敵時間
- **マルチプレイヤー:** ネットワーク対戦
- **セーブ/ロード:** 進行状況保存
- **サウンド:** BGM、SE
- **アニメーション:** キャラクター、敵の動き
- **ストーリー:** 会話イベント、カットシーン

## 制約事項

### 現在の制限
- ホットシート専用（ネットワーク非対応）
- セーブ機能なし（ランのみ）
- サウンド未実装
- キャラクターアニメーション最小限

### パフォーマンス
- ターゲット: 60 FPS
- 解像度: 1920x1080想定
- 弾幕最大数: 調整中（パターンによる）

## 更新履歴

- **2024-06-20:** 初版作成
  - フォルダ整理完了後の仕様書作成
  - 既存実装から仕様を抽出
