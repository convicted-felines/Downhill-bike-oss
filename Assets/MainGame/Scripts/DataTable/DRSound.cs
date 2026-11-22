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
    /// 声音配置表。
    /// </summary>
    public class DRSound : DataRowBase
    {
        private int m_Id = 0;

        /// <summary>
        /// 获取声音编号。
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
        /// 获取优先级（默认0，128最高，-128最低）。
        /// </summary>
        public int Priority
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取是否循环。
        /// </summary>
        public bool Loop
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取音量（0~1）。
        /// </summary>
        public float Volume
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取声音空间混合量（0为2D，1为3D，中间值混合效果）。
        /// </summary>
        public float SpatialBlend
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取声音最大距离。
        /// </summary>
        public float MaxDistance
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
            Priority = int.Parse(columnStrings[index++]);
            Loop = bool.Parse(columnStrings[index++]);
            Volume = float.Parse(columnStrings[index++]);
            SpatialBlend = float.Parse(columnStrings[index++]);
            MaxDistance = float.Parse(columnStrings[index++]);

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
                    Priority = binaryReader.Read7BitEncodedInt32();
                    Loop = binaryReader.ReadBoolean();
                    Volume = binaryReader.ReadSingle();
                    SpatialBlend = binaryReader.ReadSingle();
                    MaxDistance = binaryReader.ReadSingle();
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
    /// Sound枚举。
    /// </summary>
    public enum SoundEnum : int
    {
        /// <summary>
        /// 未知。
        /// <summary>
        Unknown = 0,
        /// <summary>
        /// 获得金币
        /// </summary>
        获得金币 = 1000,
        /// <summary>
        /// 游戏胜利
        /// </summary>
        游戏胜利 = 1001,
        /// <summary>
        /// 游戏失败
        /// </summary>
        游戏失败 = 1002,
        /// <summary>
        /// 经过触发点
        /// </summary>
        经过触发点 = 1003,
        /// <summary>
        /// 游戏开始
        /// </summary>
        游戏开始 = 1004,
        /// <summary>
        /// 脚步默认地面
        /// </summary>
        脚步默认地面 = 1100,
        /// <summary>
        /// 角色起跳
        /// </summary>
        角色起跳 = 1101,
        /// <summary>
        /// 角色起跳落地
        /// </summary>
        角色起跳落地 = 1102,
        /// <summary>
        /// 角色变成布偶摔倒
        /// </summary>
        角色摔倒 = 1103,
        /// <summary>
        /// 自行车胎噪路噪循环
        /// </summary>
        自行车胎噪路噪循环 = 1200,
        /// <summary>
        /// 耳边风声
        /// </summary>
        风声 = 1201,
        /// <summary>
        /// 自行车滑行空转循环
        /// </summary>
        自行车滑行空转循环 = 1202,
        /// <summary>
        /// 自行车刹车摩擦循环
        /// </summary>
        自行车刹车摩擦循环 = 1203,
        /// <summary>
        /// 自行车着地冲击
        /// </summary>
        自行车着地冲击 = 1204,
        /// <summary>
        /// 自行车起跳
        /// </summary>
        自行车起跳 = 1205,
        /// <summary>
        /// 自行车车身碰撞
        /// </summary>
        自行车车身碰撞 = 1206,
        /// <summary>
        /// 木琴do
        /// </summary>
        木琴do = 2000,
        /// <summary>
        /// 木琴re
        /// </summary>
        木琴re = 2001,
        /// <summary>
        /// 木琴mi
        /// </summary>
        木琴mi = 2002,
        /// <summary>
        /// 木琴fa
        /// </summary>
        木琴fa = 2003,
        /// <summary>
        /// 木琴so
        /// </summary>
        木琴so = 2004,
        /// <summary>
        /// 木琴la
        /// </summary>
        木琴la = 2005,
        /// <summary>
        /// 木琴si
        /// </summary>
        木琴si = 2006,
    }


}
