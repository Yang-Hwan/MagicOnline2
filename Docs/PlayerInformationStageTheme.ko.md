# 선수정보 스테이지 스타일 (2026-12-12)

- 선수정보/전적/사물함과 닉네임·아바타·큐대 상세 팝업에 남색, 청록, 은색 사선 테두리와 노란 버튼 적용.
- 스테이지 목록 배경을 공유하고 패널과 버튼은 이미지의 모서리를 유지하는 9-slice로 표시.
- 반투명 소스 패널 아래 불투명 남색 배경을 배치. 팝업 바깥 암전 85%, 바깥 클릭 닫기 유지.
- 큐대 상세는 현재 통합 능력치 4개(파워, 조준, 스핀, 시간), 서버 인덱스 0/4/2/3 유지. 밀기를 별도로 표시하지 않음.
- 큐대 상세의 진열 영역 1120x178 및 PlayerPageArt의 원본 비율 맞춤 유지. 성장/장착/닉네임 API 변경 없음.
- 검증: PlayerStageThemeValidation, Logs/PlayerPage/theme.request. 실제 회원 저장 없이 프리뷰 씬과 UI 레이캐스트로 검증. 1672x941, 2340x1080, 1024x768 렌더링.

## 이미지 제작
Built-in image_gen 사용. 승인 시안을 참조하여 빈 패널과 빈 버튼을 생성.
- Assets/Resources/Menu/PlayerInfo/StagePanel.png
- Assets/Resources/Menu/PlayerInfo/StageButtons.png

Panel prompt: Extract/design production game UI asset matching reference EXACT silver/cyan chamfered metal panels. One single EMPTY rectangular landscape panel with chamfered clipped corners, 3:2 aspect ratio. Fill whole canvas edge to edge with panel, only small transparent outside corners. Silver metallic outer bevel with cyan narrow illumination, dark navy finely brushed textile center, subtle tiny blue halftone speckles near upper right and lower left corners. No text, no icons, no header bars, no character, no controls, no shadows outside panel. Relatively thin metal border, all four corners matching, straight uniform edges suitable Unity nine slice, center must be quiet uniform dark navy. This is reusable background texture for all player information cards/popups. Truly transparent outside chamfered frame.

Buttons prompt: Production UI sprite atlas TWO empty game buttons, no text at all. 1536x1024 canvas. Upper button bounding box x64 y128 width1408 height280. Lower button x64 y616 width1408 height280. Top bright yellow glossy chamfered octagonal button with metallic silver white edge and thin orange underside bevel, tiny black halftone dots at right edge, like selected yellow buttons in reference. Bottom inactive dark navy brushed metal button with silver outline and thin cyan upper edge, same identical shape. Both empty, NO words NO icons. Rest canvas fully transparent. Straight edges and equal diagonally chamfered corners suitable nine-slice preserving end caps; narrow top glint, restrained shading. No outside cast shadows. For actual Unity UI.
