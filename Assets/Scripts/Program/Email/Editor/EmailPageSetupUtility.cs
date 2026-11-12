using UnityEditor;
using UnityEngine;

public static class EmailPageSetupUtility
{
    private const string EmailPagePrefabPath = "Assets/Prefabs/Page/EmailPage.prefab";
    private const string ProgramBrowserPrefabPath = "Assets/Prefabs/Program/ProgramBrowser.prefab";
    private const string ProgramBrowserDarkPrefabPath = "Assets/Prefabs/Program/ProgramBrowserDark.prefab";
    private const string SiteFolderPath = "Assets/Data/Browser/Site";
    private const string EmailDataFolderPath = "Assets/Data/Browser/Email";
    private const string ZMailSitePath = SiteFolderPath + "/ZMail.asset";
    private const string ZMailDatabasePath = EmailDataFolderPath + "/ZMailDatabase.asset";

    private static readonly EmailSeed[] Seeds =
    {
        new EmailSeed("ZMail_Inbox_DogRequest", "zmail.inbox.dog-request", EmailMailboxKind.Inbox, "정민서", "inchomi@zmail.com", "오전 산책로에서 잃어버린 강아지 사진 첨부드립니다", "2010-05-18 11:42", "218KB", true,
            "김도윤 탐정님 맞으시죠? 관리실 박 씨에게 번호를 받았습니다.\n\n오늘 오전 7시 40분쯤 강서구청 뒤 산책로에서 강아지를 놓쳤습니다. 이름은 보리, 갈색 목줄, 왼쪽 귀 끝이 조금 접혀 있습니다. 마지막으로 본 건 3번 출입구 쪽 편의점 앞이고요.\n\n사진이랑 평소 산책 경로를 같이 보냅니다. 비용이 많이 들면 먼저 알려주세요. 지금은 찾는 게 우선이라 가능한 시간만 빨리 답 부탁드립니다.",
            "bori_20100518.jpg", "walk_route_memo.txt"),

        new EmailSeed("ZMail_Inbox_EthicsTraining", "zmail.inbox.ethics-training", EmailMailboxKind.Inbox, "한국민간조사협회", "inchomi@zmail.com", "[협회] 5월 보수교육 참석자 명단 확인 요청", "2010-05-18 09:10", "31KB", true,
            "김도윤 회원님께.\n\n5월 보수교육 참석자 명단 정리를 위해 회신을 요청드립니다.\n\n일시: 2010.05.21(금) 19:00\n장소: 협회 교육장 2층\n내용: 상담기록 보관, 위임장 작성, 현장 조사 시 민원 대응\n\n불참 시 6월 보충교육으로 자동 이월됩니다. 참석 가능 여부만 본 메일로 회신해 주십시오."),

        new EmailSeed("ZMail_Inbox_TaxNotice", "zmail.inbox.tax-notice", EmailMailboxKind.Inbox, "한빛세무회계", "inchomi@zmail.com", "김도윤님 종합소득세 자료 아직 3건이 비어 있습니다", "2010-05-17 18:04", "22KB", true,
            "도윤님, 세무사무소 최 대리입니다.\n\n보내주신 자료는 확인했습니다. 다만 아래 3건이 아직 빠져 있습니다.\n- 3월 사무실 임대료 이체확인증\n- 카메라 수리비 영수증 원본\n- 4월 상담 취소 환불 내역\n\n내일 오전까지 주시면 이번 주 안으로 신고서 초안 잡아드릴 수 있습니다. 늦어지면 추가 확인 수수료가 붙을 수 있어요."),

        new EmailSeed("ZMail_Inbox_MailStorage", "zmail.inbox.mail-storage", EmailMailboxKind.Inbox, "ZMail 알림", "inchomi@zmail.com", "[ZMail] 오래된 첨부파일 정리 예정 안내", "2010-05-17 08:30", "12KB", false,
            "inchomi님, 메일함 첨부 보관함 사용량이 82%입니다.\n\n30일 이상 휴지통에 보관된 대용량 첨부파일은 다음 정리 작업 때 자동 삭제될 수 있습니다.\n\n삭제 예정: 2010.05.24 04:00\n대상: 휴지통 / 스팸메일함 내 5MB 이상 첨부\n\n필요한 파일은 미리 내려받아 주세요."),

        new EmailSeed("ZMail_Inbox_Insurance", "zmail.inbox.insurance", EmailMailboxKind.Inbox, "박성우", "inchomi@zmail.com", "접촉사고 목격자 확인 건, 접수번호 보냅니다", "2010-05-16 16:22", "246KB", false,
            "김도윤 탐정님.\n\n전화로 말씀드린 보험 접수번호입니다. 상대방이 현장에서 한 말이랑 보험사에 접수한 내용이 달라졌습니다.\n\n사고 장소는 화곡역 2번 출구 뒤 골목이고, 시간은 5월 13일 밤 9시 10분 전후입니다. 맞은편 세탁소에 카메라가 하나 있던 것 같은데 아직 보관 중인지 모르겠습니다.\n\n가능하면 확인 범위와 비용을 먼저 알려주십시오.",
            "receipt_0516.pdf"),

        new EmailSeed("ZMail_Inbox_UsedMarket", "zmail.inbox.used-market", EmailMailboxKind.Inbox, "필름마켓", "inchomi@zmail.com", "(광고) 이번 주 구형 카메라 매물 모음 - 충무로 직거래 가능", "2010-05-16 12:15", "42KB", false,
            "필름마켓 주간 매물 알림\n\n이번 주 inchomi님 관심 조건과 맞는 매물이 등록되었습니다.\n\n1. 미놀타 X-700 바디 / 95,000원 / 충무로\n2. 니콘 FM2 실버 / 168,000원 / 을지로3가\n3. 50mm 단렌즈 묶음 / 52,000원 / 택배 가능\n\n※ 오래된 기계식 카메라는 셔터막 상태를 꼭 확인하세요.\n수신거부는 환경설정 > 관심매물 알림에서 가능합니다."),

        new EmailSeed("ZMail_Inbox_AutoTransfer", "zmail.inbox.auto-transfer", EmailMailboxKind.Inbox, "동도은행", "inchomi@zmail.com", "자동이체 예정 안내 - 임대료/통신요금", "2010-05-15 19:01", "16KB", true,
            "김도윤 고객님 자동이체 예정 내역입니다.\n\n05/17 09:00  사무실 임대료      430,000원\n05/17 11:00  인터넷/전화요금     58,900원\n05/18 10:00  카드대금 일부       126,400원\n\n출금 전 잔액을 확인해 주십시오.\n본 메일은 발신전용입니다."),

        new EmailSeed("ZMail_Inbox_FilmClub", "zmail.inbox.film-club", EmailMailboxKind.Inbox, "느린셔터 모임", "inchomi@zmail.com", "토요일 출사, 비 오면 충무로 골목으로 갑니다", "2010-05-15 13:48", "27KB", false,
            "이번 주 토요일 출사 공지입니다.\n\n비가 안 오면 한강 둔치, 비가 오면 충무로 인쇄소 골목으로 변경합니다. 집합은 오후 2시, 충무로역 5번 출구 앞.\n\n김도윤님은 지난번에 흑백 필름 맡겨둔 거 찾아가세요. 현상소 사장님이 계속 물어봅니다.\n\n- 회비 5천원\n- 우산 개인 지참\n- 뒤풀이 참석 여부 현장에서 체크"),

        new EmailSeed("ZMail_Inbox_PostOffice", "zmail.inbox.post-office", EmailMailboxKind.Inbox, "중앙우편취급국", "inchomi@zmail.com", "사무실 등기우편 보관 안내", "2010-05-14 10:33", "14KB", true,
            "등기우편 보관 안내\n\n수취인: 김도윤\n보관국: 중앙우편취급국\n보관기한: 2010.05.17 18:00까지\n\n부재로 인해 우편물이 보관 중입니다. 신분증을 지참해 방문해 주십시오.\n\n※ 보관기한 경과 시 발송인에게 반송됩니다."),

        new EmailSeed("ZMail_Inbox_BuildingNotice", "zmail.inbox.building-notice", EmailMailboxKind.Inbox, "삼일빌딩 관리실", "inchomi@zmail.com", "[3층] 복도 전등 교체 및 단수 20분 안내", "2010-05-13 21:06", "9KB", true,
            "입주자 안내문\n\n내일 오전 10시부터 3층 복도 전등 교체가 있습니다. 같은 시간대 화장실 배관 점검으로 약 20분간 단수가 있을 예정입니다.\n\n작업자 출입으로 복도에 사다리가 놓일 수 있으니 문 앞 물건은 안쪽으로 들여놔 주십시오.\n\n관리실"),

        new EmailSeed("ZMail_Inbox_PublicRequest", "zmail.inbox.public-request", EmailMailboxKind.Inbox, "강서구청 민원실", "inchomi@zmail.com", "정보공개 청구 처리기간 연장 통지", "2010-05-12 17:20", "41KB", false,
            "귀하께서 접수하신 정보공개 청구 건은 제3자 의견 조회가 필요하여 처리기간이 연장되었습니다.\n\n접수번호: 2010-0512-2841\n청구내용: 도로 점용 허가 관련 자료\n변경 처리기한: 2010.05.26\n\n연장 사유 및 담당 부서는 첨부 문서를 확인해 주십시오.",
            "road_check_memo.txt"),

        new EmailSeed("ZMail_Inbox_ConsultingChange", "zmail.inbox.consulting-change", EmailMailboxKind.Inbox, "최유리", "inchomi@zmail.com", "오늘 상담 8시 반으로 늦춰도 될까요", "2010-05-11 14:02", "11KB", false,
            "김도윤님, 최유리입니다.\n\n죄송한데 오늘 6시 상담을 8시 반으로 늦출 수 있을까요. 회사에서 바로 나가도 시간이 빠듯할 것 같습니다.\n\n배우자 외출 확인 건이고, 지난번에 말씀하신 것처럼 사진이나 녹음은 원하지 않습니다. 그냥 실제 이동 동선만 알고 싶습니다.\n\n가능 여부 문자로 주셔도 됩니다."),

        new EmailSeed("ZMail_Sent_DogReply", "zmail.sent.dog-reply", EmailMailboxKind.Sent, "나", "jungminseo@zmail.com", "RE: 오전 산책로에서 잃어버린 강아지 사진 첨부드립니다", "2010-05-18 12:03", "10KB", false,
            "정민서님, 메일 확인했습니다.\n\n오늘 7시 이후 통화 가능합니다. 통화 전에 아래 세 가지만 더 보내주세요.\n\n- 보리가 평소 무서워하는 소리나 장소\n- 자주 들르던 가게 이름\n- 목줄에 적힌 연락처가 현재 번호와 같은지\n\n현장 확인은 2시간 기준으로 먼저 진행하고, 추가 이동이 필요하면 그때 말씀드리겠습니다."),

        new EmailSeed("ZMail_Sent_TrainingReply", "zmail.sent.training-reply", EmailMailboxKind.Sent, "나", "edu@k-pia.or.kr", "5월 보수교육 참석합니다", "2010-05-17 09:44", "8KB", false,
            "협회 교육 담당자님께.\n\n김도윤입니다. 5월 21일 보수교육 참석하겠습니다.\n\n회원번호는 KPA-07-184이고, 당일 신분증 지참하겠습니다. 접수 명단에 반영 부탁드립니다."),

        new EmailSeed("ZMail_Sent_ExpenseScan", "zmail.sent.expense-scan", EmailMailboxKind.Sent, "나", "tax@hanbit-tax.co.kr", "빠진 영수증 스캔본 보냅니다", "2010-05-16 23:18", "612KB", false,
            "최 대리님.\n\n말씀하신 임대료 이체확인증, 카메라 수리비, 환불 내역 캡처를 압축해서 보냅니다.\n\n카드 매입 자료는 홈택스에서 내려받는 중인데 계속 오류가 납니다. 내일 오전에 다시 해보고 안 되면 화면 캡처라도 보내겠습니다.\n\n확인 부탁드립니다.",
            "tax_scan.zip"),

        new EmailSeed("ZMail_Sent_InsuranceReply", "zmail.sent.insurance-reply", EmailMailboxKind.Sent, "나", "psw0412@zmail.com", "화곡역 접촉사고 건 확인 범위입니다", "2010-05-16 17:09", "9KB", false,
            "박성우님.\n\n접수번호와 시간대 확인했습니다. 우선 사고 지점 주변 점포 3곳, 출구 방향 도로 카메라 위치, 주차 차량 블랙박스 가능성만 확인하겠습니다.\n\nCCTV 원본 확보는 제 권한 밖이라 보관 여부 확인까지만 가능합니다. 비용은 현장 1회 기준 8만원입니다.\n\n진행 원하시면 답장 주세요."),

        new EmailSeed("ZMail_Sent_FilmClubCancel", "zmail.sent.film-club-cancel", EmailMailboxKind.Sent, "나", "slowshutter@zmail.com", "이번 주 출사는 빠집니다", "2010-05-15 20:36", "7KB", false,
            "이번 주 토요일은 참석 어렵습니다.\n\n오후 상담이 하나 잡혀서 충무로까지 가도 오래 못 있을 것 같습니다. 맡겨둔 필름은 다음 주에 찾겠습니다.\n\n비 오면 장비 젖지 않게 조심하세요."),

        new EmailSeed("ZMail_Drafts_LostItemEstimate", "zmail.drafts.lost-item-estimate", EmailMailboxKind.Drafts, "나", "", "견적서 초안_분실물 추적", "2010-05-18 01:12", "6KB", false,
            "분실물 추적 견적 초안\n\n기본 상담 30,000\n현장 확인 80,000부터\n교통비 별도?\n\n물어볼 것:\n- 마지막으로 들고 있던 시간\n- 분실 사실을 안 시간\n- 경찰/역무실 신고 여부\n- 물건 사진\n\n문장 정리해서 보내기. 너무 사무적으로 쓰지 말 것."),

        new EmailSeed("ZMail_Drafts_TaxQuestions", "zmail.drafts.tax-questions", EmailMailboxKind.Drafts, "나", "", "세무사에게 물어볼 것", "2010-05-17 02:40", "5KB", false,
            "최 대리에게 질문\n\n1. 현장 교통비 영수증 없는 건 처리 가능한지\n2. 필름/현상비는 업무용? 취미용? 애매함\n3. 상담 취소 환불은 매출에서 빼는지\n4. 작년 미수금 올해 받은 것\n5. 장비 수리비 한 번에 넣어도 되는지\n\n메일 말고 전화가 빠를지도."),

        new EmailSeed("ZMail_Drafts_OfficeSupplies", "zmail.drafts.office-supplies", EmailMailboxKind.Drafts, "나", "", "살 것_사무실", "2010-05-14 23:09", "4KB", false,
            "A4 용지\n검정 토너\n우표\n파일철\n커피믹스 말고 원두? 비쌈\n건전지 AA\n형광펜\n영수증 봉투\n\n책상 아래 박스 먼저 확인하고 주문.\n카드 한도 확인."),

        new EmailSeed("ZMail_Spam_Lottery", "zmail.spam.lottery", EmailMailboxKind.Spam, "행운찬스", "inchomi@zmail.com", "[긴급] 김도윤님 당첨 대기금 오늘 자정 소멸 예정", "2010-05-18 06:11", "19KB", true,
            "축하드립니다!\n\n김도윤님은 5월 특별 추첨 예비 당첨자로 선정되었습니다. 본인 확인 후 상품권 또는 현금 포인트를 선택하실 수 있습니다.\n\n지급 대기 시간: 오늘 자정까지\n필요 정보: 성함 / 연락처 / 수령 계좌\n\n※ 기간 내 미확인 시 다음 예비번호로 넘어갑니다."),

        new EmailSeed("ZMail_Spam_Loan", "zmail.spam.loan", EmailMailboxKind.Spam, "바로론 상담센터", "inchomi@zmail.com", "사업자도 가능! 방문 없이 당일 입금 상담", "2010-05-17 22:58", "15KB", true,
            "서류가 복잡해서 미루셨나요?\n\n개인사업자, 프리랜서, 현금 매출 위주 고객도 상담 가능합니다. 신용조회 부담 없이 예상 한도를 먼저 확인해 드립니다.\n\n- 방문 없음\n- 보증인 없음\n- 당일 입금 가능\n\n원치 않으시면 본 메일을 삭제해 주세요."),

        new EmailSeed("ZMail_Spam_PCCleanup", "zmail.spam.pc-cleanup", EmailMailboxKind.Spam, "컴닥터24", "inchomi@zmail.com", "PC 속도 37% 저하 감지? 무료 점검권 도착", "2010-05-16 04:05", "20KB", true,
            "회원님의 PC가 최근 느려졌다면 지금 점검해 보세요.\n\n무료 검사 항목\n□ 시작프로그램 정리\n□ 불필요한 임시파일 삭제\n□ 레지스트리 오류 확인\n□ 인터넷 속도 개선\n\n지금 설치하면 프리미엄 최적화 7일 이용권을 드립니다."),

        new EmailSeed("ZMail_Spam_DetectiveGear", "zmail.spam.detective-gear", EmailMailboxKind.Spam, "현장노트몰", "inchomi@zmail.com", "(광고) 수첩/녹음기/소형 플래시, 조사 업무 특가전", "2010-05-15 05:49", "34KB", true,
            "현장 업무자 인기 상품전\n\n1. 방수 스프링 수첩 2+1\n2. 장시간 녹음기 배터리팩\n3. 야간 확인용 미니 플래시\n4. 번호 라벨 스티커 묶음\n\n합법적인 상담 기록과 현장 메모 용도 상품만 취급합니다. 신규 가입 시 배송비 쿠폰 지급."),

        new EmailSeed("ZMail_Spam_SilverLife", "zmail.spam.silver-life", EmailMailboxKind.Spam, "푸른상조", "inchomi@zmail.com", "부모님 장례비, 미리 준비하면 부담이 줄어듭니다", "2010-05-13 07:12", "17KB", true,
            "가족을 위한 안심 설계 안내입니다.\n\n월 19,900원부터 시작하는 실속형 상조 상품과 장례 절차 전담 지원 서비스를 준비했습니다. 상담만 받아도 장바구니 세트를 보내드립니다.\n\n상담 가능 시간: 평일 오전 9시 - 오후 6시"),

        new EmailSeed("ZMail_Spam_Domain", "zmail.spam.domain", EmailMailboxKind.Spam, "월드도메인센터", "inchomi@zmail.com", "inchomi 관련 도메인 선점 신청이 접수되었습니다", "2010-05-12 03:34", "13KB", true,
            "고객님 명칭과 유사한 도메인의 해외 등록 요청이 확인되었습니다.\n\ninchomi.net\ninchomi-info.com\ninchomi-korea.com\n\n권리 보호를 원하실 경우 48시간 내 방어 등록을 신청하십시오. 미신청 시 제3자가 사용할 수 있습니다."),

        new EmailSeed("ZMail_Trash_MovieEvent", "zmail.trash.movie-event", EmailMailboxKind.Trash, "시네박스 이벤트", "inchomi@zmail.com", "(광고) 심야영화 1+1 쿠폰, 이번 주까지만", "2010-05-10 18:44", "22KB", false,
            "시네박스 회원님께 드리는 5월 쿠폰입니다.\n\n평일 심야영화 예매 시 동반 1인 무료 혜택을 제공합니다. 일부 지점 및 조조/특별관은 제외됩니다.\n\n쿠폰함에서 내려받은 뒤 현장 매표소에 제시해 주세요."),

        new EmailSeed("ZMail_Trash_TaxDuplicate", "zmail.trash.tax-duplicate", EmailMailboxKind.Trash, "한빛세무회계", "inchomi@zmail.com", "전자고지 중복 발송 안내", "2010-05-09 09:21", "10KB", false,
            "김도윤님.\n\n세무 프로그램 점검 중 동일한 전자고지 안내가 중복 발송되었습니다. 이미 확인하신 경우 이 메일은 삭제하셔도 됩니다.\n\n불편을 드려 죄송합니다."),

        new EmailSeed("ZMail_Trash_CancelConsulting", "zmail.trash.cancel-consulting", EmailMailboxKind.Trash, "상담문의", "inchomi@zmail.com", "죄송합니다, 상담 예약 취소하겠습니다", "2010-05-08 16:10", "8KB", false,
            "김도윤님.\n\n내일 오전 상담을 예약했던 사람입니다. 가족과 다시 이야기해 보니 아직 외부 조사를 맡기기엔 이른 것 같아 취소하려고 합니다.\n\n번거롭게 해드려 죄송합니다. 필요하면 다시 연락드리겠습니다."),

        new EmailSeed("ZMail_Trash_ShoppingCoupon", "zmail.trash.shopping-coupon", EmailMailboxKind.Trash, "오피스장터", "inchomi@zmail.com", "이번 주 사무용품 할인 쿠폰 - 토너/파일철/봉투", "2010-05-07 11:55", "18KB", false,
            "오피스장터 5월 둘째 주 쿠폰\n\n검정 토너 12% 할인\nA4 복사용지 1박스 무료배송\n파일철 20개 묶음 특가\n택배 봉투/라벨지 추가 할인\n\n쿠폰은 발급 후 3일간만 사용할 수 있습니다.")
    };

