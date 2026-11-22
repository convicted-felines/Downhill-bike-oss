using GameFramework;
using TMPro;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 挂在特技解锁表「单元模板」根物体上，在 Inspector 中绑定 TMP_Text；
    /// 实例化后由 <see cref="StuntUnlockTableForm"/> 调用 <see cref="SetRow"/>，避免运行时遍历子树。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StuntUnlockTableRowView : MonoBehaviour
    {
        private const string LockedDisplayText = "?";

        [SerializeField] private TMP_Text m_StuntNameText;
        [SerializeField] private TMP_Text m_ReleaseInputText;
        [SerializeField] private TMP_Text m_NumberOfStuntDisplay;

        /// <summary>供表单校验：三处文本均已指定。</summary>
        public bool HasAllTextBindings =>
            m_StuntNameText != null && m_ReleaseInputText != null && m_NumberOfStuntDisplay != null;

        /// <summary>
        /// 未解锁或缺少特技数据时三处均为 <c>?</c>。
        /// 已解锁：名称按 <see cref="StuntActionData"/> 字段作 UITranslation 键查表；释放说明为 <see cref="StuntActionData.GetReleaseInputDisplayText"/>，不翻译。
        /// </summary>
        public void SetRow(BuiltinDataComponent.StuntUnlockTableRow row)
        {
            if (row == null)
            {
                return;
            }

            if (!row.IsUnlocked || row.Stunt == null)
            {
                ApplyLockedDisplay();
                return;
            }

            StuntActionData stunt = row.Stunt;
            if (m_StuntNameText != null)
            {
                m_StuntNameText.text = GameEntry.Localization.GetStuntTranslationString(stunt.stuntDisplayName ?? string.Empty);
            }

            if (m_ReleaseInputText != null)
            {
                m_ReleaseInputText.text = stunt.GetReleaseInputDisplayText() ?? string.Empty;
            }

            if (m_NumberOfStuntDisplay != null)
            {
                m_NumberOfStuntDisplay.text = row.CompleteReleaseCount.ToString();
            }
        }

        /// <summary>
        /// 未获得成就时三处均为 <c>?</c>。
        /// 已获得：名称 / 描述取自行数据（表字段为 UITranslation 键，构建时已查表）；描述复用释放按键文本位，次数位为空。
        /// </summary>
        public void SetAchievementRow(BuiltinDataComponent.AchievementUnlockTableRow row)
        {
            if (row == null)
            {
                return;
            }

            if (!row.IsObtained || row.Achievement == null)
            {
                ApplyLockedDisplay();
                return;
            }

            if (m_StuntNameText != null)
            {
                m_StuntNameText.text = row.AchievementNameText ?? string.Empty;
            }

            if (m_ReleaseInputText != null)
            {
                m_ReleaseInputText.text = row.AchievementDescriptionText ?? string.Empty;
            }

            if (m_NumberOfStuntDisplay != null)
            {
                m_NumberOfStuntDisplay.text = string.Empty;
            }
        }

        private void ApplyLockedDisplay()
        {
            if (m_StuntNameText != null)
            {
                m_StuntNameText.text = LockedDisplayText;
            }

            if (m_ReleaseInputText != null)
            {
                m_ReleaseInputText.text = LockedDisplayText;
            }

            if (m_NumberOfStuntDisplay != null)
            {
                m_NumberOfStuntDisplay.text = LockedDisplayText;
            }
        }
    }
}
