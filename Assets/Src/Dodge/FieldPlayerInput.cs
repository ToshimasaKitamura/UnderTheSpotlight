using UnityEngine;

/// <summary>
/// 弾幕フィールド上の自機の入力。手番のプレイヤーだけが動かせる。
/// - 手番プレイヤーに割り当てられたゲームパッド(左スティック/十字キー)
/// - キーボードのデバッグ操作: 手番プレイヤーの数字キー(1〜4)を押している間だけ WASD/矢印が効く
///   (1台のキーボードで複数人を再現するため。数字キーを離している間・手番外の数字では動かない)
/// 入力の読み取りは <see cref="PlayerInputHub"/> に集約している。仕様: docs/Design/Input_Design.md
/// </summary>
public class FieldPlayerInput : MonoBehaviour, IPlayerOnFieldInput
{
    [Tooltip("操作権の真のソース。未設定の間は誰も動かせない(DodgePlayerManager が手番開始時に設定する)。")]
    public PlayerTurnManager turnSource;

    public Vector2 ReadMovement()
    {
        if (turnSource == null) return Vector2.zero;
        int active = turnSource.CurrentActivePlayer;
        if (active < 0) return Vector2.zero;

        Vector2 v = PlayerInputHub.ReadMove(PlayerInputHub.PadOfBattlePlayer(active));
        if (PlayerInputHub.KeyboardHeldPlayer() == active) v += PlayerInputHub.KeyboardMove();

        v.x = Mathf.Clamp(v.x, -1f, 1f);
        v.y = Mathf.Clamp(v.y, -1f, 1f);
        return v;
    }
}
