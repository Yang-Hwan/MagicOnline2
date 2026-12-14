# 매직쿠션 구글·네이버 로그인

## 서비스 등록

시스템 브라우저에서 인증한 뒤 게임으로 돌아오면 자동으로 완료하는 웹 로그인 방식이다. 사용자에게 인증번호를 보여주거나 입력받지 않는다. Android APK에는 제공자 비밀키를 넣지 않는다. 아래는 현재 Railway 도메인 기준이다. 도메인을 바꾸면 서버와 두 개발자 콘솔의 주소를 함께 변경한다.

| 항목 | 값 |
| --- | --- |
| 서비스 URL 및 Social__Origin | https://gameapi-production-f56e5269.up.railway.app |
| Google 승인된 리디렉션 URI | https://gameapi-production-f56e5269.up.railway.app/api/social/google/callback |
| 네이버 로그인 Callback URL | https://gameapi-production-f56e5269.up.railway.app/api/social/naver/callback |

1. [Google Cloud](https://console.cloud.google.com/auth/clients)에서 프로젝트의 앱 이름, 지원 이메일과 대상을 설정하고 테스트 사용자를 등록한다. 웹 애플리케이션용 OAuth 클라이언트를 만들고 표의 Google URI를 등록한다. 앱은 openid 범위로 sub만 사용한다.
2. [네이버 개발자 센터](https://developers.naver.com/apps/#/register)에서 네이버 로그인과 PC 웹 및 모바일 웹 환경에 서비스 URL과 네이버 콜백을 등록한다. 식별에는 회원 고유 ID만 필요하다. 검수 전 테스트 계정을 준비한다.
3. Railway GameApi의 Variables에서 Social__Origin과 발급받은 서비스의 아래 변수만 넣고 배포한다. 시크릿은 저장소, 앱, 채팅, 로그에 남기지 않는다.

| 서비스 | 클라이언트 ID | 비밀키 |
| --- | --- | --- |
| 구글 | Social__google__ClientId | Social__google__ClientSecret |
| 네이버 | Social__naver__ClientId | Social__naver__ClientSecret |

로컬 개발은 별도 앱과 ASP.NET User Secrets에 같은 키의 이중 밑줄을 콜론으로 바꿔 저장한다. 예를 들어 Social:Origin 값은 http://127.0.0.1:5080 이다. 브라우저에서 접근 가능한 주소를 각 제공자에 등록해야 한다. 휴대폰에서 PC의 루프백 주소는 사용할 수 없다. 운영 계정과 로컬 DB는 별개다.

## 확인

* GET /api/social/providers 에서 설정된 서비스만 true인지 확인한다. 이 값은 키 등록 여부이며 제공자의 유효성 검사 결과는 아니다.
* 기존 선수는 먼저 기존 계정에 로그인하고 설정 → 네이버/Google 연동 또는 내 계정 → 구글/네이버 연동을 선택한다. 브라우저에서 인증하면 게임에 결과가 전달되고 자동으로 완료된다. 자동 복귀가 차단되면 브라우저의 ‘게임으로 돌아가기’를 누른다. 계정 전환 전에 스테이지를 동기화한다.
* 다른 기기에서 같은 서비스로 로그인하고 회원번호와 전적, 재화, 장비, 훈련과 일반 기록을 확인한다. 미연동 계정으로 첫 소셜 로그인을 하면 별도 선수가 생성된다. 이메일로 자동 병합하지 않는다.
* 이전 게스트 키는 연동 이후 사용할 수 없다. 아이디와 비밀번호도 유지하려면 먼저 직접 아이디를 연동한 뒤 소셜 서비스를 추가한다.
* 인증 요청 전체의 유효기간은 시작 시점부터 5분이며, 결과는 한 번만 사용할 수 있다. 취소·기한 만료·인증 실패는 게임에서 다시 시작할 수 있다. 인증 도중 앱이 종료되거나 서버가 재시작되면 다시 시도한다. 인증 중간 상태만 프로세스 메모리에 보관하므로 단일 API 인스턴스를 사용한다. 다중 인스턴스로 확장하기 전에 원자적 일회성 읽기를 지원하는 공유 저장소로 이전한다.
* 운영 로그에서 인증 콜백 쿼리와 인증 요청 본문을 수집하지 않도록 설정한다.

## 앱 복귀와 요청 검증 (프로토콜 2)

* Android는 `app.railway.up.gameapi-production-f56e5269:/social/complete`로 복귀한다. 이 식별자는 현재 서비스 도메인을 역순으로 정한 앱 전용 스킴이다. `SocialAuthAndroidManifest`가 빌드된 Unity GameActivity의 MAIN/LAUNCHER를 유지하며 VIEW/BROWSABLE 필터와 singleTask를 추가한다. 수동 AndroidManifest 교체나 Google/네이버 콜백 URL 변경은 필요 없다. APK를 새로 빌드해야 한다.
* Unity 에디터와 데스크톱은 같은 PC의 `http://127.0.0.1:<임시 포트>/social/complete`에서 결과를 받는다. 수신기는 인증할 때만 열고, 완료·취소·타임아웃·화면 종료 시 닫는다. 브라우저와 게임은 같은 기기에서 실행해야 한다. 다른 호스트·경로·쿼리를 포함한 임의 복귀 주소는 서버가 거부한다. iOS/WebGL은 현재 이 자동 복귀 구현의 대상이 아니다.
* 앱은 요청별로 무작위 verifier와 state를 생성하고, 서버에는 verifier의 S256 해시만 보낸다. 브라우저에 전달하는 일회성 완료 코드는 앱 내부의 verifier 및 요청 티켓과 함께 서버에서 검증한다. 티켓·verifier·게임 토큰을 복귀 URL에 넣지 않는다. 브라우저의 OAuth state/쿠키와 Google PKCE 검증도 유지한다.
* 앱은 현재 대기 중인 요청의 state와 복귀 주소가 모두 일치할 때만 완료 코드를 받는다. 새로 실행된 앱이 오래된 링크만으로 로그인하지 않는다. 서버는 로그인/연동 용도와 연동 대상 선수도 확인하고, 검증 성공 시에만 결과를 원자적으로 소비한다. 잘못된 요청이 정상 요청을 먼저 소비하지 않는다.
* **새 자동 인증은 서버 배포와 새 앱 빌드가 모두 필요하다.** 새 앱은 `begin-auto` 요청에 `CodeChallenge`, `ReturnUrl`, `ClientState`를 보내고, `finish-auto` 요청에 `Verifier`를 보낸다. `Protocol: 2` 응답을 확인한 뒤 브라우저를 연다. 기존 `begin`/`finish` API와 인증번호 화면은 이전 설치 앱의 호환성을 위해 유지하며 자동 인증 결과와 혼용하지 않는다. `/api/social/providers`의 `Protocol` 값으로 서버의 자동 인증 지원을 확인한다.

검증: `dotnet run --project Server/SocialAuth.Tests`, `dotnet run --project Tools/SocialClientChecks`, Unity 메뉴 `Tools/Magic Online/Validate Automatic Social Authentication`. 서버 테스트는 Google/네이버 응답과 계정 저장소를 대체해 외부 계정이나 실제 DB를 사용하지 않는다. 출시 전 실제 Android 기기에서 두 제공자의 승인·거절·앱 복귀와 기존 선수 기록 유지를 확인한다.

