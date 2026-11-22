using UnityEngine;

namespace MainGame
{
    /// <summary>
    /// 挂在踢球玩法放置点的足球子物体上；位置/旋转/尺寸取自 Transform（尺寸用 lossyScale）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MiniGameKickBallBallPoint : MonoBehaviour
    {
        public MiniGameSpotKickBallBallData ToBallData()
        {
            return new MiniGameSpotKickBallBallData(
                transform.position,
                transform.rotation,
                transform.lossyScale);
        }
    }
}
