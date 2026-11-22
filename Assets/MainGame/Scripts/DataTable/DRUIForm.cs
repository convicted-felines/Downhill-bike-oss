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
    /// 界面配置表。
    /// </summary>
    public class DRUIForm : DataRowBase
    {
        private int m_Id = 0;

        /// <summary>
        /// 获取界面编号。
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
        /// 获取界面组名称。
        /// </summary>
        public string UIGroupName
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取是否允许多个界面实例。
        /// </summary>
        public bool AllowMultiInstance
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取是否隐藏被其覆盖的界面。
        /// </summary>
        public bool PauseCoveredUIForm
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
            UIGroupName = columnStrings[index++];
            AllowMultiInstance = bool.Parse(columnStrings[index++]);
            PauseCoveredUIForm = bool.Parse(columnStrings[index++]);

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
                    UIGroupName = binaryReader.ReadString();
                    AllowMultiInstance = binaryReader.ReadBoolean();
                    PauseCoveredUIForm = binaryReader.ReadBoolean();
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
    /// UIForm枚举。
    /// </summary>
    public enum UIFormEnum : int
    {
        /// <summary>
        /// 未知。
        /// <summary>
        Unknown = 0,
        /// <summary>
        /// 主界面
        /// </summary>
        主界面 = 100,
        /// <summary>
        /// 主界面设置窗口
        /// </summary>
        主界面设置 = 101,
        /// <summary>
        /// 选关窗口
        /// </summary>
        关卡选择窗口 = 102,
        /// <summary>
        /// 游戏控制窗口
        /// </summary>
        游戏控制窗口 = 103,
        /// <summary>
        /// 特技输入显示窗口
        /// </summary>
        特技输入显示窗口 = 104,
        /// <summary>
        /// 游戏内设置窗口
        /// </summary>
        游戏内设置窗口 = 105,
        /// <summary>
        /// 计时显示窗口
        /// </summary>
        计时显示窗口 = 106,
        /// <summary>
        /// 关卡结束弹窗
        /// </summary>
        关卡结束弹窗 = 107,
        /// <summary>
        /// 文字弹窗
        /// </summary>
        文字弹窗 = 109,
        /// <summary>
        /// 信息提示列表窗口
        /// </summary>
        信息提示列表窗口 = 110,
        /// <summary>
        /// 商店窗口
        /// </summary>
        商店窗口 = 111,
        /// <summary>
        /// 游戏选项窗口
        /// </summary>
        游戏选项窗口 = 112,
        /// <summary>
        /// 特技解锁窗口
        /// </summary>
        特技解锁窗口 = 113,
        /// <summary>
        /// 小游戏开始提示窗口
        /// </summary>
        小游戏开始提示窗口 = 114,
        /// <summary>
        /// 金币窗口
        /// </summary>
        金币窗口 = 115,
        /// <summary>
        /// 体力窗口
        /// </summary>
        体力窗口 = 116,
        /// <summary>
        /// 主界面抖音扩展
        /// </summary>
        主界面抖音扩展 = 117,
        /// <summary>
        /// 主界面微信扩展
        /// </summary>
        主界面微信扩展 = 118,
        /// <summary>
        /// 游戏控制窗口电脑端
        /// </summary>
        游戏控制窗口电脑端 = 119,
        /// <summary>
        /// 抖音添加侧边栏示例
        /// </summary>
        抖音添加侧边栏示例 = 120,
    }


}
