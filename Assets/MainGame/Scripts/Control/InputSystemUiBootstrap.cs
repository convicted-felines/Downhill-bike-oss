using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace MainGame
{
    /// <summary>
    /// 将场景中的 StandaloneInputModule 替换为 InputSystemUIInputModule（Both 模式下 UI 走新系统）。
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class InputSystemUiBootstrap : MonoBehaviour
    {
        private void Awake()
        {
            EnsureInputSystemUiModule();
        }

        public static void EnsureInputSystemUiModule()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                eventSystem = FindObjectOfType<EventSystem>();
            }

            if (eventSystem == null)
            {
                return;
            }

            if (eventSystem.GetComponent<InputSystemUIInputModule>() != null)
            {
                StandaloneInputModule legacy = eventSystem.GetComponent<StandaloneInputModule>();
                if (legacy != null)
                {
                    legacy.enabled = false;
                }

                return;
            }

            StandaloneInputModule oldModule = eventSystem.GetComponent<StandaloneInputModule>();
            if (oldModule != null)
            {
                Destroy(oldModule);
            }

            eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
        }
    }
}
