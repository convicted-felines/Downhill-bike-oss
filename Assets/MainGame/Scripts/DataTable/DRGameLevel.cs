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
    /// 关卡配置表。
    /// </summary>
    public class DRGameLevel : DataRowBase
    {
        private int m_Id = 0;

        /// <summary>
        /// 获取关卡id。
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
        /// 获取章节id。
        /// </summary>
        public int ChapterId
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取跳转场景id。
        /// </summary>
        public int SceneId
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取流程id。
        /// </summary>
        public int ProcedureId
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取实体名称。
        /// </summary>
        public string EntityName
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取实体逻辑id。
        /// </summary>
        public int EntityLogicId
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取体力扣除。
        /// </summary>
        public int Stamina
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取时间限制 秒。
        /// </summary>
        public int TimeLimit
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取章节名称。
        /// </summary>
        public string ChapterName
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取其他配置。
        /// </summary>
        public string OtherData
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
            ChapterId = int.Parse(columnStrings[index++]);
            SceneId = int.Parse(columnStrings[index++]);
            ProcedureId = int.Parse(columnStrings[index++]);
            EntityName = columnStrings[index++];
            EntityLogicId = int.Parse(columnStrings[index++]);
            Stamina = int.Parse(columnStrings[index++]);
            TimeLimit = int.Parse(columnStrings[index++]);
            ChapterName = columnStrings[index++];
            OtherData = columnStrings[index++];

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
                    ChapterId = binaryReader.Read7BitEncodedInt32();
                    SceneId = binaryReader.Read7BitEncodedInt32();
                    ProcedureId = binaryReader.Read7BitEncodedInt32();
                    EntityName = binaryReader.ReadString();
                    EntityLogicId = binaryReader.Read7BitEncodedInt32();
                    Stamina = binaryReader.Read7BitEncodedInt32();
                    TimeLimit = binaryReader.Read7BitEncodedInt32();
                    ChapterName = binaryReader.ReadString();
                    OtherData = binaryReader.ReadString();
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
    /// GameLevel枚举。
    /// </summary>
    public enum GameLevelEnum : int
    {
        /// <summary>
        /// 未知。
        /// <summary>
        Unknown = 0,
        /// <summary>
        /// 角色控制教学
        /// </summary>
        序章0 = 1,
        /// <summary>
        /// 骑行教学
        /// </summary>
        序章1 = 2,
        /// <summary>
        /// 越野骑行
        /// </summary>
        序章2 = 3,
        /// <summary>
        /// 高级控制特技
        /// </summary>
        序章3 = 4,
        /// <summary>
        /// 
        /// </summary>
        敬请期待 = 5,
    }


}
