//------------------------------------------------------------
// Game Framework
//------------------------------------------------------------
// 此文件由工具自动生成，请勿直接修改。
//------------------------------------------------------------

using GameFramework;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    /// <summary>
    /// 自由模式创建物品配置表。
    /// </summary>
    public class DRMiniGame : DataRowBase
    {
        private int m_Id = 0;

        /// <summary>
        /// 获取编号。
        /// </summary>
        public override int Id
        {
            get
            {
                return m_Id;
            }
        }

        /// <summary>
        /// 获取名称。
        /// </summary>
        public string Name
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取资源名称。
        /// </summary>
        public string AssetName
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取实体逻辑id。
        /// </summary>
        public int LogicId
        {
            get;
            private set;
        }

        public override bool ParseDataRow(string dataRowString, object userData)
        {
            string[] columnStrings = dataRowString.Split(DataTableExtension.DataSplitSeparators);
            for (int i = 0; i < columnStrings.Length; i++)
            {
                columnStrings[i] = columnStrings[i].Trim(DataTableExtension.DataTrimSeparators);
            }

            int index = 0;
            index++;
            m_Id = int.Parse(columnStrings[index++]);
            index++;
            Name = columnStrings[index++];
            AssetName = columnStrings[index++];
            LogicId = int.Parse(columnStrings[index++]);

            GeneratePropertyArray();
            return true;
        }

        public override bool ParseDataRow(byte[] dataRowBytes, int startIndex, int length, object userData)
        {
            using (MemoryStream memoryStream = new MemoryStream(dataRowBytes, startIndex, length, false))
            {
                using (BinaryReader binaryReader = new BinaryReader(memoryStream, Encoding.UTF8))
                {
                    m_Id = binaryReader.Read7BitEncodedInt32();
                    Name = binaryReader.ReadString();
                    AssetName = binaryReader.ReadString();
                    LogicId = binaryReader.Read7BitEncodedInt32();
                }
            }

            GeneratePropertyArray();
            return true;
        }

        private void GeneratePropertyArray()
        {

        }
    }

    /// <summary>
    /// MiniGame枚举。
    /// </summary>
    public enum MiniGameEnum : int
    {
        /// <summary>
        /// 未知。
        /// <summary>
        Unknown = 0,
        /// <summary>
        /// 金币拾取
        /// </summary>
        金币拾取 = 1,
        /// <summary>
        /// 踢球玩法
        /// </summary>
        踢球玩法 = 2,
        /// <summary>
        /// 限时触发
        /// </summary>
        限时触发 = 3,
        /// <summary>
        /// 总计时触发
        /// </summary>
        总计时触发 = 4,
        /// <summary>
        /// 特技计分玩法
        /// </summary>
        特技计分 = 5,
        /// <summary>
        /// 拾取物塔身
        /// </summary>
        拾取物塔身 = 6,
        /// <summary>
        /// 拾取物塔顶
        /// </summary>
        拾取物塔顶 = 7,
        /// <summary>
        /// 拾取物滑轮
        /// </summary>
        拾取物滑轮 = 8,
        /// <summary>
        /// 线缆传送塔
        /// </summary>
        线缆传送塔 = 9,
        /// <summary>
        /// 独木桥
        /// </summary>
        独木桥 = 10,
        /// <summary>
        /// 破洞拱桥
        /// </summary>
        破洞拱桥 = 11,
        /// <summary>
        /// 机关桥
        /// </summary>
        机关桥 = 12,
        /// <summary>
        /// 滑板公园
        /// </summary>
        滑板公园 = 13,
        /// <summary>
        /// 到达最高峰
        /// </summary>
        到达最高峰 = 14,
        /// <summary>
        /// 路径点触发器
        /// </summary>
        路径点触发器 = 15,
        /// <summary>
        /// 滚石触发器
        /// </summary>
        滚石触发器 = 16,
        /// <summary>
        /// 滚石1
        /// </summary>
        滚石1 = 17,
        /// <summary>
        /// 滚石2
        /// </summary>
        滚石2 = 18,
        /// <summary>
        /// 出生点
        /// </summary>
        出生点 = 19,
        /// <summary>
        /// 立柱
        /// </summary>
        立柱 = 20,
        /// <summary>
        /// 立柱碰撞
        /// </summary>
        立柱碰撞 = 21,
        /// <summary>
        /// 立方体碰撞
        /// </summary>
        立方体碰撞 = 22,
        /// <summary>
        /// 凸斜面
        /// </summary>
        凸斜面 = 23,
        /// <summary>
        /// 凹斜面
        /// </summary>
        凹斜面 = 24,
        /// <summary>
        /// 伤害触发器
        /// </summary>
        伤害触发器 = 25,
        /// <summary>
        /// 限时踢球玩法
        /// </summary>
        限时踢球玩法 = 26,
        /// <summary>
        /// 斜坡跳台
        /// </summary>
        斜坡跳台 = 27,
    }


}
