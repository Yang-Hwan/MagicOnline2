# 매직쿠션 코드 4 원래 PC에서 재빌드하기

**2026년 12월 24일 한국 시간 기준 · 비공개 테스트 Alpha 3차 준비 중**

코드 4는 아직 Play Console에 업로드하거나 검토를 요청하지 않았다. 기존 업로드 키를 만든 PC에서 같은 Windows 계정으로 로그인하고, 최신 소스에서 서명된 AAB를 다시 빌드한다. 다른 PC에서 시도한 미서명 빌드는 사용하지 않는다.

| 확인한 항목 | 상태 |
|---|---|
| 앱 | 매직쿠션 - 온라인 당구 · `com.starloft.magiccushion` |
| Play Console | 기존 Alpha 2차 코드 3이 선택한 테스터에게 제공 중. 내부 테스트는 코드 2. 확인 당시 게시 대기 변경사항 없음 |
| 배포 범위 | 기존 비공개 테스트 Alpha · 대한민국 · 기존 테스터 목록 유지. 프로덕션 출시와 필수 업데이트 전환은 이번 작업 범위 밖 |
| 게임 및 서버 소스 | `1a19b12`에 유저 미션, 재대결, 화면 비율과 스테이지 개선 포함. 실행 시 업데이트 안내는 `b95271a`에 포함 |
| 서버 | Railway GameApi에서 `1a19b12` 배포 성공과 DB 연결을 확인했다. 미션 API 검사 91건과 관리자 동작 7건은 로컬에서 통과했다. 실제 로그인한 기기의 기존 공개 시리즈 미리보기는 확인이 남았다. |

## 1. 동기화와 중복 제출 확인

