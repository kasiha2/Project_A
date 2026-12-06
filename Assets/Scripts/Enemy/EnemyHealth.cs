using System.Collections;
using UnityEngine;

/// <summary>적의 체력, 죽음(일반 / 압사), 잠시 뒤 제자리에서 다시 나타나기 (프로토타입용).</summary>
public class EnemyHealth : MonoBehaviour
{
    public int maxHp = 6;
    public float respawnDelay = 2.5f;
    [Tooltip("이 높이 아래로 떨어지면 죽은 것으로 보고 다시 나타난다 (안전장치)")]
    public float killY = -30f;
    [Tooltip("끄면 죽은 뒤 다시 나타나지 않고 사라진다 (현상금 표식으로 추가 스폰된 적 등)")]
    public bool respawns = true;

    /// <summary>쓰러진 순간 (몸이 사라질 때).</summary>
    public event System.Action Died;
    /// <summary>어느 적이든 쓰러졌다 (금화 떨어뜨리기). crushed: 압사.</summary>
    public static event System.Action<Enemy, bool> AnyDied;

    Enemy self;
    Vector3 spawnPos;
    int hp;
    bool alive = true, dying;

    public int Hp => hp;
    /// <summary>살아 있고 죽어 가는 중도 아님.</summary>
    public bool Alive => alive && !dying;
    /// <summary>몸이 아직 남아 있음 (죽어 가는 중 포함).</summary>
    public bool IsLiving => alive;

    void Awake()
    {
        self = GetComponent<Enemy>();
        var d = self.data;
        if (d)
        {
            maxHp = d.maxHp;
            respawns = d.respawns;
            respawnDelay = d.respawnDelay;
        }
        spawnPos = transform.position;
        hp = maxHp;
    }

    void Update()
    {
        if (Alive && transform.position.y < killY) Kill(false, 0);
    }

    public void ApplyDamage(int amount, bool nonLethal = false)
    {
        hp -= amount;
        if (nonLethal) hp = Mathf.Max(1, hp);
    }

    /// <summary>죽인다. crushed면 납작하게 터지는 연출, 아니면 잠깐 날아가는 모습을 보여 준 뒤 부서진다.</summary>
    public void Kill(bool crushed, int dirX, bool solo = true)
    {
        if (!alive || dying) return;
        hp = 0;
        StopAllCoroutines();
        StartCoroutine(Die(crushed, dirX, solo));
    }

    IEnumerator Die(bool crushed, int dirX, bool solo)
    {
        dying = true;
        var view = self.View;
        if (crushed)
        {
            view.CrushBurst(self.Col.bounds, dirX);
            if (solo)
            {
                CameraRig.HitStop(0.14f);
                CameraRig.Shake(0.5f, 0.3f);
                CameraRig.ScreenFlash(0.7f);
            }
        }
        else
        {
            yield return new WaitForSeconds(0.3f); // 날아가는 모습을 잠깐 보여 준다
            view.BreakBurst(self.Col.bounds);
        }

        alive = false;
        if (!crushed) Sfx.Play("enemy_die", 0.6f);
        AnyDied?.Invoke(self, crushed);
        view.SetVisible(false);
        self.Motor.Deactivate();
        Died?.Invoke();
        if (!respawns) { Destroy(gameObject); yield break; }

        yield return new WaitForSeconds(respawnDelay);
        self.Motor.ResetAt(spawnPos);
        self.ResetStatus();
        hp = maxHp;
        view.SetVisible(true);
        alive = true;
        dying = false;
    }
}
