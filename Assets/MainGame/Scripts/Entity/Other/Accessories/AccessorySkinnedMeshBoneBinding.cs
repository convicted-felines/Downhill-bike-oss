using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 蒙皮服装饰品必填：骨骼名与 sharedMesh 的 bindpose 顺序一致，运行时映射到角色骨架。
    /// 制作规范见 Assets/MainGame/DataTables/Md/蒙皮服装饰品预制体制作规范.md
    /// </summary>
    public class AccessorySkinnedMeshBoneBinding : MonoBehaviour
    {
        [Tooltip("与 SkinnedMeshRenderer.sharedMesh 的 bindpose 顺序一致")]
        [SerializeField]
        private string[] m_BoneNames;

        [SerializeField]
        private string m_RootBoneName = "Hips";

        public string[] BoneNames => m_BoneNames;

        public string RootBoneName => m_RootBoneName;
    }
}