1. 원래 PC의 프로젝트 루트에서 아래 명령을 실행한다. 커밋하지 않은 변경이 있으면 먼저 내용을 확인하고 보존한다.
2. [Play Console](https://play.google.com/console/)에서 앱의 패키지명, **게시 개요**, **비공개 테스트 → Alpha → 출시**, **App Bundle 탐색기**를 확인한다. 기록 이후 새 제출이 있었을 수 있다.
3. 가장 높은 사용 코드가 3이면 코드 4로 진행한다. 4가 이미 있으면 해당 번들과 초안·검토·게시 상태를 확인한다. 같은 코드로 다른 파일을 올리거나 새 번호로 임의 변경하지 않는다.

```powershell
git status --short --branch
git pull --ff-only origin main
git log -1 --oneline
```

## 2. 원래 PC에서 서명 빌드

1. Unity 6000.5.7f1에서 이 프로젝트를 열고 Android로 전환한다. 이미 열려 있으면 기존 에디터를 사용한다. 빌드할 때는 플레이 모드를 종료한다.
2. 기존 계정의 `%USERPROFILE%\.android\StarLoft`에서 `MagicCushion-upload.keystore`와 `MagicCushion-upload.dpapi`가 있는지 확인한다. 암호 파일은 생성한 Windows 계정에 연결되어 다른 PC에서는 열리지 않았다. 새 키를 만들지 않는다. 키, 암호 파일, 비밀번호는 저장소와 채팅에 올리지 않는다.
3. **Tools → Magic Online → Android → Google Play AAB**를 선택해 기존 키를 다시 연결한다. 별칭은 `magiccushion-upload`다. 메뉴는 코드 번호를 자동으로 올리지 않는다.
4. **Player Settings**에서 버전 `0.1.0`, Bundle Version Code `4`, 최소 API 26, 대상 API 36, ARM64, OpenGL ES 3를 확인한다. 앱 ID는 위 표와 같아야 한다. **Build Profiles**에서 Build App Bundle과 설치 시 에셋 팩을 사용하고 Development Build를 끈다.
5. **Build**를 눌러 `Builds/Android/GooglePlay/MagicCushion-0.1.0-4.aab`로 저장한다. AAB와 로컬 서명 파일은 Git으로 동기화되지 않는다.

## 3. 업로드 전 검증

프로젝트 루트에서 실행한다. Unity 설치 경로가 다르면 첫 줄을 바꾼다. 각 명령이 성공하고, 매니페스트의 패키지명·버전·코드와 서명 인증서가 일치해야 한다.

```powershell
$android = "$env:ProgramFiles\Unity\Hub\Editor\6000.5.7f1\Editor\Data\PlaybackEngines\AndroidPlayer"
$jdk = Join-Path $android 'OpenJDK\bin'
$tool = Join-Path $android 'Tools\bundletool-all-1.17.2.jar'
$aab = (Resolve-Path '.\Builds\Android\GooglePlay\MagicCushion-0.1.0-4.aab').Path
& "$jdk\java.exe" -jar $tool validate "--bundle=$aab"
& "$jdk\java.exe" -jar $tool dump manifest "--bundle=$aab" --module=base | Select-String '<manifest |<uses-sdk'
& "$jdk\jarsigner.exe" -verify $aab
& "$jdk\keytool.exe" -printcert -jarfile $aab
Get-FileHash -Algorithm SHA256 -LiteralPath $aab
```

기존 코드 1~3의 **업로드 인증서 SHA-256**은 아래 값이다. 새 AAB 파일 자체의 SHA-256은 별도로 기록한다.

```text
89:09:C2:B5:F1:70:B2:0D:A0:E2:49:81:42:E9:D8:A8:FC:06:63:C6:C0:C4:BF:58:B3:B2:A0:B5:AF:B0:4A:45
```

## 4. 기존 비공개 테스트 Alpha에 제출

- **테스트 및 출시 → 비공개 테스트 → Alpha → 출시**에서 기존 초안을 먼저 확인한다. 새 버전이 필요하면 검증한 AAB를 한 번만 업로드한다. 내부 테스트에 이미 같은 번들이 있으면 **라이브러리에서 추가**를 사용한다.
- 출시명 제안은 **매직쿠션 비공개 테스트 3차 (코드 4)**이다. 아래 문구를 한국어 출시 노트로 사용한다. 입력창에 언어 태그가 있으면 내용만 넣는다.

```text
<ko-KR>
- 유저 미션에서 당구대 미리보기를 보며 공개 시리즈와 리플레이를 선택할 수 있습니다.
- 시리즈 추천, 도전 기록, 제작자 보상과 신고·차단 기능을 추가했습니다.
- 재대결을 시작할 때 화면 밝기와 게이지가 초기화되도록 수정했습니다.
- 4구 미션의 상대 수구 접촉 판정을 수정하고 스테이지 효과음을 개선했습니다.
- 다양한 화면 비율에 맞춰 여백을 정리하고 게임 실행 시 업데이트 안내를 추가했습니다.
</ko-KR>
```

- **미리보기 및 확인**에서 Alpha와 코드 4를 확인한다. 오류를 해결하고 경고를 검토한 뒤 저장한다. **게시 개요**에서 다른 변경이 섞이지 않았는지 확인한 후 Google 검토를 요청한다.
- **검토 중**과 **선택한 테스터에게 제공됩니다**를 구분한다. 관리형 게시가 꺼진 상태에서 승인 후 실제 제공 여부는 Alpha 출시 요약에서 확인한다. 제출일, 게시일, 실제 코드와 검증 결과를 [Android 배포 기록](AndroidPlayRelease.ko.md)에 남긴다.

## 5. 게시 후 확인

- 코드 3에는 실행 시 업데이트 안내가 없다. 기존 테스터는 참여한 계정으로 Play 스토어에서 업데이트한 뒤 게임의 빌드 번호가 4인지 확인한다. 앱 삭제 없이 진행한다.
- 로그인 유지, 공개 시리즈 첫 미션의 공 배치·경로, 리플레이 카드, 비공개 저장과 다시 열기를 확인한다. 4구는 조건 충족 후 공이 멈추기 전 상대 수구에 닿아도 실패해야 한다.
- 휴대전화와 태블릿에서 16:9 화면 밖의 검은 여백, 스테이지 효과음, 멀티 재대결 직후 화면 밝기와 게이지 초기화를 확인한다.
- 검토 중에는 서버 업데이트 설정을 올리지 않는다. 코드 4가 대상자에게 제공된 뒤에만 **운영 관리 → Android 업데이트**에서 최신 코드를 검토한다. 최소 지원 코드는 유지한다. [업데이트 안내 동작](AndroidPlayRelease.ko.md#게임-실행-시-업데이트-안내)을 참고한다.
