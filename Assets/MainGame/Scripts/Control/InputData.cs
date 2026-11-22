using System;
using System.Collections.Generic;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public class InputData
    {
        private Dictionary<InputSourceType, Dictionary<string, float>> m_AxisInput = new Dictionary<InputSourceType, Dictionary<string, float>>()
        {
            { InputSourceType.Keyboard_Mouse, new Dictionary<string, float>() },
            { InputSourceType.Joystick, new Dictionary<string, float>() },
            { InputSourceType.TouchScreen, new Dictionary<string, float>() }
        };
        private Dictionary<InputSourceType, Dictionary<KeyCode, KEYACTION>> m_KeyInput = new Dictionary<InputSourceType, Dictionary<KeyCode, KEYACTION>>()
        {
            { InputSourceType.Keyboard_Mouse, new Dictionary<KeyCode, KEYACTION>() },
            { InputSourceType.Joystick, new Dictionary<KeyCode, KEYACTION>() },
            { InputSourceType.TouchScreen, new Dictionary<KeyCode, KEYACTION>() }
        };

        private Dictionary<InputSourceType, bool> m_InputSourceActive = new Dictionary<InputSourceType, bool>()
        {
            { InputSourceType.Keyboard_Mouse, false },
            { InputSourceType.Joystick, false },
            { InputSourceType.TouchScreen,false }
        };

        private Dictionary<int, string> m_stuntActions = new Dictionary<int, string>();

        /// <summary>
        /// 本帧触发的基础动作列表（动作名称），供调试或其它消费者使用
        /// </summary>
        private List<string> m_basicActionsTriggered = new List<string>();

        public void SetAxisInput(string axisName, float value, InputSourceType type = InputSourceType.Keyboard_Mouse)
        {
            if (Math.Abs(value) > 0.01f)
            {
                SetInputSourceActive(type, true);
                m_AxisInput[type][axisName] = value;
            }


        }
        public void SetKeyInput(KeyCode key, KEYACTION action, InputSourceType type = InputSourceType.Keyboard_Mouse)
        {
            if (action != KEYACTION.none)
            {
                // Log.Info("InputData"+ "SetKeyInput: " + key + " " + action);
                SetInputSourceActive(type, true);
            }

            m_KeyInput[type][key] = action;
        }

        public void SetInputSourceActive(InputSourceType type, bool active)
        {
            m_InputSourceActive[type] = active;
        }



        public bool GetKey(KeyCode key)
        {
            return m_KeyInput[InputSourceType.Keyboard_Mouse][key] == KEYACTION.active || m_KeyInput[InputSourceType.Joystick][key] == KEYACTION.active || m_KeyInput[InputSourceType.TouchScreen][key] == KEYACTION.active;
        }
        public bool GetKeyDown(KeyCode key)
        {
            return m_KeyInput[InputSourceType.Keyboard_Mouse][key] == KEYACTION.down || m_KeyInput[InputSourceType.Joystick][key] == KEYACTION.down || m_KeyInput[InputSourceType.TouchScreen][key] == KEYACTION.down;
        }
        public bool GetKeyUp(KeyCode key)
        {
            return m_KeyInput[InputSourceType.Keyboard_Mouse][key] == KEYACTION.up || m_KeyInput[InputSourceType.Joystick][key] == KEYACTION.up || m_KeyInput[InputSourceType.TouchScreen][key] == KEYACTION.up;
        }

        /// <summary>
        /// 获取最大是轴输入值
        /// </summary>
        /// <param name="axisName"></param>
        /// <returns></returns>
        public float GetAxis(string axisName)
        {
            float a1 = m_AxisInput[InputSourceType.Keyboard_Mouse].ContainsKey(axisName) ? m_AxisInput[InputSourceType.Keyboard_Mouse][axisName] : 0.0f;
            float a2 = m_AxisInput[InputSourceType.Joystick].ContainsKey(axisName) ? m_AxisInput[InputSourceType.Joystick][axisName] : 0.0f;
            float a3 = m_AxisInput[InputSourceType.TouchScreen].ContainsKey(axisName) ? m_AxisInput[InputSourceType.TouchScreen][axisName] : 0.0f;

            return Math.Max(a1, Math.Max(a2, a3));
        }

        /// <summary>
        /// 获取按键状态
        /// </summary>
        public bool GetKey(KeyCode key, InputSourceType type)
        {
            return m_KeyInput.ContainsKey(type) && m_KeyInput[type].ContainsKey(key) && m_KeyInput[type][key] == KEYACTION.active;
        }
        public bool GetKeyDown(KeyCode key, InputSourceType type = InputSourceType.Keyboard_Mouse)
        {
            return m_KeyInput.ContainsKey(type) && m_KeyInput[type].ContainsKey(key) && m_KeyInput[type][key] == KEYACTION.down;
        }
        public bool GetKeyUp(KeyCode key, InputSourceType type = InputSourceType.Keyboard_Mouse)
        {
            return m_KeyInput.ContainsKey(type) && m_KeyInput[type].ContainsKey(key) && m_KeyInput[type][key] == KEYACTION.up;
        }

        public float GetAxis(string axisName, InputSourceType type = InputSourceType.Keyboard_Mouse)
        {
            return m_AxisInput.ContainsKey(type) && m_AxisInput[type].ContainsKey(axisName) ? m_AxisInput[type][axisName] : 0.0f;
        }

        public bool IsInputSourceActive(InputSourceType type)
        {
            return m_InputSourceActive.ContainsKey(type) && m_InputSourceActive[type];
        }


        public void SetStuntAction(int id, string action)
        {
            m_stuntActions.Add(id, action);
        }
        public void RemoveStuntAction(int id)
        {
            m_stuntActions.Remove(id);
        }

        /// <summary>
        /// 清空仍在队列中的有效特技（例如落地时丢弃空中积累的特技窗口）。
        /// </summary>
        public void ClearAllStuntActions()
        {
            m_stuntActions.Clear();
        }

        /// <summary>
        /// 清空本帧已标记触发的基础动作列表。
        /// </summary>
        public void ClearBasicActionsTriggered()
        {
            m_basicActionsTriggered.Clear();
        }

        public Dictionary<int, string> StuntActions
        {
            get { return m_stuntActions; }
        }

        public IReadOnlyList<string> BasicActionsTriggered => m_basicActionsTriggered;

        public void AddBasicActionTriggered(string actionName)
        {
            if (!string.IsNullOrEmpty(actionName) && !m_basicActionsTriggered.Contains(actionName))
                m_basicActionsTriggered.Add(actionName);
        }

        public void clearDataUpdate()
        {
            foreach (var kvp in m_AxisInput)
            {
                kvp.Value.Clear();
            }
            foreach (var kvp in m_KeyInput)
            {
                kvp.Value.Clear();
            }

            m_InputSourceActive.Clear();

            m_basicActionsTriggered.Clear();
        }

        /// <summary>清除指定输入源的轴，供 UI 消费手柄导航后避免穿透到玩法。</summary>
        public void ClearAxisInput(string axisName, InputSourceType type)
        {
            if (m_AxisInput.ContainsKey(type))
            {
                m_AxisInput[type].Remove(axisName);
            }
        }

        /// <summary>清除指定输入源的键，供 UI 消费手柄确认/取消后避免穿透到玩法。</summary>
        public void ClearKeyInput(KeyCode key, InputSourceType type)
        {
            if (m_KeyInput.ContainsKey(type))
            {
                m_KeyInput[type].Remove(key);
            }
        }
    }

    public enum InputMode
    {
        /// <summary>
        /// 竞速模式
        /// </summary>
        Racing,
        /// <summary>
        /// 特技模式
        /// </summary>
        Stunt,
        /// <summary>
        /// 自由模式
        /// </summary>
        free,
    }

    public enum KEYACTION
    {
        none,
        down,
        up,
        active,
    }

    public enum InputSourceType
    {
        None = 0,
        Keyboard_Mouse,
        Joystick,
        TouchScreen,
    }




}