    [MenuItem("Tools/Darkweb/ZMail/Apply Email Page Setup")]
    public static void ApplySetup()
    {
        EnsureFolders();

        EmailMessageSO[] messages = new EmailMessageSO[Seeds.Length];
        for (int i = 0; i < Seeds.Length; i++)
        {
            EmailSeed seed = Seeds[i];
            messages[i] = EnsureMessage(
                EmailDataFolderPath + "/" + seed.AssetName + ".asset",
                seed.MailId,
                seed.Mailbox,
                seed.Sender,
                seed.Recipient,
                seed.Subject,
                seed.DateText,
                seed.SizeText,
                seed.UnreadByDefault,
                seed.Body,
                seed.Attachments);
        }

        DeleteLegacySampleAssets();

        EmailMailboxDatabaseSO database = EnsureDatabase(messages);
        ProgramBrowserSiteData site = EnsureSite();
        ConnectDatabaseToEmailPage(database);
        AddSiteToBrowserPrefab(ProgramBrowserPrefabPath, site);
        AddSiteToBrowserPrefab(ProgramBrowserDarkPrefabPath, site);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("ZMail email page setup applied.");
    }

    private static void EnsureFolders()
    {
        EnsureFolder("Assets/Data", "Browser");
        EnsureFolder("Assets/Data/Browser", "Site");
        EnsureFolder("Assets/Data/Browser", "Email");
    }

