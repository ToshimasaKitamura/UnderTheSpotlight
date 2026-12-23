using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 進行データ(現在ステージ・連戦の何体目か・累積の経験値/ボム・クリア記録)を保持する。
/// **アプリ起動中ずっと残る1つだけの常駐オブジェクト**で、<see cref="Instance"/> から使う。
/// シーンには置かない(シーンに置くとシーン切替で破棄され、ワールドマップに戻った時点で
/// クリア記録や報酬が消える。2026-12 まで BattleScene に置かれていてこの不具合が起きていた)。
/// セーブは未実装のため、アプリを再起動するとリセットされる(docs/Design/StageMap_Design.md)。
/// </summary>
public class RunProgress : MonoBehaviour
{
    private static RunProgress instance;
    private static bool creatingInstance;

    /// <summary>常駐する唯一の進行データ。無ければ作る(シーンを跨いで残る)。</summary>
    public static RunProgress Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("[RunProgress]");
                creatingInstance = true;
                try { instance = go.AddComponent<RunProgress>(); } // Awake はここで同期的に走る
                finally { creatingInstance = false; }
                DontDestroyOnLoad(go);
            }
            return instance;
        }
    }

    // Domain Reload を切った高速再生でも前回の再生の値を持ち越さないよう、再生開始時に参照を捨てる
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        creatingInstance = false;
    }

    private void Awake()
    {
        if (creatingInstance) return; // Instance が作った正規の1つ

        // ここに来るのは、シーンやプレハブに置かれた RunProgress。進行データは常駐の1つに集約するため、
        // シーン側のものは使わない。黙って共存させると「どちらに記録したか」で食い違うので、エラーで知らせて外す。
        Debug.LogError($"[RunProgress] '{name}' に RunProgress が置かれています。進行データは常駐の RunProgress.Instance を使うため、" +
                       "シーン/プレハブには置かないでください(このコンポーネントは破棄します)。", this);
        if (worldMap != null && Instance.worldMap == null) Instance.worldMap = worldMap; // Inspector 指定のマップだけは引き継ぐ
        Destroy(this);
    }

    [Header("ワールド")]
    [Tooltip("使用する WorldMapData。Inspector で指定。")]
    public WorldMapData worldMap;

    [Header("現在の進行(ランタイム / Inspector でデバッグ用に上書き可)")]
    [Tooltip("プレイ中のステージ(マップで選ばれたもの)。null ならマップ画面状態。")]
    public StageData currentStage;
    [Tooltip("連戦の何体目か(0始まり)。1ステージ複数ボス連戦に対応。")]
    public int currentBossIndex;

    [Header("累積")]
    public int accumulatedExp;
    public int accumulatedBombs;

    [Header("クリア記録")]
    [Tooltip("これまでにクリアした StageData.id の集合。Step A は無使用、Step C 以降で解放判定に。")]
    public List<string> clearedStageIds = new List<string>();

    [Header("ステージ通しの条件チェック")]
    public bool noDamageThisStage = true;
    public int bombsUsedThisStage = 0;

    /// <summary>ステージ突入時のリセット。連戦開始 / マップから戻る毎に呼ぶ。</summary>
    public event Action<StageData> OnStageBegin;
    /// <summary>連戦内の次のボスへ移る時(2体目以降の戦闘開始)。</summary>
    public event Action<StageData, int> OnNextBoss;
    /// <summary>ステージクリア時(報酬集計後)。</summary>
    public event Action<StageData> OnStageCleared;

    /// <summary>マップ画面で選んだステージで突入する(1体目から)。</summary>
    public void BeginStage(StageData stage) => BeginStage(stage, 0);

    /// <summary>
    /// ステージに途中のボスから突入する(デバッグ室の「B2」や再挑戦など)。
    /// 実際に戦うボス(stage.bosses[startBossIndex])と currentBossIndex を一致させるため、開始位置を受け取る。
    /// (以前は常に 0 にしていたため、2体目から始めると弾幕の進行ランプが1体目扱いになり、
    ///  撃破後は index が 1 になって同じボスがもう一度出ていた)
    /// </summary>
    public void BeginStage(StageData stage, int startBossIndex)
    {
        int count = stage != null ? stage.BossCount : 0;
        if (count > 0 && (startBossIndex < 0 || startBossIndex >= count))
        {
            Debug.LogError($"[RunProgress] 開始ボス番号 {startBossIndex} はステージ '{(stage != null ? stage.name : "null")}' の範囲外です(ボス {count} 体)。1体目から始めます。");
            startBossIndex = 0;
        }
        currentStage = stage;
        currentBossIndex = Mathf.Max(0, startBossIndex);
        noDamageThisStage = true;
        bombsUsedThisStage = 0;
        OnStageBegin?.Invoke(stage);
    }

    /// <summary>1体撃破した直後の処理。次のボスに移るか、ステージクリアか。</summary>
    public void OnBossDefeated()
    {
        if (currentStage == null) return;
        accumulatedExp += currentStage.baseExpReward;
        accumulatedBombs += currentStage.baseBombReward;
        currentBossIndex++;
        if (currentBossIndex >= currentStage.BossCount)
        {
            // 全撃破 → クリアボーナス
            accumulatedExp += currentStage.clearBonusExp;
            accumulatedBombs += currentStage.clearBonusBombs;
            if (!clearedStageIds.Contains(currentStage.id))
                clearedStageIds.Add(currentStage.id);
            OnStageCleared?.Invoke(currentStage);
        }
        else
        {
            OnNextBoss?.Invoke(currentStage, currentBossIndex);
        }
    }

    /// <summary>マップに復帰する(ステージ離脱 or クリア後)。</summary>
    public void EndStage()
    {
        currentStage = null;
        currentBossIndex = 0;
    }

    /// <summary>現在連戦中の今のボス(EnemyData)。null ならステージ非選択。</summary>
    public EnemyData CurrentBoss
    {
        get
        {
            if (currentStage == null) return null;
            if (currentStage.bosses == null || currentStage.bosses.Count == 0) return null;
            int i = Mathf.Clamp(currentBossIndex, 0, currentStage.bosses.Count - 1);
            return currentStage.bosses[i];
        }
    }

    /// <summary>Step A デバッグ: クリア記録に関係なくノードは全解放扱い。</summary>
    public bool IsStageUnlocked(WorldMapData.StageEntry entry)
    {
        // Step C で prerequisites 評価。MVP は常に true。
        return true;
    }
}
