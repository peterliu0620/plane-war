using UnityEngine;

namespace PlaneWar
{
    public enum PickupKind { HP, Fire, Shield, XP }

    /// <summary>
    /// 掉落道具：回血 / 火力升级 / 限时护盾 / 经验球（Phase 3 技能系统）。
    /// 与敌机一样走 Resources 预制体加载（第 11 周），取不到时退回运行时构建。
    /// Value 字段只在经验球上有意义，承载该颗经验球的经验量。
    /// </summary>
    public class Pickup : MonoBehaviour
    {
        public PickupKind Kind;
        public int Value;

        private Rigidbody2D rb;
        private bool taken;

        private static GameObject prefab;

        private static GameObject GetPrefab()
        {
            if (prefab != null) return prefab;
            prefab = Resources.Load<GameObject>("Prefabs/Pickup");
            if (prefab == null)
                Debug.LogWarning("[Resources] 未找到 Prefabs/Pickup，已退回运行时构建（检查路径大小写）");
            return prefab;
        }

        public static Pickup Spawn(PickupKind kind, Vector3 pos, Transform parent, int value = 0)
        {
            string shape = kind == PickupKind.HP ? "pickup_hp"
                         : kind == PickupKind.Fire ? "pickup_fire"
                         : kind == PickupKind.Shield ? "pickup_shield" : "pickup_xp";

            GameObject go = null;
            GameObject p = GetPrefab();
            if (p != null)
            {
                go = Object.Instantiate(p, parent);
                go.name = "pickup_" + kind;
            }
            else
            {
                go = new GameObject("pickup_" + kind);
                go.transform.SetParent(parent, false);
            }
            // 精灵迁到 Visual 子物体（3D 座舱纵深投影），根物体承载 2D 碰撞物理
            if (go.GetComponent<DepthVisualUpdater>() == null) go.AddComponent<DepthVisualUpdater>();
            var sr0 = DepthVisual.Ensure(go, shape, 0.55f, 8);
            sr0.color = Color.white;
            go.transform.localScale = Vector3.one;
            go.transform.position = pos;

            var pk = go.GetComponent<Pickup>();
            if (pk == null) pk = go.AddComponent<Pickup>();
            pk.Kind = kind;
            pk.Value = value;

            pk.rb = go.GetComponent<Rigidbody2D>();
            if (pk.rb == null) pk.rb = go.AddComponent<Rigidbody2D>();
            pk.rb.bodyType = RigidbodyType2D.Dynamic;
            pk.rb.gravityScale = 0f;
            pk.rb.freezeRotation = true;

            var col = go.GetComponent<CircleCollider2D>();
            if (col == null) col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.3f;
            return pk;
        }

        private void Update()
        {
            if (!GameRoot.I.IsPlaying || GameRoot.I.CombatFrozen) return;
            transform.Rotate(0f, 0f, 90f * Time.deltaTime);
            if (transform.position.y < -7f) Destroy(gameObject);
        }

        private void FixedUpdate()
        {
            if (!GameRoot.I.IsPlaying || GameRoot.I.CombatFrozen || rb == null) return;

            // 大改版新增：磁吸——玩家在「基础磁吸半径 + 天赋磁吸加成」内时，道具主动飞向玩家
            PlayerShip player = GameRoot.I.Player;
            Vector2 vel = new Vector2(0f, -1.7f);
            if (player != null)
            {
                float radius = BalanceConfig.MagnetBaseRadius
                             + (GameRoot.I.Stats != null ? GameRoot.I.Stats.MagnetRangeBonus : 0f);
                Vector2 d = (Vector2)(player.transform.position - transform.position);
                float dist = d.magnitude;
                if (dist < radius)
                {
                    // 越近吸得越快，到眼前基本瞬时收走
                    float pull = Mathf.Lerp(14f, 5f, Mathf.Clamp01(dist / Mathf.Max(0.01f, radius)));
                    vel = d.normalized * pull;
                }
            }
            rb.MovePosition(rb.position + vel * Time.fixedDeltaTime);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (taken || !GameRoot.I.IsPlaying || GameRoot.I.CombatFrozen) return;
            var player = other.GetComponent<PlayerShip>();
            if (player == null) return;

            taken = true;
            GameRoot.I.OnPickup(Kind, Value);
            GameRoot.I.Sfx("pickup", 0.9f);
            GameRoot.I.FxBurst(transform.position, new Color(0.5f, 1f, 0.7f), 10, 2f, 0.10f);
            Destroy(gameObject);
        }
    }
}