    private static void EnsureFolder(string parent, string child)
    {
        string path = parent + "/" + child;
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, child);
    }

    private static EmailMessageSO EnsureMessage(
        string path,
        string mailId,
        EmailMailboxKind mailbox,
        string sender,
        string recipient,
        string subject,
        string dateText,
        string sizeText,
        bool unreadByDefault,
        string body,
        params string[] attachmentNames)
    {
        EmailMessageSO message = AssetDatabase.LoadAssetAtPath<EmailMessageSO>(path);
        if (message == null)
        {
            message = ScriptableObject.CreateInstance<EmailMessageSO>();
            AssetDatabase.CreateAsset(message, path);
        }

        SerializedObject serialized = new SerializedObject(message);
        serialized.FindProperty("mailId").stringValue = mailId;
        serialized.FindProperty("mailbox").enumValueIndex = (int)mailbox;
        serialized.FindProperty("sender").stringValue = sender;
        serialized.FindProperty("recipient").stringValue = recipient;
        serialized.FindProperty("subject").stringValue = subject;
        serialized.FindProperty("body").stringValue = body;
        serialized.FindProperty("dateText").stringValue = dateText;
        serialized.FindProperty("sizeText").stringValue = sizeText;
        serialized.FindProperty("unreadByDefault").boolValue = unreadByDefault;

        SerializedProperty attachments = serialized.FindProperty("attachmentNames");
        attachments.arraySize = attachmentNames != null ? attachmentNames.Length : 0;
        for (int i = 0; i < attachments.arraySize; i++)
            attachments.GetArrayElementAtIndex(i).stringValue = attachmentNames[i];

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(message);
        return message;
    }

    private static EmailMailboxDatabaseSO EnsureDatabase(params EmailMessageSO[] messages)
    {
        EmailMailboxDatabaseSO database = AssetDatabase.LoadAssetAtPath<EmailMailboxDatabaseSO>(ZMailDatabasePath);
        if (database == null)
        {
            database = ScriptableObject.CreateInstance<EmailMailboxDatabaseSO>();
            AssetDatabase.CreateAsset(database, ZMailDatabasePath);
        }

        SerializedObject serialized = new SerializedObject(database);
        serialized.FindProperty("siteAddress").stringValue = "zmail.com";
        serialized.FindProperty("defaultMailbox").enumValueIndex = (int)EmailMailboxKind.Inbox;

        SerializedProperty array = serialized.FindProperty("messages");
        array.arraySize = messages != null ? messages.Length : 0;
        for (int i = 0; i < array.arraySize; i++)
            array.GetArrayElementAtIndex(i).objectReferenceValue = messages[i];

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(database);
        return database;
    }

    private static ProgramBrowserSiteData EnsureSite()
    {
        ProgramBrowserSiteData site = AssetDatabase.LoadAssetAtPath<ProgramBrowserSiteData>(ZMailSitePath);
        if (site == null)
        {
            site = ScriptableObject.CreateInstance<ProgramBrowserSiteData>();
            AssetDatabase.CreateAsset(site, ZMailSitePath);
        }

        GameObject emailPage = AssetDatabase.LoadAssetAtPath<GameObject>(EmailPagePrefabPath);
        SerializedObject serialized = new SerializedObject(site);
        serialized.FindProperty("address").stringValue = "zmail.com";
        serialized.FindProperty("pagePrefab").objectReferenceValue = emailPage;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        site.Editor_SetLocalizedSiteName(
            new System.Guid("61e8945c-1613-1354-e993-39b5bf5395fd"),
            7300000000011L);
        EditorUtility.SetDirty(site);
        return site;
    }

    private static void ConnectDatabaseToEmailPage(EmailMailboxDatabaseSO database)
    {
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(EmailPagePrefabPath);
        try
        {
            EmailPageController controller = prefabRoot.GetComponent<EmailPageController>();
            if (controller == null)
                controller = prefabRoot.AddComponent<EmailPageController>();

            SerializedObject serialized = new SerializedObject(controller);
            serialized.FindProperty("database").objectReferenceValue = database;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, EmailPagePrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static void AddSiteToBrowserPrefab(string prefabPath, ProgramBrowserSiteData site)
    {
        if (site == null || AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
            return;

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            ProgramBrowserController browser = prefabRoot.GetComponentInChildren<ProgramBrowserController>(true);
            if (browser == null)
                return;

            SerializedObject serialized = new SerializedObject(browser);
            SerializedProperty sites = serialized.FindProperty("sites");
            if (sites == null)
                return;

            for (int i = 0; i < sites.arraySize; i++)
            {
                if (sites.GetArrayElementAtIndex(i).objectReferenceValue == site)
                    return;
            }

            sites.InsertArrayElementAtIndex(sites.arraySize);
            sites.GetArrayElementAtIndex(sites.arraySize - 1).objectReferenceValue = site;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(browser);
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static void DeleteLegacySampleAssets()
    {
        DeleteAssetIfExists(EmailDataFolderPath + "/ZMail_Inbox_Notice.asset");
        DeleteAssetIfExists(EmailDataFolderPath + "/ZMail_Inbox_Event.asset");
        DeleteAssetIfExists(EmailDataFolderPath + "/ZMail_Inbox_Meeting.asset");
    }

    private static void DeleteAssetIfExists(string path)
    {
        if (AssetDatabase.LoadAssetAtPath<Object>(path) != null)
            AssetDatabase.DeleteAsset(path);
    }

    private readonly struct EmailSeed
    {
        public readonly string AssetName;
        public readonly string MailId;
        public readonly EmailMailboxKind Mailbox;
        public readonly string Sender;
        public readonly string Recipient;
        public readonly string Subject;
        public readonly string DateText;
        public readonly string SizeText;
        public readonly bool UnreadByDefault;
        public readonly string Body;
        public readonly string[] Attachments;

        public EmailSeed(
            string assetName,
            string mailId,
            EmailMailboxKind mailbox,
            string sender,
            string recipient,
            string subject,
            string dateText,
            string sizeText,
            bool unreadByDefault,
            string body,
            params string[] attachments)
        {
            AssetName = assetName;
            MailId = mailId;
            Mailbox = mailbox;
            Sender = sender;
            Recipient = recipient;
            Subject = subject;
            DateText = dateText;
            SizeText = sizeText;
            UnreadByDefault = unreadByDefault;
            Body = body;
            Attachments = attachments ?? new string[0];
        }
    }
}
