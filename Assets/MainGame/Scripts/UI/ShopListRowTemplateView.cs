using TMPro;
using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 挂在商店「商品单元 / 库存单元」行模板根物体上，在 Inspector 中拖拽绑定名称 / 价格文本与按钮；
    /// 由 <see cref="ShopForm"/> 读取，避免依赖子节点固定命名。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopListRowTemplateView : MonoBehaviour
    {
        [SerializeField] private TMP_Text m_NameText;
        [SerializeField] private TMP_Text m_PriceText;
        [SerializeField] private CommonButton m_EquipButton;
        [SerializeField] private CommonButton m_PurchaseButton;

        public TMP_Text NameText => m_NameText;

        /// <summary>库存行等可不绑定。</summary>
        public TMP_Text PriceText => m_PriceText;

        public CommonButton EquipButton => m_EquipButton;

        /// <summary>库存行等可不绑定。</summary>
        public CommonButton PurchaseButton => m_PurchaseButton;

        /// <summary>名称与装备为必填；价格与购买按钮在库存模板中可为空。</summary>
        public bool HasRequiredBindings => m_NameText != null && m_EquipButton != null;
    }
}
