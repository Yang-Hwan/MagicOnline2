# 매직쿠션 Android 배포

## 다른 기기에서 먼저 확인할 내용

**2026-12-21 Google Play 내부 테스트에 코드 2를 업로드했다.** 사용자가 기존 설치본 업데이트와 심사용 계정의 메인 화면 진입을 확인했다. 다음 작업은 아래 목록에 따라 심사용 보유 상품과 경기장 입장을 검증한 후 Play Console 로그인 세부정보를 저장하는 것이다. 등록명은 스토어 등록정보 단계에서 ‘매직쿠션 - 온라인 당구’로 변경한다.

### 다음 빌드와 업로드 시 참고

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

Railway에 경기장 코인 상한 면제 기능까지 배포한 기준 커밋은 `b97d777`이다. 코드 1에서는 심사용 계정이 일부 경기장에 들어갈 때 앱에서 차단될 수 있다.

- [x] 기존 계정 로그인으로 `google_review`에 접속해 메인 화면 진입을 확인했다.
- [ ] 선수정보를 다시 열어 상점 진열 중인 큐대, 캐릭터, 메시지 묶음의 장착과 사용을 확인한다. 심사 전용 지급은 상점 표시 여부와 진열 기간을 따른다. S급도 심사 전용 지급에는 별도 사용 기한이 없다. 비진열 중에는 심사 전용 상품이 숨겨지고 재진열 시 성장 기록이 유지된다. 직접 구매와 가입 보상은 계속 보유한다.
- [ ] 캐롬카페와 브라보클럽을 포함한 당시 공개 경기장 8곳의 입장 가능 여부를 확인한다. 심사용 계정과 `game_admin`은 최대 보유 코인 제한만 면제된다. 최소 보유액과 입장료는 적용된다. 두 계정 모두 관리자사이트 접근 권한은 없다.
- [ ] 일반 계정으로 전환해 상한 제한이 다시 적용되는지 확인한다. 심사용 계정의 전체 콘텐츠 접근을 실제로 확인한 뒤 Play Console 로그인 세부정보의 전체 액세스 체크 여부를 결정한다. 계정 비밀번호는 별도 보안 경로로 관리한다.
- [ ] 스토어 등록명과 데이터 보안의 계정 삭제 링크를 확인한다. [개인정보처리방침](https://gameapi-production-f56e5269.up.railway.app/privacy) · [회원탈퇴 요청](https://gameapi-production-f56e5269.up.railway.app/delete-account)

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
