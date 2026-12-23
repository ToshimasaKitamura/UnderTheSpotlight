using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 「プレイヤーNの入力」の窓口。どのゲームパッドがどのプレイヤーのものかを覚え、
/// 各画面はここに「P2 の移動は? ボムは押された?」と尋ねる(各画面がデバイスを直接読まない)。
///
/// - 割り当ては**ロビーの席(スロット 0=P1 〜 3=P4)**ごと。ワールドマップで A を押したパッドが席に座る。
///   static なのでシーンを跨いで残る(キャラ選択・バトルへそのまま引き継がれる)。
/// - バトル中のプレイヤー番号は「参加者を前詰めした番号」(BattleParty と同じ)。席との対応は
///   <see cref="SlotOfBattlePlayer"/> が GameSceneManager.joinedPlayers から求める。
/// - キーボードは、1台で複数人を再現するデバッグ用の共用デバイス。「数字キー 1〜4 を押している間、
///   そのプレイヤーとして操作」というルールをここ1か所に置く(<see cref="KeyboardHeldPlayer"/>)。
///
/// 仕様: docs/Design/Input_Design.md
/// </summary>
public static class PlayerInputHub
{
    public const int MaxPlayers = 4;

    private static readonly Gamepad[] slotPad = new Gamepad[MaxPlayers];

    // Domain Reload を切った高速再生でも、前回の再生の割り当てを持ち越さない
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => ClearAllPads();

    // ================= パッドの割り当て(席ごと) =================

    /// <summary>席にパッドを割り当てる。同じパッドが別の席にあれば、そちらは外す(1パッド=1席)。</summary>
    public static void AssignPad(int slot, Gamepad pad)
    {
        if (!IsValidSlot(slot))
        {
            Debug.LogError($"[PlayerInputHub] 席番号 {slot} は範囲外です(0〜{MaxPlayers - 1})。パッドを割り当てられません。");
            return;
        }
        if (pad == null)
        {
            Debug.LogError($"[PlayerInputHub] P{slot + 1} に null のパッドを割り当てようとしました。外す場合は ClearPad を使ってください。");
            return;
        }
        for (int s = 0; s < MaxPlayers; s++)
            if (slotPad[s] == pad) slotPad[s] = null;
        slotPad[slot] = pad;
    }

    public static void ClearPad(int slot)
    {
        if (IsValidSlot(slot)) slotPad[slot] = null;
    }

    public static void ClearAllPads()
    {
        for (int s = 0; s < MaxPlayers; s++) slotPad[s] = null;
    }

    /// <summary>席に割り当てられた、今も接続中のパッド。未割り当て・抜かれた場合は null。</summary>
    public static Gamepad PadOfSlot(int slot)
    {
        if (!IsValidSlot(slot)) return null;
        var pad = slotPad[slot];
        return (pad != null && pad.added) ? pad : null;
    }

    /// <summary>このパッドが座っている席。どの席にも無ければ -1。</summary>
    public static int SlotOfPad(Gamepad pad)
    {
        if (pad == null) return -1;
        for (int s = 0; s < MaxPlayers; s++) if (slotPad[s] == pad) return s;
        return -1;
    }

    private static bool IsValidSlot(int slot) => slot >= 0 && slot < MaxPlayers;

    // ================= バトル中のプレイヤー番号 → 席 =================

    /// <summary>
    /// バトル中のプレイヤー番号(参加者を前詰めした 0 始まり)に対応する席。
    /// 募集情報が無い(シーンの直接再生など)ときは、番号をそのまま席として扱う。対応が無ければ -1。
    /// </summary>
    public static int SlotOfBattlePlayer(int battlePlayer)
    {
        if (battlePlayer < 0) return -1;
        var gsm = GameSceneManager.Instance;
        bool[] joined = gsm != null ? gsm.joinedPlayers : null;
        if (joined == null || gsm.JoinedCount == 0)
            return battlePlayer < MaxPlayers ? battlePlayer : -1;

        int n = 0;
        for (int s = 0; s < joined.Length && s < MaxPlayers; s++)
        {
            if (!joined[s]) continue;
            if (n == battlePlayer) return s;
            n++;
        }
        return -1;
    }

    /// <summary>バトル中のプレイヤーのパッド。無ければ null(キーボードのデバッグ操作のみ)。</summary>
    public static Gamepad PadOfBattlePlayer(int battlePlayer) => PadOfSlot(SlotOfBattlePlayer(battlePlayer));

    // ================= パッドの読み取り(共通のボタン割り当て) =================
    // 左スティック/十字キー=移動、A(下)=決定・アクション、B(右)=キャンセル、Y(上)=ボム

    /// <summary>パッドの移動入力(左スティック＋十字キー、各軸 -1..1)。pad が null ならゼロ。</summary>
    public static Vector2 ReadMove(Gamepad pad)
    {
        if (pad == null) return Vector2.zero;
        Vector2 v = pad.leftStick.ReadValue() + pad.dpad.ReadValue();
        return new Vector2(Mathf.Clamp(v.x, -1f, 1f), Mathf.Clamp(v.y, -1f, 1f));
    }

    /// <summary>このフレームにボム(Y / 上ボタン)が押されたか。</summary>
    public static bool BombPressed(Gamepad pad) => pad != null && pad.buttonNorth.wasPressedThisFrame;

    // ================= キーボード(1台で複数人を再現するデバッグ操作) =================

    /// <summary>
    /// 数字キー 1〜4 のうち、いま押されているもののプレイヤー番号(0〜3)。押されていなければ -1。
    /// 複数押しは番号の小さい方。キーボードが無ければ -1。
    /// </summary>
    public static int KeyboardHeldPlayer()
    {
        var kb = Keyboard.current;
        if (kb == null) return -1;
        if (kb.digit1Key.isPressed) return 0;
        if (kb.digit2Key.isPressed) return 1;
        if (kb.digit3Key.isPressed) return 2;
        if (kb.digit4Key.isPressed) return 3;
        return -1;
    }

    /// <summary>このフレームに数字キー N(1〜4)が押されたか。player は 0〜3。</summary>
    public static bool KeyboardDigitPressed(int player)
    {
        var kb = Keyboard.current;
        if (kb == null) return false;
        switch (player)
        {
            case 0: return kb.digit1Key.wasPressedThisFrame;
            case 1: return kb.digit2Key.wasPressedThisFrame;
            case 2: return kb.digit3Key.wasPressedThisFrame;
            case 3: return kb.digit4Key.wasPressedThisFrame;
            default: return false;
        }
    }

    /// <summary>キーボードの移動入力(WASD＋矢印、各軸 -1..1)。キーボードが無ければゼロ。</summary>
    public static Vector2 KeyboardMove()
    {
        var kb = Keyboard.current;
        if (kb == null) return Vector2.zero;
        float x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
        float y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
        return new Vector2(x, y);
    }
}
