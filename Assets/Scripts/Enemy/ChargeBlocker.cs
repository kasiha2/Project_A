using UnityEngine;

/// <summary>
/// 관성 돌진에 버틴다: 정면(Enemy.FacingX 쪽)에서 들어온 관성 돌진에 부딪히면
/// - 부딪히는 순간 충격파가 퍼지며 주변 잡몹이 밀려난다.
/// - 이 적은 데미지 없이 몸 앞에 붙어 밀려가고, 그동안 돌진 속도가 점점 줄어 결국 멈춘다(resistDecel, stopSpeed).
/// - 돌진이 끝나도(멈춤, 도중에 취소) 날아가지 않는다. 벽에 몰려도 압사하지 않는다.
/// 주인공은 튕겨 나거나 피격 반응을 하지 않는다 (초중갑 기사: 묵직하게 밀어붙이다 힘이 다해 멈출 뿐).
/// 뒤에서 들이받으면 보통 적처럼 휘말린다. 방패(EnemyShield)가 함께 있으면 방패가 멀쩡할 때만 버틴다.
/// 독립 컴포넌트라서 다른 엘리트에 그대로 옮겨 붙일 수 있다 (PlayerPlow가 휘말릴 때 묻는다).
/// </summary>
[RequireComponent(typeof(Enemy))]
public class ChargeBlocker : MonoBehaviour
{
    [Tooltip("이 적을 밀고 있는 동안 관성 돌진이 줄어드는 감속 (칸/초²)")]
    public float resistDecel = 7f;
    [Tooltip("돌진 속도가 이 아래로 떨어지면 힘이 다해 돌진이 멈춘다")]
    public float stopSpeed = 2.5f;
    [Tooltip("부딪히는 순간 퍼지는 충격파 반지름: 안의 잡몹이 밀려난다")]
    public float shockwaveRadius = 2.6f;
    [Tooltip("충격파에 밀려나는 잡몹의 속도 (옆, 위)")]
    public Vector2 shockwaveKnock = new(8f, 6f);
    [Tooltip("스턴 중(패링 충격파 등)에는 버티지 못한다")]
    public bool vulnerableWhenStunned = true;

    Enemy self;

    void Awake() => self = GetComponent<Enemy>();

    /// <summary>chargeDirX 방향으로 들어온 관성 돌진에 버티는가.</summary>
    public bool Resists(int chargeDirX)
    {
        if (!self.Alive) return false;
        if (vulnerableWhenStunned && self.Stunned) return false;
        if (self.Shield && !self.Shield.Intact) return false;
        return self.FacingX == -chargeDirX; // 돌진을 마주 보고 있다
    }

    /// <summary>
    /// 부딪힌 순간 (PlayerPlow가 한 번 부른다): 충격파로 주변 잡몹을 밀어낸다. 밀려난 잡몹은 onKnocked로 알린다 (휘말린 적에서 뺀다).
    /// </summary>
    public void Impact(Vector2 contact, System.Action<Enemy> onKnocked)
    {
        if (self.Shield) self.Shield.Clang(contact, 1.5f);
        Effects.CircleWave(contact, shockwaveRadius, new Color(0.8f, 0.9f, 1f, 0.85f), 0.25f, 24);
        Effects.Dust(new Vector2(contact.x, self.Col.bounds.min.y), 0.8f, new Color(0.5f, 0.47f, 0.4f, 0.75f));
        CameraRig.Shake(0.25f, 0.18f);
        int n = Phys.OverlapCircle(contact, shockwaveRadius, Layers.EnemyMask);
        for (int i = 0; i < n; i++)
        {
            var e = Phys.Overlaps[i].GetComponentInParent<Enemy>();
            if (!e || e == self || !e.Alive || e.Grade != EnemyGrade.Grunt) continue;
            float side = Mathf.Sign(e.transform.position.x - contact.x);
            if (side == 0f) side = -self.FacingX;
            e.Motor.Knock(new Vector2(side * shockwaveKnock.x, shockwaveKnock.y), 0.5f);
            onKnocked?.Invoke(e);
        }
    }
}
