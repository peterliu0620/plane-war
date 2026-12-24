using System.Collections;
using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 碎片系统（Phase 1 从 GameRoot 拆出）：承载第 9 周「受力与碰撞」教学落点。
    /// 击毁碎片不手算轨迹，交给 Rigidbody2D + 重力 + 弹性材质，由物理引擎推演
    /// 「落下、撞地、弹起」，屏幕上看得见碎片在底部弹两下才消失。
    ///
    /// 本类不是 MonoBehaviour，但需要协程与访问 World，所以持有主控引用，
    /// 协程由主控（MonoBehaviour）代为启动——这是「逻辑与宿主分离」的体现。
    /// </summary>
    public class DebrisSystem
    {
        private readonly GameRoot root;
        private Transform ground;
        private PhysicsMaterial2D bouncyMat;

        public DebrisSystem(GameRoot root) { this.root = root; }

        /// <summary>每局重建 World 时调用，地面随 World 一起销毁，需要重新生成。</summary>
        public void Reset() { ground = null; }

        public void Spawn(Vector3 pos, Color color, int count)
        {
            if (root.World == null || count <= 0) return;
            EnsureGround();

            for (int i = 0; i < count; i++)
            {
                var go = ArtFactory.Create("debris", "spark", 0.13f, root.World, 15);
                go.transform.position = pos;
                go.GetComponent<SpriteRenderer>().color = color;

                var rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.gravityScale = 2.6f;                        // 真的受重力
                rb.velocity = new Vector2(Random.Range(-3.2f, 3.2f), Random.Range(1.4f, 4.0f));
                rb.angularVelocity = Random.Range(-360f, 360f);

                var col = go.AddComponent<CircleCollider2D>();
                col.radius = 0.5f;
                col.sharedMaterial = Bouncy();                 // 弹性材质：撞地会弹

                root.StartCoroutine(DebrisLife(go, Random.Range(1.8f, 2.8f)));
            }
            CourseEvidence.DebrisCount += count;
        }

        private IEnumerator DebrisLife(GameObject go, float life)
        {
            yield return new WaitForSeconds(life);
            if (go != null) UnityEngine.Object.Destroy(go);
        }

        private PhysicsMaterial2D Bouncy()
        {
            if (bouncyMat != null) return bouncyMat;
            bouncyMat = new PhysicsMaterial2D("Bouncy");
            bouncyMat.bounciness = 0.65f;
            bouncyMat.friction = 0.4f;
            return bouncyMat;
        }

        private void EnsureGround()
        {
            if (ground != null) return;
            var go = new GameObject("Ground");
            go.transform.SetParent(root.World, false);
            go.transform.position = new Vector3(0f, -5.7f, 0f);
            var col = go.AddComponent<BoxCollider2D>();        // 非 Trigger：真的挡住碎片
            col.size = new Vector2(14f, 0.3f);
            ground = go.transform;
        }
    }
}
