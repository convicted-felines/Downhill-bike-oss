using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;

namespace MainGame
{
    

    [StructLayout(LayoutKind.Auto)]
    public struct FruitImpact
    {

        private float m_AdditionHp;
        private float m_AdditionMp;

        public FruitImpact(float AdditionHP,float AdditionMP)
        {
            m_AdditionHp = AdditionHP;
            m_AdditionMp = AdditionMP;
        }

        public float AdditionHP
        {
            get { return m_AdditionHp; }
        }
        public float AdditionMP
        {
            get { return m_AdditionMp; }
        }
    }

    public struct TalentData
    {

    }
   
}