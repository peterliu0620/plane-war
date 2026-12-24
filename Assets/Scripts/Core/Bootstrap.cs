using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 运行时自举：不依赖 .unity 场景里挂载任何脚本，
    /// 进入 Play（或打包后启动）时自动创建游戏根对象。
    /// 好处：工程里没有 prefab/GUID 引用，换电脑打开也不会丢引用。
    /// </summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Start()
        {
            if (UnityEngine.Object.FindObjectOfType<GameRoot>() != null) return;

            var go = new GameObject("PlaneWar.Root");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<GameRoot>();
        }
    }
}
