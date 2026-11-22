using System.Runtime.InteropServices;
namespace MainGame
{
    [StructLayout(LayoutKind.Auto)]
    public struct SkillConsumeData
    {
        private float m_MP;
        private float m_HP;
        private float m_Erengy;
        private float m_Glod;
        private float m_Speed;
        private float m_Attack;
        private float m_Defense;
        private float m_Cooldown;

        public SkillConsumeData(float MP=0, float HP=0, float Erengy=0, float Glod=0, float Speed=0, 
        float Attack=0, float Defense=0, float cooldown=0)
        {
            m_MP = MP;
            m_HP = HP;
            m_Erengy = Erengy;
            m_Glod = Glod;
            m_Speed = Speed;
            m_Attack = Attack;
            m_Defense = Defense;
            m_Cooldown = cooldown;
        }

        /// <summary>
        /// 消耗魔法值
        /// </summary>
        public float MP
        {
            get { return m_MP; }
            set { m_MP = value; }
        }
        /// <summary>
        /// 消耗生命值
        /// </summary>
        public float HP
        {
            get { return m_HP; }
            set{m_HP = value;}

        }
        /// <summary>
        /// 消耗能量值
        /// </summary>
        public float Erengy
        {
            get { return m_Erengy; }
            set { m_Erengy = value; }
        }
        /// <summary>
        /// 消耗金钱
        /// </summary>
        public float Glod
        {
            get { return m_Glod; }
            set { m_Glod = value;}
        }

        public float Speed
        {
            get { return m_Speed; }
            set { m_Speed = value;}
        }

        public float Attack
        {
            get { return m_Attack; }
            set { m_Attack = value;}
        }
        /// <summary>
        /// 消耗防御
        /// </summary>
        public float Defense
        {
            get { return m_Defense; }
            set { m_Defense = value;}
        }
        /// <summary>
        /// 消耗技能冷却
        /// </summary>
        public float Cooldown
        {
            get { return m_Cooldown; }
            set { m_Cooldown = value;}
        }


    }

}