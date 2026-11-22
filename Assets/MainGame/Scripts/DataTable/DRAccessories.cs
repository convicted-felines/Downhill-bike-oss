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
    /// 配置表。
    /// </summary>
    public class DRAccessories : DataRowBase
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
        /// 获取饰品类型。
        /// </summary>
        public string Type
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取附加类型。
        /// </summary>
        public string AttachType
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取允许装备的角色Id（Cyclist表Id，逗号分隔；留空表示任意角色）。
        /// </summary>
        public string AllowedCyclistIds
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
            Type = columnStrings[index++];
            AttachType = columnStrings[index++];
            AllowedCyclistIds = columnStrings[index++];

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
                    Type = binaryReader.ReadString();
                    AttachType = binaryReader.ReadString();
                    AllowedCyclistIds = binaryReader.ReadString();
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
    /// Accessories枚举。
    /// </summary>
    public enum AccessoriesEnum : int
    {
        /// <summary>
        /// 未知。
        /// <summary>
        Unknown = 0,
        /// <summary>
        /// 
        /// </summary>
        女T恤 = 1,
        /// <summary>
        /// 
        /// </summary>
        男T恤 = 2,
        /// <summary>
        /// 
        /// </summary>
        女背心 = 3,
        /// <summary>
        /// 
        /// </summary>
        女长裤 = 4,
        /// <summary>
        /// 
        /// </summary>
        女短裤 = 5,
        /// <summary>
        /// 
        /// </summary>
        男长裤 = 6,
        /// <summary>
        /// 
        /// </summary>
        头盔黑 = 7,
        /// <summary>
        /// 
        /// </summary>
        头盔红 = 8,
        /// <summary>
        /// 
        /// </summary>
        头盔绿 = 9,
        /// <summary>
        /// 
        /// </summary>
        头盔蓝 = 10,
        /// <summary>
        /// 
        /// </summary>
        板鞋女 = 11,
        /// <summary>
        /// 
        /// </summary>
        板鞋男 = 12,
    }


}
