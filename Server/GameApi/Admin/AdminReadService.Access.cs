namespace MagicOnline.GameApi.Admin;

public sealed record MemberAccess(string Signup, AdminTable Links, AdminTable Changes, AdminTable Latest,
    AdminTable Devices, AdminTable History)
{
    public string[] Enabled => Links.Rows.Where(r=>r[1]=="연동됨" || r[1]=="사용 중").Select(r=>r[0]).ToArray();
    public static string Ratio(string width,string height)
    {
        if (!int.TryParse(width,out var w) || !int.TryParse(height,out var h) || w<=0 || h<=0) return "—";
        int a=w,b=h;
        while (b>0) (a,b)=(b,a%b);
        return $"{w} × {h} ({w/a}:{h/a})";
    }
}

public sealed partial class AdminReadService
{
    const string Visits = """
        WITH visits AS (
          SELECT a.*,a.device->>'Model' AS model,a.device->>'Platform' AS platform,
            CASE WHEN automatic THEN '자동 로그인' ELSE CASE method
              WHEN 'password' THEN '직접 입력' WHEN 'guest' THEN '게스트' WHEN 'google' THEN 'Google'
              WHEN 'naver' THEN '네이버' WHEN 'apple' THEN 'Apple' ELSE '미확인' END END AS label,
            CASE WHEN a.device IS NULL THEN '기기 미확인'
              WHEN NOT u.disabled AND NOT s.revoked AND s.refresh_expires>now()
                AND a.last_seen>=now()-interval '150 seconds'
                AND NOT EXISTS (SELECT 1 FROM member_access newer WHERE newer.session_id=a.session_id AND newer.id>a.id)
              THEN '접속 중' ELSE '비접속' END AS status
          FROM member_access a JOIN users u ON u.id=a.user_id
          LEFT JOIN auth_sessions s ON s.id=a.session_id
          WHERE a.user_id=$1
        )

        """;

    public async Task<MemberAccess> Access(Guid user,string tab,int page)
    {
        var args=new object[]{user};
        var signup=await Table(["방식","가입일"],"""
            SELECT CASE signup_method WHEN 'guest' THEN '게스트' WHEN 'google' THEN 'Google'
                WHEN 'naver' THEN '네이버' WHEN 'apple' THEN 'Apple' ELSE '직접 입력' END, created_at
            FROM users WHERE id=$1
            """,args);
        var links=await Table(["로그인 방식","상태","아이디","가입·연동 일시 (KST)"],"""
            SELECT p.label,
              CASE WHEN p.kind='guest' THEN CASE WHEN u.signup_method<>'guest' THEN '미사용'
                       WHEN u.login_id LIKE 'guest:%' THEN '사용 중' ELSE '사용 종료' END
                   WHEN p.kind='password' AND u.password_hash<>'' THEN '연동됨'
                   WHEN i.linked_at IS NOT NULL THEN '연동됨' ELSE '미연동' END,
              CASE WHEN p.kind='password' AND u.password_hash<>'' THEN u.login_id END,
              CASE WHEN p.kind='password' AND u.password_hash<>'' THEN COALESCE(u.password_linked_at,u.created_at)
                   ELSE i.linked_at END
            FROM users u CROSS JOIN (VALUES (1,'guest','게스트'),(2,'password','직접 입력'),
              (3,'google','Google'),(4,'naver','네이버'),(5,'apple','Apple')) AS p(ord,kind,label)
            LEFT JOIN account_identities i ON i.user_id=u.id AND i.provider=p.kind
            WHERE u.id=$1 ORDER BY p.ord
            """,args);
        var changes=new AdminTable(["일시 (KST)","변경 내용"],new());
        var latest=new AdminTable([],new());
        var devices=new AdminTable([],new());
        var history=new AdminTable([],new());
        if (tab=="links")
        {
            foreach (var row in links.Rows.Where(r=>r[1]=="연동됨" && r[0]!=signup.Rows[0][0]))
                changes.Rows.Add([row[3],row[0]+" 연동"]);
            changes.Rows.Sort((a,b)=>string.CompareOrdinal(b[0],a[0]));
            changes.Rows.Add([signup.Rows[0][1],signup.Rows[0][0]+" 가입"]);
        }
        if (tab=="profile")
            latest=await Table(["최근 로그인","최근 기기","플랫폼","앱 버전","최근 접속 (KST)","접속 상태"], Visits+"""
                SELECT (SELECT label FROM visits ORDER BY id DESC LIMIT 1),model,platform,device->>'Version',last_seen,
                  CASE WHEN EXISTS(SELECT FROM visits WHERE status='접속 중') THEN '접속 중' ELSE status END
                FROM visits ORDER BY last_seen DESC,id DESC LIMIT 1
                """,args);
        if (tab=="access")
        {
            devices=await Table([],Visits+"""
                SELECT status,platform,device->>'Manufacturer',model,device->>'OS',device->>'Version',
                  device->>'Build',device->>'Width',device->>'Height',device->>'Memory',device->>'GPU',
                  device->>'Graphics',first_seen,last_seen,logins
                FROM (SELECT *,min(started_at) OVER (PARTITION BY device_key) first_seen,
                       count(*) OVER (PARTITION BY device_key) logins,
                       row_number() OVER (PARTITION BY device_key ORDER BY last_seen DESC,id DESC) rn
                      FROM visits WHERE device_key IS NOT NULL) d
                WHERE rn=1 ORDER BY last_seen DESC,id DESC
                """,args);
            history=await Table(["로그인 (KST)","방식","기기","플랫폼","앱 버전","마지막 확인 (KST)","확인된 시간","상태"],Visits+"""
                SELECT started_at,label,model,platform,device->>'Version',last_seen,
                  CASE WHEN device IS NULL THEN NULL WHEN last_seen-started_at<interval '1 minute' THEN '1분 미만'
                       ELSE floor(extract(epoch FROM (last_seen-started_at))/60)::text||'분' END,status
                FROM visits ORDER BY id DESC LIMIT 31 OFFSET $2
                """,[user,(Page(page)-1)*Size],page,true);
        }
        return new(signup.Rows[0][0],links,changes,latest,devices,history);
    }
}
