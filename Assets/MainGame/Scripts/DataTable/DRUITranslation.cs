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
    public class DRUITranslation : DataRowBase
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
        /// 获取中文简体。
        /// </summary>
        public string ChineseSimplified
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取英语。
        /// </summary>
        public string English
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取中文繁体。
        /// </summary>
        public string ChineseTraditional
        {
            get;
            private set;
        }

        /// <summary>
        /// 获取韩语。
        /// </summary>
        public string Korean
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
            ChineseSimplified = columnStrings[index++];
            English = columnStrings[index++];
            ChineseTraditional = columnStrings[index++];
            Korean = columnStrings[index++];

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
                    ChineseSimplified = binaryReader.ReadString();
                    English = binaryReader.ReadString();
                    ChineseTraditional = binaryReader.ReadString();
                    Korean = binaryReader.ReadString();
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
    /// UITranslation枚举。
    /// </summary>
    public enum UITranslationEnum : int
    {
        /// <summary>
        /// 未知。
        /// <summary>
        Unknown = 0,
        /// <summary>
        /// UI翻译
        /// </summary>
        速降单车 = 100,
        /// <summary>
        /// 
        /// </summary>
        生涯模式 = 101,
        /// <summary>
        /// 
        /// </summary>
        自由模式 = 102,
        /// <summary>
        /// 
        /// </summary>
        设置 = 103,
        /// <summary>
        /// 
        /// </summary>
        音乐 = 104,
        /// <summary>
        /// 
        /// </summary>
        音效 = 105,
        /// <summary>
        /// 
        /// </summary>
        语言切换提示 = 106,
        /// <summary>
        /// 
        /// </summary>
        结语 = 107,
        /// <summary>
        /// 
        /// </summary>
        商店 = 108,
        /// <summary>
        /// 
        /// </summary>
        车辆 = 109,
        /// <summary>
        /// 
        /// </summary>
        角色 = 110,
        /// <summary>
        /// 
        /// </summary>
        饰品 = 111,
        /// <summary>
        /// 
        /// </summary>
        购买 = 112,
        /// <summary>
        /// 
        /// </summary>
        卸下 = 113,
        /// <summary>
        /// 
        /// </summary>
        装备 = 114,
        /// <summary>
        /// 
        /// </summary>
        特技 = 115,
        /// <summary>
        /// 
        /// </summary>
        小游戏开始确认 = 116,
        /// <summary>
        /// 
        /// </summary>
        小游戏关闭 = 117,
        /// <summary>
        /// 
        /// </summary>
        体力消耗 = 118,
        /// <summary>
        /// 
        /// </summary>
        金钱奖励 = 119,
        /// <summary>
        /// 
        /// </summary>
        时间限制 = 120,
        /// <summary>
        /// 
        /// </summary>
        用时 = 121,
        /// <summary>
        /// 
        /// </summary>
        行驶里程 = 122,
        /// <summary>
        /// 
        /// </summary>
        挑战成功 = 123,
        /// <summary>
        /// 
        /// </summary>
        挑战失败 = 124,
        /// <summary>
        /// 
        /// </summary>
        体力补充提示 = 125,
        /// <summary>
        /// 
        /// </summary>
        金钱补充提示 = 126,
        /// <summary>
        /// 
        /// </summary>
        离开游戏 = 127,
        /// <summary>
        /// 
        /// </summary>
        平均时速 = 128,
        /// <summary>
        /// 
        /// </summary>
        传送塔维修提示 = 129,
        /// <summary>
        /// 
        /// </summary>
        传送确认 = 130,
        /// <summary>
        /// 
        /// </summary>
        拾取提示 = 131,
        /// <summary>
        /// 
        /// </summary>
        离开传送提示 = 132,
        /// <summary>
        /// 
        /// </summary>
        敬请期待 = 133,
        /// <summary>
        /// 
        /// </summary>
        开始踢球玩法 = 134,
        /// <summary>
        /// 
        /// </summary>
        成就 = 135,
        /// <summary>
        /// 
        /// </summary>
        回到菜单 = 136,
        /// <summary>
        /// 
        /// </summary>
        下一关 = 137,
        /// <summary>
        /// 
        /// </summary>
        再试一次 = 138,
        /// <summary>
        /// 
        /// </summary>
        特技玩法提示 = 139,
        /// <summary>
        /// 
        /// </summary>
        过关分数 = 140,
        /// <summary>
        /// 
        /// </summary>
        解锁了 = 141,
        /// <summary>
        /// 
        /// </summary>
        金币不足 = 142,
        /// <summary>
        /// 
        /// </summary>
        金币 = 143,
        /// <summary>
        /// 
        /// </summary>
        体力 = 144,
        /// <summary>
        /// 
        /// </summary>
        作者的话 = 145,
        /// <summary>
        /// 
        /// </summary>
        自由模式挑战提示 = 146,
        /// <summary>
        /// 
        /// </summary>
        触屏控制 = 147,
        /// <summary>
        /// 
        /// </summary>
        摇杆控制前进 = 148,
        /// <summary>
        /// 
        /// </summary>
        扳机控制前进 = 149,
        /// <summary>
        /// 
        /// </summary>
        关闭 = 150,
        /// <summary>
        /// 提示文本
        /// </summary>
        留空 = 200,
        /// <summary>
        /// 
        /// </summary>
        自由骑行 = 202,
        /// <summary>
        /// 
        /// </summary>
        新手赛 = 203,
        /// <summary>
        /// 
        /// </summary>
        新手关语句1 = 204,
        /// <summary>
        /// 
        /// </summary>
        新手关语句2 = 205,
        /// <summary>
        /// 
        /// </summary>
        新手关语句3 = 206,
        /// <summary>
        /// 
        /// </summary>
        新手关语句4 = 207,
        /// <summary>
        /// 
        /// </summary>
        新手关语句5 = 208,
        /// <summary>
        /// 
        /// </summary>
        新手关语句7 = 209,
        /// <summary>
        /// 
        /// </summary>
        序章1提示语句 = 210,
        /// <summary>
        /// 
        /// </summary>
        序章2提示语句 = 211,
        /// <summary>
        /// 
        /// </summary>
        序章3提示语句1 = 212,
        /// <summary>
        /// 
        /// </summary>
        序章3提示语句2 = 213,
        /// <summary>
        /// 
        /// </summary>
        序章3提示语句3 = 214,
        /// <summary>
        /// 
        /// </summary>
        序章3提示语句4 = 215,
        /// <summary>
        /// 
        /// </summary>
        序章3提示语句5 = 216,
        /// <summary>
        /// 交互点语句
        /// </summary>
        出生点语句 = 300,
        /// <summary>
        /// 
        /// </summary>
        传送语句 = 301,
        /// <summary>
        /// 
        /// </summary>
        北面山脊速降线A = 302,
        /// <summary>
        /// 
        /// </summary>
        北面山脊速降线B = 303,
        /// <summary>
        /// 
        /// </summary>
        北面山脊速降线C = 304,
        /// <summary>
        /// 
        /// </summary>
        北面山谷速降线A = 305,
        /// <summary>
        /// 
        /// </summary>
        地图环线 = 306,
        /// <summary>
        /// 
        /// </summary>
        北面阶梯谷速降赛 = 307,
        /// <summary>
        /// 
        /// </summary>
        新手环线 = 308,
        /// <summary>
        /// 
        /// </summary>
        新手越野环线 = 309,
        /// <summary>
        /// 
        /// </summary>
        南面阶梯越野速降路线A = 310,
        /// <summary>
        /// 
        /// </summary>
        西部山谷盘山路登山路线 = 311,
        /// <summary>
        /// 
        /// </summary>
        西部山谷盘山路下山路线 = 312,
        /// <summary>
        /// 
        /// </summary>
        南面阶梯越野速降路线B = 313,
        /// <summary>
        /// 
        /// </summary>
        东部悬崖线 = 314,
        /// <summary>
        /// 
        /// </summary>
        西部山谷速降路线A = 315,
        /// <summary>
        /// 
        /// </summary>
        北面山谷速降线B = 316,
        /// <summary>
        /// 
        /// </summary>
        北面山谷速降线C = 317,
        /// <summary>
        /// 
        /// </summary>
        西部山脊速降线A = 318,
        /// <summary>
        /// 
        /// </summary>
        西部山脊速降线B = 319,
        /// <summary>
        /// 
        /// </summary>
        西部山谷速降路线B = 320,
        /// <summary>
        /// 
        /// </summary>
        北向登山路线 = 321,
        /// <summary>
        /// 
        /// </summary>
        南部沙滩传送塔 = 322,
        /// <summary>
        /// 
        /// </summary>
        南部阶梯中部传送塔 = 323,
        /// <summary>
        /// 
        /// </summary>
        西部山脊传送塔A = 324,
        /// <summary>
        /// 
        /// </summary>
        西部山丘传送塔 = 325,
        /// <summary>
        /// 
        /// </summary>
        西部山脊传送塔B = 326,
        /// <summary>
        /// 
        /// </summary>
        西北部山丘传送塔 = 327,
        /// <summary>
        /// 
        /// </summary>
        西部坪地传送塔 = 328,
        /// <summary>
        /// 
        /// </summary>
        北部山脊传送塔A = 329,
        /// <summary>
        /// 
        /// </summary>
        北部山脊传送塔B = 330,
        /// <summary>
        /// 
        /// </summary>
        北部山丘传送塔A = 331,
        /// <summary>
        /// 
        /// </summary>
        北部山丘传送塔B = 332,
        /// <summary>
        /// 
        /// </summary>
        东北部山丘传送塔 = 333,
        /// <summary>
        /// 
        /// </summary>
        北部坪地传送塔 = 334,
        /// <summary>
        /// 
        /// </summary>
        中部坪地传送塔A = 335,
        /// <summary>
        /// 
        /// </summary>
        南部悬崖传送塔 = 336,
        /// <summary>
        /// 
        /// </summary>
        南部山丘传送塔 = 337,
        /// <summary>
        /// 
        /// </summary>
        中部坪地传送塔B = 338,
        /// <summary>
        /// 
        /// </summary>
        中部坪地传送塔C = 339,
        /// <summary>
        /// 
        /// </summary>
        北部侧峰传送塔 = 340,
        /// <summary>
        /// 
        /// </summary>
        沙滩盆地环线 = 341,
        /// <summary>
        /// 
        /// </summary>
        南部森林环线 = 342,
        /// <summary>
        /// 特技翻译
        /// </summary>
        前空翻 = 500,
        /// <summary>
        /// 
        /// </summary>
        后空翻 = 501,
        /// <summary>
        /// 
        /// </summary>
        超级前空翻 = 502,
        /// <summary>
        /// 
        /// </summary>
        超级后空翻 = 503,
        /// <summary>
        /// 
        /// </summary>
        左旋 = 504,
        /// <summary>
        /// 
        /// </summary>
        右旋 = 505,
        /// <summary>
        /// 
        /// </summary>
        左转身 = 506,
        /// <summary>
        /// 
        /// </summary>
        右转身 = 507,
        /// <summary>
        /// 
        /// </summary>
        后转身 = 508,
        /// <summary>
        /// 
        /// </summary>
        浮空 = 509,
        /// <summary>
        /// 
        /// </summary>
        破风钻 = 510,
        /// <summary>
        /// 成就翻译
        /// </summary>
        超速了 = 600,
        /// <summary>
        /// 
        /// </summary>
        收藏家 = 601,
        /// <summary>
        /// 
        /// </summary>
        飞起来 = 602,
        /// <summary>
        /// 
        /// </summary>
        比山高 = 603,
        /// <summary>
        /// 
        /// </summary>
        超速了描述 = 604,
        /// <summary>
        /// 
        /// </summary>
        收藏家描述 = 605,
        /// <summary>
        /// 
        /// </summary>
        飞起来描述 = 606,
        /// <summary>
        /// 
        /// </summary>
        比山高描述 = 607,
        /// <summary>
        /// 角色饰品翻译
        /// </summary>
        车1 = 800,
        /// <summary>
        /// 
        /// </summary>
        车2 = 801,
        /// <summary>
        /// 
        /// </summary>
        车3 = 802,
        /// <summary>
        /// 
        /// </summary>
        车4 = 803,
        /// <summary>
        /// 
        /// </summary>
        角色1 = 804,
        /// <summary>
        /// 
        /// </summary>
        角色2 = 805,
        /// <summary>
        /// 
        /// </summary>
        角色3 = 806,
        /// <summary>
        /// 
        /// </summary>
        角色4 = 807,
        /// <summary>
        /// 
        /// </summary>
        女T恤 = 808,
        /// <summary>
        /// 
        /// </summary>
        男T恤 = 809,
        /// <summary>
        /// 
        /// </summary>
        女背心 = 810,
        /// <summary>
        /// 
        /// </summary>
        女长裤 = 811,
        /// <summary>
        /// 
        /// </summary>
        女短裤 = 812,
        /// <summary>
        /// 
        /// </summary>
        男长裤 = 813,
        /// <summary>
        /// 
        /// </summary>
        头盔黑 = 814,
        /// <summary>
        /// 
        /// </summary>
        头盔红 = 815,
        /// <summary>
        /// 
        /// </summary>
        头盔绿 = 816,
        /// <summary>
        /// 
        /// </summary>
        头盔蓝 = 817,
        /// <summary>
        /// 
        /// </summary>
        板鞋女 = 818,
        /// <summary>
        /// 
        /// </summary>
        板鞋男 = 819,
    }


}
