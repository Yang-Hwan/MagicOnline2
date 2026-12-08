using System;
using UnityEngine;
using TMPro;
using Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital;
using Assets.TutorialInfo.Scripts.TableSet06.Excert.Match;
using Cysharp.Threading.Tasks;

namespace Assets.TutorialInfo.Scripts.TableSet06.Sight.Surface
{
    public class WordBalloonCtrl : MonoBehaviour
    {

        [SerializeField] TextMeshProUGUI msgBox;
        [SerializeField] RectTransform rect;
        [SerializeField] PhysicsMng physicsManager;
        BallC subscribedBall;
        int messageVersion;
        private void Awake()
        {
            rect = GetComponent<RectTransform>();
            msgBox = transform.Find("TxtMsg").GetComponent<TextMeshProUGUI>();
            physicsManager = FindObjectOfType<PhysicsMng>();

            //rect.anchoredPosition = new Vector2(500f, 300f);
            //rect.sizeDelta = new Vector2(200f, 80f);
        }

        public void MsgOpen(int id, string msg)
        {
            MsgClose();
            if (!physicsManager || physicsManager.ballcs == null || id < 0 || id >= physicsManager.ballcs.Length || !physicsManager.ballcs[id]) return;
            subscribedBall = physicsManager.ballcs[id];
            subscribedBall.OnCueBallMoveScreen += BallC_OnCueBallMoveScreen;
            MsgReceipt(msg ?? "");
            WaitMsg(messageVersion).Forget();
        }

        async UniTaskVoid WaitMsg(int version)
        {

            bool canceled = await UniTask.Delay(3000, cancellationToken: this.GetCancellationTokenOnDestroy()).SuppressCancellationThrow();
            if (!canceled && this && version == messageVersion) MsgClose();
        }

        public void MsgClose()
        {
            messageVersion++;
            if (msgBox) msgBox.text = "";
            // Detach from the actual subscribed ball, even after the table rebuilds its ball array.
            if (subscribedBall) subscribedBall.OnCueBallMoveScreen -= BallC_OnCueBallMoveScreen;
            subscribedBall = null;
            if (rect) rect.anchoredPosition = new Vector2(-500f, 0f);
        }

        void OnDisable() => MsgClose();
        void OnDestroy() => MsgClose();

        void BallC_OnCueBallMoveScreen(Vector3 pos)
        {
            rect.anchoredPosition = pos + new Vector3(60f, 20f, 0);
        }

        public void MsgReceipt(string msg)
        {
            if (msg.Length < 3)
            {
                rect.sizeDelta = new Vector2(110f, 80f);
            }
            else if (msg.Length < 5)
            {
                rect.sizeDelta = new Vector2(155f, 80f);
            }
            else if (msg.Length < 8)
            {
                rect.sizeDelta = new Vector2(220f, 80f);
            }
            else if (msg.Length < 14)
            {
                rect.sizeDelta = new Vector2(300f, 80f);
            }
            msgBox.text = msg;
        }



    }
}
