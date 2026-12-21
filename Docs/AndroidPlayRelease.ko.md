# 매직쿠션 Android 배포

## 다른 기기에서 먼저 확인할 내용

**2026-12-21 기준, 매직쿠션 - 온라인 당구의 비공개 테스트 1차를 Google에 제출했고 검토 중이다.** 마지막으로 확인한 Play Console의 **게시 개요 → 검토 중인 변경사항**에 아래 출시가 표시됐다. 승인과 테스터 참여 시작은 아직 확인하지 않았다.

다른 PC에서는 `main`에서 `git pull --ff-only origin main`으로 동기화한 뒤 [Play Console](https://play.google.com/console/)에서 해당 앱의 **게시 개요**를 먼저 확인한다. 검토 중이면 같은 버전을 다시 제출할 필요가 없다.

| 항목 | 제출한 내용 |
|---|---|
| 앱 | 매직쿠션 - 온라인 당구 · `com.starloft.magiccushion` |
| 트랙과 출시명 | 비공개 테스트 - Alpha · 매직쿠션 비공개 테스트 1차 |
| 버전 | `2 (0.1.0)` · 내부 테스트에서 검증한 `MagicCushion-0.1.0-2.aab`를 라이브러리에서 선택 |
| 배포 범위 | 대한민국 · 비공개 테스트 트랙에서 전체 출시 시작 · 프로덕션 미출시 |
| 테스터 | ‘매직쿠션 비공개 테스터’ 이메일 목록에 19명 등록 · 의견 수신 이메일 설정 완료 |
| 게시 설정 | 관리형 게시 사용 중지 · 승인되면 비공개 테스트 트랙에 자동 게시 |

### 다음 작업

1. **심사 결과 확인** — 수정 요청이 있으면 게시 개요와 정책 상태에서 Google이 안내한 항목을 확인한다. 승인되면 **테스트 및 출시 → 테스트 → 비공개 테스트 → Alpha → 트랙 관리**에서 코드 2가 테스터에게 제공되는지 확인한다.
2. **참여 링크 전달** — 게시 후 **테스터 → 테스트 참여 방법**에서 참여 링크를 복사해 등록한 19명에게 개별 안내한다. 등록한 Google Play 계정으로 참여를 선택한 뒤 Play 스토어에서 설치하도록 안내한다. 같은 계정으로 내부 테스트에 참여 중이면 먼저 내부 테스트에서 탈퇴한다. 고정 링크 APK 설치만으로는 비공개 테스트에 참여할 수 없다.
3. **참여 현황 확인** — 이메일 목록에 등록한 19명과 실제 참여 인원은 다를 수 있다. 대시보드에서 실제 참여 인원과 연속 참여 일수를 확인한다. 신규 개인 계정 요건이 적용되면 신청 시점에 최소 12명이 직전 14일 동안 연속으로 참여 상태를 유지해야 한다. 심사 제출일로부터 14일을 계산하지 않는다.
4. **피드백 기록과 프로덕션 신청** — 로그인, 3구·4구 연습, 멀티 대전과 재대결, 경기장 입장, 리플레이 등을 테스트한다. 기기와 버전, 재현 방법, 의견과 반영 결과를 기록한다. 요건을 충족하면 대시보드에서 **프로덕션 액세스 신청**을 진행한다.

다음 작업자는 승인일, 링크 전달일, 참여 인원과 기간, 주요 피드백 및 조치 결과를 확인한 시점에 이 문서를 갱신한다. 테스터별 이메일, 참여 링크와 심사 계정 비밀번호는 공개 저장소에 기록하지 않는다.

[Google의 게시 시점 안내](https://support.google.com/googleplay/android-developer/answer/9859654?hl=ko) · [테스터 참여 방법](https://support.google.com/googleplay/android-developer/answer/9845334?hl=ko) · [개인 개발자 계정 테스트 요건](https://support.google.com/googleplay/android-developer/answer/14151465?hl=ko)

### 스토어 등록과 심사 준비 이력

- 스토어 이름을 ‘매직쿠션 - 3쿠션 당구’에서 **매직쿠션 - 온라인 당구**로 변경했다. 한국어 설명, 카테고리와 연락처, 그래픽 자료를 등록했다.
- 개인정보처리방침, 로그인 세부정보, 광고 없음, 콘텐츠 등급, 타겟층(16~17세 및 18세 이상), 데이터 보안, 정부 앱, 금융 기능, 건강, 판매자 상태를 설정했다. 데이터 보안에 [회원탈퇴 요청 URL](https://gameapi-production-f56e5269.up.railway.app/delete-account)을 입력했다.
- 코드 2의 최종 매니페스트에는 `AD_ID` 권한이 없으며 프로젝트에서 광고 ID를 요청하는 코드를 찾지 못했다. ‘불완전한 광고 ID 선언’ 차단 항목을 해소한 후 변경사항 16개를 검토 요청했다. 보상형 광고 SDK를 추가하면 [광고 ID 선언](https://support.google.com/googleplay/android-developer/answer/6048248?hl=ko), 광고 포함 여부와 데이터 보안 답변을 다시 검토한다.
- 코드 2의 가독화 파일과 네이티브 디버그 기호 누락 경고 2건은 제출을 차단하지 않았다. 다음 빌드에서는 오류 분석을 위해 해당 버전의 기호 파일과 난독화 적용 시 매핑 파일 보관 여부를 확인한다.

### 한국어 스토어 이미지

| 용도 | 저장소 파일 | 규격 |
|---|---|---|
| 앱 아이콘 | [아이콘](Design/GooglePlay-ko-KR/MagicCushion-icon-512x512.png) | 512 × 512 PNG |
| 그래픽 이미지 | [그래픽](Design/GooglePlay-ko-KR/MagicCushion-feature-1024x500.png) | 1024 × 500 PNG |
| 휴대전화 | [01-Phone](Design/GooglePlay-ko-KR/Screenshots/01-Phone) | 1920 × 1080 JPG 6장 |
| 7인치 태블릿 | [02-Tablet-7](Design/GooglePlay-ko-KR/Screenshots/02-Tablet-7) | 2304 × 1296 JPG 6장 |
| 10인치 태블릿 | [03-Tablet-10](Design/GooglePlay-ko-KR/Screenshots/03-Tablet-10) | 2560 × 1440 JPG 8장 |

재등록할 때는 기기별 폴더의 JPG를 번호순으로 올린다. `Preview-*.jpg`는 여러 장을 한눈에 보는 확인용이다. [업로드 순서와 대체 텍스트](Design/GooglePlay-ko-KR/Screenshots/Upload-ko.txt)에 화면별 설명이 있다. 스크린샷은 Unity에서 로컬 시연 데이터를 사용해 촬영했다.

## 이후 새 빌드가 필요할 때

1. `git pull --ff-only origin main` 후 이 문서를 읽고 Play Console의 내부 테스트 출시 목록과 App Bundle 탐색기에서 최신 버전 코드를 확인한다. 코드 2를 다시 사용할 때는 기존 번들을 선택한다. 바이너리를 바꿔야 한다면 사용한 최고 코드보다 큰 새 번호를 쓴다.
2. **빌드한 파일을 가져갈 수 있으면** 원래 PC의 `Builds/Android/GooglePlay/MagicCushion-0.1.0-2.aab`를 비공개로 옮긴다. 이미 서명된 파일이므로 업로드만 할 때는 Unity나 키 저장소가 필요 없다. Git pull에는 AAB와 서명 키가 포함되지 않는다.
3. **파일을 가져갈 수 없으면** 아래 키 보관 및 빌드 절차를 따른다. 원래 키와 비밀번호를 확보하기 전에는 새 키를 만들지 않는다.
4. Play Console → 매직쿠션 → 테스트 → 내부 테스트 → 새 버전 만들기에서 AAB를 올린다. 기존 초안이 있으면 이어서 편집한다. 패키지 `com.starloft.magiccushion`, 버전, 기존 테스터 목록을 확인하고 미리보기 후 내부 테스트에만 저장 및 출시한다.
5. 기존 내부 테스트 참여 계정으로 Play 스토어에서 업데이트한다. 기기의 설치 버전과 아래 항목을 검증한다. 완료 후 이 문서에 업로드 날짜, 사용한 코드와 테스트 결과를 갱신한다.

### 원본 AAB 확인

원본은 382,042,666바이트다. 프로젝트 루트의 PowerShell에서 복사본을 확인한다.

```powershell
Get-FileHash .\Builds\Android\GooglePlay\MagicCushion-0.1.0-2.aab -Algorithm SHA256
```

- 원본 파일 SHA-256은 `6EE016F8D1ECFA65ADD205A63EF92F83F53833659BCAA01DCC44581A95155E24`이다. 재빌드하면 파일 해시는 달라질 수 있다.
- 코드 1과 2의 업로드 인증서 SHA-256은 `89:09:C2:B5:F1:70:B2:0D:A0:E2:49:81:42:E9:D8:A8:FC:06:63:C6:C0:C4:BF:58:B3:B2:A0:B5:AF:B0:4A:45`이다. 재빌드 후 JDK의 `keytool -printcert -jarfile <AAB경로>`로 대조한다.
- 원본은 bundletool 검증과 서명 확인을 마쳤다. Unity 예상 다운로드 크기는 기본 모듈 40 MB, 설치 시 에셋 팩 포함 총 362~363 MB다.

### 코드 2 실기기 확인 목록

내부 테스트에서 기존 설치본을 코드 2로 업데이트한 뒤 아래 동작을 확인했다. 관련 서버 변경은 경기장 코인 상한 면제(`b97d777`)와 심사용 지급 상품의 진열 조건 적용(`0325a60`)이다. 코드 1에서는 심사용 계정이 일부 경기장에 들어갈 때 앱에서 차단될 수 있다.

- [x] 기존 계정 로그인으로 `google_review`에 접속해 메인 화면 진입을 확인했다.
- [x] 비진열 테스트 큐대가 목록에서 빠진 것을 확인했다. S급 큐대를 장착하고 연습 4구를 플레이했으며 캐릭터와 메시지 묶음도 확인했다.
- [x] 심사용 계정으로 캐롬카페와 브라보클럽을 포함한 당시 공개 경기장 8곳에 입장해 경기했다.
- [x] 일반 계정으로 전환해 경기장 보유 코인 상한이 다시 적용되는 것을 확인했다.
- [x] Play Console에 심사용 로그인 세부정보를 저장했다.

심사 전용 지급은 상점 표시 여부와 진열 기간을 따른다. S급도 심사 전용 지급에는 별도 사용 기한이 없다. 비진열 중에는 심사 전용 상품이 숨겨지고 재진열 시 성장 기록이 유지된다. 직접 구매와 가입 보상은 계속 보유한다.

심사용 계정과 `game_admin`은 최대 보유 코인 제한만 면제된다. 최소 보유액과 입장료는 적용된다. 두 계정 모두 관리자사이트 접근 권한은 없다.

[개인정보처리방침](https://gameapi-production-f56e5269.up.railway.app/privacy) · [회원탈퇴 요청](https://gameapi-production-f56e5269.up.railway.app/delete-account)

## 빌드 종류 선택

Unity에서 Android로 전환한 뒤 **Tools → Magic Online → Android**에서 빌드 종류를 선택한다.
설정 전환은 프로젝트 설정에도 반영된다. 고정 링크용 APK를 빌드한 뒤에는 Google Play AAB로 다시 전환한다.

| 항목 | Google Play AAB | Fixed Link APK |
|---|---|---|
| 패키지 | com.starloft.magiccushion | com.UnityTechnologies.com.unity.template.urpblank |
| 홈 화면 이름 | 매직쿠션 | MagicCushion |
| 서명 | 업로드 키 | 기존 개발 PC의 디버그 키 |
| 빌드 | 출시용, 설치 시 에셋 팩 포함 | 개발용 단일 APK |

Play 스토어 등록명은 **매직쿠션 - 온라인 당구**로 관리한다. Unity 공통 Product Name은 PC 저장 경로를 유지하기 위해 MagicCushion으로 두고 Android 빌드 때 launcher의 app_name을 설정한다.

## Google Play 빌드

1. Google Play AAB 메뉴를 선택해 로컬 업로드 키를 연결한다. Unity 재시작 후에는 비밀번호를 다시 불러오기 위해 메뉴를 다시 선택한다.
2. Unity 6000.5.7f1과 Android Build Support, SDK, NDK, OpenJDK를 사용한다. Android Player Settings에서 버전 0.1.0, 미사용 버전 코드(2 초과), 최소 API 26, 대상 API 36, ARM64, OpenGL ES 3를 확인한다. 빌드 메뉴는 버전 코드를 자동으로 올리지 않는다. 0.1.0은 고정 링크 버전 0.1.01.20.02와 동일한 Photon 매칭 그룹을 사용한다.
3. Build Profiles에서 Build App Bundle이 켜지고 Development Build가 꺼졌는지 확인한 후 Build를 누른다. 출력 위치는 Builds/Android/GooglePlay를 사용한다.
4. Play Console 내부 테스트에서 설치, 첫 실행 시 리소스 로딩, 구글·네이버 로그인 복귀, 멀티플레이, 유저 미션을 확인한다. 두 앱의 로그인 복귀 주소가 같으므로 기존 APK가 함께 설치된 경우도 점검한다.
5. 두 패키지의 로컬 저장 공간은 분리된다. 기존 게스트 계정은 앱 제거 전에 연동하고, 로컬 개별 리플레이와 임시저장 자료는 별도 보관한다.

## 키 보관

- 사용자 홈 아래 .android/StarLoft/MagicCushion-upload.keystore와 별칭 magiccushion-upload를 사용한다.
- 같은 폴더의 MagicCushion-upload.pem은 공개 인증서다. 비공개 키 파일은 Git, 메신저, Play Console에 올리지 않는다.
- MagicCushion-upload.dpapi는 생성한 Windows 사용자 계정용 암호화 파일이다. 다른 PC로 옮길 때는 키 저장소와 비밀번호를 각각 안전하게 백업한다.
- 새 PC에서는 동일한 키 저장소를 같은 사용자 상대 경로에 놓고, 별도 비밀 관리 도구에서 Unity 프로세스에 MAGICCUSHION_UPLOAD_PASSWORD를 전달한다. 키와 저장소 비밀번호는 동일하다.
- 사용자 계정이 바뀌거나 Windows를 재설치하기 전에 암호를 안전하게 보관한다. 임의로 새 키를 만들면 기존 업로드 인증서와 일치하지 않는다.
