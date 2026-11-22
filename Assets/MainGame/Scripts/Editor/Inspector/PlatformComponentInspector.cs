using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace UnityGameFramework.Editor
{
    [CustomEditor(typeof(MainGame.PlatformComponent))]
    internal sealed class PlatformComponentInspector : GameFrameworkInspector
    {
        private const string CustomOptionName = "<Custom>";

        private SerializedProperty m_InitializeOnAwake;
        private SerializedProperty m_PlatformHelperTypeName;
        private SerializedProperty m_CustomPlatformHelper;

        private string[] m_PlatformHelperTypeNames;
        private int m_PlatformHelperTypeNameIndex;

        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();

            serializedObject.UpdateIfRequiredOrScript();

            if (!CacheSerializedProperties())
            {
                EditorGUILayout.HelpBox("Platform inspector initialization failed, fallback to default inspector.", MessageType.Warning);
                DrawDefaultInspector();
                serializedObject.ApplyModifiedProperties();
                return;
            }

            if (m_PlatformHelperTypeNames == null || m_PlatformHelperTypeNames.Length == 0)
            {
                RefreshTypeNames();
            }

            MainGame.PlatformComponent t = (MainGame.PlatformComponent)target;

            EditorGUILayout.PropertyField(m_InitializeOnAwake);

            EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode);
            {
                DrawPlatformHelperPopup();
            }
            EditorGUI.EndDisabledGroup();

            DrawSelectedHelperSettings(t);

            if (EditorApplication.isPlaying && IsPrefabInHierarchy(t.gameObject))
            {
                EditorGUILayout.LabelField("Current Platform", t.CurrentPlatform.ToString());
                EditorGUILayout.LabelField("Current Service", string.IsNullOrEmpty(t.CurrentServiceName) ? "<Unknown>" : t.CurrentServiceName);
            }

            serializedObject.ApplyModifiedProperties();

            Repaint();
        }

        protected override void OnCompileComplete()
        {
            base.OnCompileComplete();
            RefreshTypeNames();
        }

        private void OnEnable()
        {
            CacheSerializedProperties();
            RefreshTypeNames();
        }

        private bool CacheSerializedProperties()
        {
            m_InitializeOnAwake ??= serializedObject.FindProperty("m_InitializeOnAwake");
            m_PlatformHelperTypeName ??= serializedObject.FindProperty("m_PlatformHelperTypeName");
            m_CustomPlatformHelper ??= serializedObject.FindProperty("m_CustomPlatformHelper");
            return m_InitializeOnAwake != null && m_PlatformHelperTypeName != null && m_CustomPlatformHelper != null;
        }

        private void DrawPlatformHelperPopup()
        {
            int selectedIndex = EditorGUILayout.Popup("Platform Helper", m_PlatformHelperTypeNameIndex, m_PlatformHelperTypeNames);
            if (selectedIndex != m_PlatformHelperTypeNameIndex)
            {
                m_PlatformHelperTypeNameIndex = selectedIndex;
                m_PlatformHelperTypeName.stringValue = selectedIndex <= 0 ? null : m_PlatformHelperTypeNames[selectedIndex];
            }

            if (m_PlatformHelperTypeNameIndex <= 0)
            {
                EditorGUILayout.PropertyField(m_CustomPlatformHelper);
                if (m_CustomPlatformHelper.objectReferenceValue == null)
                {
                    EditorGUILayout.HelpBox("You must set Custom Platform Helper.", MessageType.Error);
                }
            }
        }

        /// <summary>
        /// 绘制当前 Platform Helper 上的可序列化配置（如抖音体力补满广告位 Id）。
        /// 类型名模式下会在同物体上挂载对应服务组件，以便配置能持久化到场景。
        /// </summary>
        private void DrawSelectedHelperSettings(MainGame.PlatformComponent platformComponent)
        {
            MainGame.PlatformServiceBase helper = ResolveHelperForInspector(platformComponent);
            if (helper == null)
            {
                return;
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Platform Helper Settings", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Helper", helper.GetType().Name);

            SerializedObject helperSerializedObject = new SerializedObject(helper);
            helperSerializedObject.UpdateIfRequiredOrScript();

            SerializedProperty iterator = helperSerializedObject.GetIterator();
            bool enterChildren = true;
            bool hasVisibleProperty = false;
            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = false;
                if (iterator.propertyPath == "m_Script")
                {
                    continue;
                }

                hasVisibleProperty = true;
                EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode);
                {
                    EditorGUILayout.PropertyField(iterator, true);
                }
                EditorGUI.EndDisabledGroup();
            }

            if (!hasVisibleProperty)
            {
                EditorGUILayout.HelpBox("Selected platform helper has no configurable fields.", MessageType.Info);
            }

            helperSerializedObject.ApplyModifiedProperties();
        }

        private MainGame.PlatformServiceBase ResolveHelperForInspector(MainGame.PlatformComponent platformComponent)
        {
            if (platformComponent == null)
            {
                return null;
            }

            if (m_PlatformHelperTypeNameIndex <= 0)
            {
                return m_CustomPlatformHelper.objectReferenceValue as MainGame.PlatformServiceBase;
            }

            string typeName = m_PlatformHelperTypeName.stringValue;
            Type helperType = FindRuntimeType(typeName);
            if (helperType == null || !typeof(MainGame.PlatformServiceBase).IsAssignableFrom(helperType))
            {
                return null;
            }

            MainGame.PlatformServiceBase existing = platformComponent.GetComponent(helperType) as MainGame.PlatformServiceBase;
            if (existing != null)
            {
                return existing;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return platformComponent.GetComponentInChildren(helperType, true) as MainGame.PlatformServiceBase;
            }

            return Undo.AddComponent(platformComponent.gameObject, helperType) as MainGame.PlatformServiceBase;
        }

        private static Type FindRuntimeType(string typeName)
        {
            if (string.IsNullOrEmpty(typeName))
            {
                return null;
            }

            string[] assemblyNames =
            {
                "Assembly-CSharp",
                "UnityGameFramework.Runtime"
            };

            foreach (string assemblyName in assemblyNames)
            {
                Assembly assembly = null;
                try
                {
                    assembly = Assembly.Load(assemblyName);
                }
                catch
                {
                    continue;
                }

                if (assembly == null)
                {
                    continue;
                }

                Type type = assembly.GetType(typeName);
                if (type != null)
                {
                    return type;
                }
            }

            return Type.GetType(typeName);
        }

        private void RefreshTypeNames()
        {
            List<string> typeNameList = new List<string>
            {
                CustomOptionName
            };

            typeNameList.AddRange(GetRuntimeTypeNames(typeof(MainGame.PlatformServiceBase)));
            m_PlatformHelperTypeNames = typeNameList.ToArray();

            m_PlatformHelperTypeNameIndex = 0;
            if (!string.IsNullOrEmpty(m_PlatformHelperTypeName.stringValue))
            {
                m_PlatformHelperTypeNameIndex = typeNameList.IndexOf(m_PlatformHelperTypeName.stringValue);
                if (m_PlatformHelperTypeNameIndex <= 0)
                {
                    m_PlatformHelperTypeNameIndex = 0;
                    m_PlatformHelperTypeName.stringValue = null;
                }
            }

            serializedObject.ApplyModifiedProperties();
        }

        private static string[] GetRuntimeTypeNames(Type typeBase)
        {
            List<string> typeNames = new List<string>();
            string[] assemblyNames =
            {
                "UnityGameFramework.Runtime",
                "Assembly-CSharp"
            };

            foreach (string assemblyName in assemblyNames)
            {
                Assembly assembly = null;
                try
                {
                    assembly = Assembly.Load(assemblyName);
                }
                catch
                {
                    continue;
                }

                if (assembly == null)
                {
                    continue;
                }

                Type[] types = assembly.GetTypes();
                foreach (Type type in types)
                {
                    if (type.IsClass && !type.IsAbstract && typeBase.IsAssignableFrom(type))
                    {
                        typeNames.Add(type.FullName);
                    }
                }
            }

            typeNames.Sort();
            return typeNames.ToArray();
        }
    }
}
