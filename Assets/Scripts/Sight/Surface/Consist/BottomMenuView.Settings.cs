using Assets.Scripts.Often;
using Assets.Scripts.Exert.BackSys;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
        void Settings()
        {
            GameAudio.Play(SoundCue.Open,.4f);CloseModal();
            modal=Node("Modal",design,0,0,Width,Height);
            var shade=Box("Shade",modal,0,0,Width,Height,Color.black);
            var panel=Node("SettingsPanel",modal,306,173,1060,596);
            // Preserve the approved brushwork, icon shapes and border in one unstretched-ratio plate.
            Art("SettingsArtwork",panel,Resources.Load<Texture2D>("Menu/Settings/Panel"),0,0,1060,596);
            ModalBackdrop.Attach(shade,panel,CloseModal);
            shade.color=new Color(0,0,0,.72f);
            Text("Title",panel,"설정",180,39,200,72,48,Color.black,TextAlignmentOptions.MidlineLeft);
            if (!string.IsNullOrEmpty(GameApiClient.UserId))
            {
                string Label() => (GameApiClient.IsGuest ? "게스트 · " : "") +
                    (GameApiClient.AutoLoginEnabled ? "자동 로그인 켜짐" : "자동 로그인 꺼짐");
                Box("LoginSetting", panel, 635, 50, 350, 55, new Color(.03f,.05f,.11f,.94f));
                var label = Text("LoginState", panel, Label(), 635, 50, 350, 55, 25, Yellow);
                Hit("ToggleAutoLogin",panel,635,50,350,55,() => {
                    try { GameApiClient.SetAutoLogin(!GameApiClient.AutoLoginEnabled); label.text = Label(); }
                    catch (System.Exception) { label.text = "로그인 설정 저장 실패"; }
                });
            }
            AudioVolumeRow(panel,"배경음악","Music",155,GameAudio.MusicVolume);
            AudioVolumeRow(panel,"경기 효과음","Game",253,GameAudio.GameVolume);
            AudioVolumeRow(panel,"UI · 연출음","Ui",355,GameAudio.UiVolume);
            Text("SoundLabel",panel,"전체 소리",180,463,174,55,29,Color.white,TextAlignmentOptions.MidlineLeft);
            var switchRect=Node("SoundToggle",panel,365,472,98,42);
            var track=SettingsArt("Track",switchRect,0,0,98,42,SettingsGraphic.Shape.Capsule,Yellow);
            var knob=SettingsArt("Knob",switchRect,59,4,34,34,SettingsGraphic.Shape.Thumb,Color.white);
            var state=Text("SoundState",panel,"",481,463,90,55,28,Yellow,TextAlignmentOptions.MidlineLeft);
            var toggle=switchRect.gameObject.AddComponent<Button>();track.raycastTarget=true;toggle.targetGraphic=track;
            void RefreshSound() {
                bool on=!GameAudio.Muted;track.color=on?Yellow:new Color(.28f,.28f,.28f);
                knob.rectTransform.anchoredPosition=new Vector2(on?59:5,-4);
                state.text=on?"켜짐":"꺼짐";state.color=on?Yellow:new Color(.65f,.65f,.65f);
            }
            toggle.onClick.AddListener(()=>{GameAudio.SetMuted(!GameAudio.Muted);RefreshSound();});RefreshSound();
            Box("FooterDivider",panel,580,472,1,40,new Color(1,1,1,.4f));
            MusicChoiceControl.Build(Node("MusicChoice",panel,605,465,398,54),state.font);
        }
        SettingsGraphic SettingsArt(string name,Transform parent,float x,float y,float w,float h,SettingsGraphic.Shape shape,Color tint)
        {
            var graphic=Node(name,parent,x,y,w,h).gameObject.AddComponent<SettingsGraphic>();
            graphic.Kind=shape;graphic.color=tint;graphic.raycastTarget=false;return graphic;
        }
        void AudioVolumeRow(RectTransform parent,string title,string channel,float y,float value)
        {
            Text(channel+"Label",parent,title,180,y,220,64,32,Color.white,TextAlignmentOptions.MidlineLeft);
            var number=Text(channel+"Percent",parent,"",924,y,100,64,34,Yellow);
            var root=Node(channel+"Volume",parent,407,y,466,64);
            var hit=root.gameObject.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
            SettingsArt("Track",root,0,20,466,24,SettingsGraphic.Shape.Capsule,new Color(.27f,.27f,.27f));
            // Both handle and fill use the same zero-offset travel interval.
            var fillArea=Node("FillArea",root,0,20,466,24);
            var fill=SettingsArt("Fill",fillArea,0,0,0,24,SettingsGraphic.Shape.Capsule,Yellow);
            fill.rectTransform.anchorMin=Vector2.zero;fill.rectTransform.anchorMax=Vector2.one;
            fill.rectTransform.offsetMin=fill.rectTransform.offsetMax=Vector2.zero;
            var handleArea=Node("HandleArea",root,0,32,466,0);
            var handle=SettingsArt("Handle",handleArea,0,0,48,48,SettingsGraphic.Shape.Thumb,Color.white);
            handle.rectTransform.pivot=Vector2.one*.5f;
            handle.rectTransform.anchoredPosition=Vector2.zero;handle.raycastTarget=true;
            var slider=root.gameObject.AddComponent<Slider>();slider.direction=Slider.Direction.LeftToRight;
            slider.fillRect=fill.rectTransform;slider.handleRect=handle.rectTransform;slider.targetGraphic=handle;
            slider.SetValueWithoutNotify(value);number.text=Mathf.RoundToInt(value*100)+"%";
            slider.onValueChanged.AddListener(level=>{GameAudio.SetVolume(channel,level);number.text=Mathf.RoundToInt(level*100)+"%";});
            Box(channel+"Divider",parent,42,y+87,976,1.5f,new Color(1,1,1,.65f));
        }
    }
}
