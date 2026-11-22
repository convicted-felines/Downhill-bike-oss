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
    public class DRShop : DataRowBase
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
        /// 获取商品类型。
        /// </summary>
        public string GoodsType
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取商品id。
        /// </summary>
        public int GoodsId
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取货币类型。
        /// </summary>
        public string CurrencyType
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取价格。
        /// </summary>
        public int Price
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
            GoodsType = columnStrings[index++];
            GoodsId = int.Parse(columnStrings[index++]);
            CurrencyType = columnStrings[index++];
            Price = int.Parse(columnStrings[index++]);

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
                    GoodsType = binaryReader.ReadString();
                    GoodsId = binaryReader.Read7BitEncodedInt32();
                    CurrencyType = binaryReader.ReadString();
                    Price = binaryReader.Read7BitEncodedInt32();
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
    /// Shop枚举。
    /// </summary>
    public enum ShopEnum : int
    {
        /// <summary>
        /// 未知。
        /// <summary>
        Unknown = 0,
        /// <summary>
        /// 
        /// </summary>
        车1 = 1,
        /// <summary>
        /// 
        /// </summary>
        车2 = 2,
        /// <summary>
        /// 
        /// </summary>
        车3 = 3,
        /// <summary>
        /// 
        /// </summary>
        车4 = 4,
        /// <summary>
        /// 
        /// </summary>
        角色3 = 5,
        /// <summary>
        /// 
        /// </summary>
        角色4 = 6,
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
    }


}
