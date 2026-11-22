using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public class LogForm : UGuiForm
    {
        public TMP_Text m_Text;
        public float m_ExistTime = 1f;

        protected override void OnOpen(object userData)
        {
            base.OnOpen(userData);
            var logData = userData as LogFormData;
            if (logData != null)
            {
                if (string.IsNullOrEmpty(logData.log))
                {
                    Close();
                    return;
                }

                m_Text.text = logData.log;
                m_ExistTime = logData.existTime;
            }
            else
            {
                Log.Error("LogData is null");
                Close();
                return;
            }

            Log.Info("LogForm Open" + m_ExistTime);

            StartCoroutine(CloseLog());
        }

        private IEnumerator CloseLog()
        {
            Log.Info("LogForm Wait" + m_ExistTime);
            yield return new WaitForSeconds(m_ExistTime);
            Log.Info("LogForm Close");
            Close();
        }
    }

    public class LogFormData
    {
        public LogFormData(string _log, float time = 1f)
        {
            log = _log;
            existTime = time;
        }

        public string log;
        public float existTime = 1f;
    }
}
