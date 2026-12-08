# READY → GO! → FINISH!

## 적용

- `Assets/Resources/Gameplay/match-ready.png`, `match-go.png`, `match-finish.png`: 승인 시안에 맞춘 투명 PNG. 은색 READY, 청록 GO!, 금색 FINISH!. 사각 배경 없음.
- `MatchPhaseMotion`: READY 1.2초 확대·왼쪽부터 드러남·축소 페이드, GO! 0.65초 왼쪽 진입·짧은 반동·오른쪽 퇴장, FINISH! 1.3초 중앙 찍기·한 번 반동·금색 조각·페이드. 카메라 흔들림과 Time.timeScale 변경 없음.
- `Assets/Resources/Audio/MatchReady.wav`, `MatchGo.wav`, `MatchFinish.wav`: 직접 합성한 상승음/시작음/저음 타격음. `Tools/generate_match_phase_audio.py`로 재생성. 게임 효과음 볼륨과 음소거 적용.
- Pavilion 멀티플레이: 양쪽의 초기 공 배치 종료 확인 후 호스트가 Photon 공통 시각으로 연출 예약. GO! 종료 후 경기 시간/턴 시간과 입력 해제.
- 별도 온라인 연습 런타임도 공통 시각 사용. 로컬 연습은 공 배치 종료 후 시작. 스테이지와 리플레이 진입은 시작 연출 제외.
- 마지막 득점/기술 연출 이후 FINISH!를 한 번 재생한 다음 결과 확인/승패 표시. 서버 응답이 도중 도착하면 최신 결과 표시. 재대전 시 상태 초기화.
- 시작 통신 변경 때문에 매칭 프로토콜에 `intro1` 추가. 양쪽 모두 업데이트한 클라이언트로 테스트해야 함.

## 이미지 제작

내장 image_gen 도구 사용. 참조: 승인된 `exec-0517b249-97af-424b-9684-a543db458003.png`의 3개 패널.

각 단어별 최종 프롬프트(WORD = READY / GO! / FINISH!):

> Create a single transparent PNG game UI title asset. Reference is the approved three-panel billiards game mockup. Extract/recreate ONLY the WORD title and its associated brush strokes from its corresponding panel, matching typography, colors, proportions and style closely. Exact text WORD. No other words, no table, no UI, no background, no panel. Isolated centered wide horizontal composition, generous transparent margins, sharp legible angular italic beveled sports lettering, navy shadow. READY silver white with slate blue dry brush, GO! ivory cyan with cyan/navy brush and speed streaks, FINISH! ivory gold with navy/gold brush and tiny gold shards; use ONLY the palette for the requested title. Actual alpha transparency. This is a production Unity overlay asset.

## 검증

- 런타임/에디터 C# 컴파일 완료. 로그: `Logs/match-phase-compile.txt`, `Logs/match-phase-editor-compile.txt`.
- PNG 3개 RGBA, 알파 범위 0–255 확인. WAV 3개 최대 진폭 0.72, 44.1kHz 모노 PCM.
- 프로토콜 검사: `dotnet run --project Tools/MatchPhaseChecks/MatchPhaseChecks.csproj`.
- Unity 메뉴: `Tools > Magic Online > Validate Match Phase Motion`. 자산, 입력 잠금/해제, 연출 중복 방지, 재대전 초기화, 공통 시작 시각 검사. 결과 로그: `Logs/match-phase-validation.txt`.
- 이 환경의 Unity 배치 실행은 WMI 초기화 `wmiOpened` 오류로 종료되어 실제 렌더링·청취·2인 플레이 검증은 미완료. `Logs/match-phase-unity.log` 참조.

## 에디터에서 확인할 항목

1. 업데이트한 두 클라이언트에서 대전 진입. 초기 공 배치 후 같은 READY → GO! 표시. GO! 종료 전 타격 불가, 시간 차감 없음.
2. 종료 득점 효과 → FINISH! → 결과 확인/승패 순서. 늦은 서버 응답으로 FINISH! 재생 반복이 없는지 확인.
3. 재대전, 연결 종료, 로컬 연습, 연습 리플레이 진입, 효과음 음소거 확인.
