# 매직쿠션 구글·네이버 로그인

## 서비스 등록

시스템 브라우저가 GameApi로 돌아오는 웹 로그인 방식이다. Android APK에는 제공자 비밀키를 넣지 않는다. 아래는 현재 Railway 도메인 기준이다. 도메인을 바꾸면 서버와 두 개발자 콘솔의 주소를 함께 변경한다.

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
* 기존 선수는 먼저 기존 계정에 로그인하고 설정 → 계정 연동 또는 내 계정 → 구글/네이버 연동을 선택한다. 브라우저에서 인증하고 게임에 8자리 번호를 입력한다. 계정 전환 전에 스테이지를 동기화한다.
* 다른 기기에서 같은 서비스로 로그인하고 회원번호와 전적, 재화, 장비, 훈련과 일반 기록을 확인한다. 미연동 계정으로 첫 소셜 로그인을 하면 별도 선수가 생성된다. 이메일로 자동 병합하지 않는다.
* 이전 게스트 키는 연동 이후 사용할 수 없다. 아이디와 비밀번호도 유지하려면 먼저 직접 아이디를 연동한 뒤 소셜 서비스를 추가한다.
* 번호는 5분 동안 한 번만 사용할 수 있다. 인증 도중 앱이 종료되거나 서버가 재시작되면 다시 시도한다. 인증 중간 상태만 프로세스 메모리에 보관하므로 단일 API 인스턴스를 사용한다. 다중 인스턴스로 확장하기 전에 원자적 일회성 읽기를 지원하는 공유 저장소로 이전한다.
* 운영 로그에서 인증 콜백 쿼리와 인증 요청 본문을 수집하지 않도록 설정한다.

