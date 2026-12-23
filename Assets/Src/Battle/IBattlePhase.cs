/// <summary>
/// 戦闘の各フェーズが実装するライフサイクルインターフェース。
/// BattleStateMachine がフェーズを制御するために Enter/Exit/Tick を呼び出します。
/// </summary>
public interface IBattlePhase
{
    /// <summary>
    /// フェーズに入るときに一度呼ばれる。UI の表示や初期化を行う。
    /// </summary>
    void Enter();

    /// <summary>
    /// フェーズを抜けるときに一度呼ばれる。登録解除や後片付けを行う。
    /// </summary>
    void Exit();

    /// <summary>
    /// 毎フレーム呼ばれる更新処理。MonoBehaviour.Update と同様の用途で使う。
    /// </summary>
    void Tick();
}
