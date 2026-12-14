using Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.TutorialInfo.Scripts.TableSet06.Sight.Surface
{
    public class BallPointSmall : MonoBehaviour
    {

        public GameObject pointBig;
        public RectTransform bigBallFrm;
        public GameObject blindBack;
        private RectTransform point;
        float cr;
        PhysicsMng physics;
        ShotCtrl shot;
        bool wasMoving;
        Button pointButton;
        bool CanEditAim()
        {
            if(!shot)shot=FindAnyObjectByType<ShotCtrl>();
            return shot && shot.CanEditCueAim;
        }

        public void ResetForTurn(ShotCtrl controller)
        {
            pointBig.GetComponent<BallPointBig>().ResetToCenter(controller);
            point.anchoredPosition = Vector2.zero;
            pointBig.GetComponent<Assets.Scripts.Often.CueAimPopup>()?.Refresh();
            pointBig.SetActive(false);
            if (blindBack) blindBack.SetActive(false);
            wasMoving = false;
        }

        private void LateUpdate()
        {
            bool allowed=CanEditAim();
            if(pointButton)pointButton.interactable=allowed;
            if (!physics) physics = FindAnyObjectByType<PhysicsMng>();
            if (!physics) return;
            if (physics.IsPracticeReplay) { wasMoving = false; return; }
            bool moving = physics.inMove;
            if (!shot) shot = FindAnyObjectByType<ShotCtrl>();
            if (wasMoving && !moving)
            {
                if (!shot) shot = FindAnyObjectByType<ShotCtrl>();
                pointBig.GetComponent<BallPointBig>().ResetToCenter(shot);
                point.anchoredPosition = Vector2.zero;
            }
            if (!moving && physics.IsComputerTurn && shot && shot.HasPreparedComputerStroke && !shot.IsShotAnimating)
                pointBig.GetComponent<BallPointBig>().ShowComputerPoint(shot.PreparedComputerContact, transform.localRotation);
            wasMoving = moving;
        }

        private void Awake()
        {
            CuePointGuide.InstallSmall((RectTransform)transform);
            pointButton=GetComponent<Button>();
            pointButton.onClick.AddListener(pointBigOpen_Click);
            bigBallFrm = pointBig.transform.Find("BallFrm").GetComponent<RectTransform>();
            point = transform.Find("Point").GetComponent<RectTransform>();
            float bc = bigBallFrm.sizeDelta.x;
            float tc = this.GetComponent<RectTransform>().sizeDelta.x;
            cr = tc / bc;

            //Debug.Log($"cr : {cr}, tc : {tc}, bc : {bc}");
        }

        private void Start()
        {
        }

        void pointBigOpen_Click()
        {
            if(!CanEditAim())return;
            blindBack.SetActive(true);
            pointBig.SetActive(true);
            pointBig.GetComponent<Assets.Scripts.Often.CueAimPopup>()?.ShowMode(false);
            pointBig.GetComponent<BallPointBig>().CueRotateState(transform.localRotation);
        }


        private void OnEnable()
        {
            wasMoving = false;
            ShotCtrl.OnCueRotateState += ShotController_OnCueRotateState;
            BallPointBig.OnCueSpinState += BallPointBig_OnCueSpinState;

        }

        private void OnDisable()
        {
            ShotCtrl.OnCueRotateState -= ShotController_OnCueRotateState;
            BallPointBig.OnCueSpinState -= BallPointBig_OnCueSpinState;
        }

        void ShotController_OnCueRotateState(Quaternion quaternion)
        {
            Quaternion qua = new Quaternion(quaternion.x, 0, -quaternion.y, quaternion.w);
            // Keep the UI facing its canvas, including a rotated gameplay camera.
            transform.localRotation = qua;
        }

        void BallPointBig_OnCueSpinState(Vector2 spin)
        {
            Vector3 point_small = new Vector2(spin.x * cr, spin.y * cr);
            point.anchoredPosition = point_small;
        }
    }

}
