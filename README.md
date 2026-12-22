# No Results Found
게임 속 컴퓨터에서 단서를 검색하고 사건의 진실을 밝혀내는 1인칭 추리 내러티브 게임

[Steam](https://store.steampowered.com/app/4911390/No_Results_Found/)

## 🖥️ 프로젝트 소개
종교 의식 도중 227명이 숨진 사건이 종결된 지 1년, 유가족의 요청으로 사건을 다시 조사하게 됩니다.

게시글에 등장하는 단어 중 어떤 것이 단서인지는 따로 표시되지 않습니다. 의심스러운 단어를 직접 검색하고, 여러 기록을 대조하며 보고서의 빈칸을 채워 나갑니다.

<img src="https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/4911390/9f3a57c830f4dc715e4ad25984976ff1615a008c/ss_9f3a57c830f4dc715e4ad25984976ff1615a008c.1920x1080.jpg?t=1787381767" width="49%" alt="No Results Found Steam 스크린샷 1"> <img src="https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/4911390/c905e4549e14fb5b82a7c0c98857cf1ee394566f/ss_c905e4549e14fb5b82a7c0c98857cf1ee394566f.1920x1080.jpg?t=1787381767" width="49%" alt="No Results Found Steam 스크린샷 2">

> 이 저장소에는 [게임 스크립트](https://github.com/qjaxoddl522/NoResultsFound_Scripts/tree/main/Assets/Scripts)와 [에디터 도구](https://github.com/qjaxoddl522/NoResultsFound_Scripts/tree/main/Assets/Editor)를 공개했습니다. 씬, 프리팹, 게임 데이터가 포함되어 있지 않아 단독으로 실행할 수 없습니다.

## ⏰ 개발 기간
* 26.06. ~ 26.08. (4인 개발)
* 26.08.14. Steam 출시 후 업데이트 및 성능 개선

## ⚙️ 개발 환경
* Unity 6, C#, uGUI, TextMesh Pro
* Google Sheets, Unity Analytics, GitHub

## 🙋 담당 업무
* 게임 내 데스크톱과 주요 프로그램의 구조 설계 및 연동
* 스토리 진행과 대화 분기, 게임 상태 저장 및 불러오기
* Google Sheets 기반 콘텐츠 가져오기 및 검증, 보고서 편집 도구, 다국어 UI와 폰트 관리

기능별 요구사항과 의존 관계를 설계하고 구현 과정에서 AI를 활용하였다. 코드를 검토하고 직접 플레이하며 동작을 확인하였다.

## 🦾 주요 로직 구성
### 게임 속 컴퓨터와 스토리 진행
![프로그램 실행, 스토리 이벤트 처리, 저장 데이터의 관계](docs/images/system-overview.png)

* 브라우저와 보고서는 기능이 다르지만 창을 최소화하거나 크기를 조절하는 동작은 같다. 공통 동작은 `OSProgramWindow`가 맡고, 실행할 프리팹과 중복 실행 허용 여부는 프로그램별 `ScriptableObject`에 정의하였다.
* 보고서 제출에 성공하면 보고서 프로그램은 제출한 보고서의 ID와 함께 이벤트를 보낸다. 이후 어떤 일이 일어날지는 스토리 시스템이 현재 진행 상태와 규칙을 확인해 결정한다.
* 불러올 때는 진행 상태와 규칙 실행 이력을 먼저 복원한다. 이후 저장된 프로그램 ID로 창을 다시 열고 각 창의 위치와 내용을 복원한다.

[프로그램 실행](https://github.com/qjaxoddl522/NoResultsFound_Scripts/blob/34471f4054556ba7b2771fbce293aeedbff0b025/Assets/Scripts/OSProgramManager.cs#L543-L624) · [보고서 제출](https://github.com/qjaxoddl522/NoResultsFound_Scripts/blob/34471f4054556ba7b2771fbce293aeedbff0b025/Assets/Scripts/Program/Report/ProgramReportController.cs#L1075-L1094) · [스토리 규칙 처리](https://github.com/qjaxoddl522/NoResultsFound_Scripts/blob/34471f4054556ba7b2771fbce293aeedbff0b025/Assets/Scripts/Story/StoryReactionManager.cs#L94-L111) · [불러오기 순서](https://github.com/qjaxoddl522/NoResultsFound_Scripts/blob/34471f4054556ba7b2771fbce293aeedbff0b025/Assets/Scripts/GameSaveService.cs#L302-L324)

### 검색 결과 목록의 가상화와 텍스트 선택 유지
커뮤니티에서 영문 `e`를 검색하면 게시글 253개가 검색되었다. 결과가 모두 표시된 뒤에도 글을 드래그하면 화면이 끊겼다.

* 텍스트를 세로 구간별로 나누어 선택 영역 주변만 탐색하도록 하였다. 그래도 화면이 끊겨 Unity Profiler로 다시 확인하니 화면 밖 UI를 걸러내는 데 여전히 시간이 많이 들었다.
* 게시글의 펼침 여부와 높이를 카드 UI와 분리하였다. 전체 목록의 스크롤 길이는 유지하고 화면과 그 주변에 필요한 카드만 꺼내 쓰도록 하였다.
* 드래그 중 화면 밖으로 나간 카드를 바로 재사용하면 선택이 끊길 수 있다. 드래그하는 동안은 지나온 범위의 카드를 유지하고, 드래그가 끝나도 선택한 글이 남은 카드는 회수를 미루었다.

| 개선 단계 | 메인 스레드 최대 프레임 시간 | 프레임당 평균 UI Cull 시간 |
| --- | ---: | ---: |
| 개선 전 | 2,312.1 ms | 6.66 ms |
| 텍스트 선택 최적화 및 중복 갱신 제거 | 413.4 ms | 4.73 ms |
| 목록 가상화 및 레이아웃 개선 | **28.0 ms** | **0.27 ms** |

Unity 에디터에서 같은 드래그를 단계별로 한 번씩 재생했으며, 선택한 문장과 최종 스크롤 위치는 모두 같았다.

[텍스트 탐색](https://github.com/qjaxoddl522/NoResultsFound_Scripts/blob/34471f4054556ba7b2771fbce293aeedbff0b025/Assets/Scripts/UI/TextSelectionDocument.cs#L295-L388) · [게시글 상태](https://github.com/qjaxoddl522/NoResultsFound_Scripts/blob/34471f4054556ba7b2771fbce293aeedbff0b025/Assets/Scripts/Program/Web/SearchResultState.cs) · [카드 표시 및 회수](https://github.com/qjaxoddl522/NoResultsFound_Scripts/blob/34471f4054556ba7b2771fbce293aeedbff0b025/Assets/Scripts/Program/Web/NineOctoPageController.cs#L603-L677)

### 기획자를 위한 보고서 편집 도구
다국어를 지원하면서 기획자가 보고서 한 편을 추가할 때마다 본문과 빈칸별 정답을 여러 항목에 나누어 입력해야 했다. 이미 작성한 원고를 그대로 쓰고 기존 게임 데이터와의 연결도 유지하기 위해 Unity 에디터에 본문과 정답을 함께 붙여 넣는 기능을 만들었다.

```text
목격자는 [___]에서 [___]을 발견하였다.
정답 — 도서관 / 수첩
```

* 예시의 두 빈칸에는 순서대로 ‘도서관’과 ‘수첩’이 연결된다. 빈칸과 정답 묶음의 수가 다르면 적용 전에 오류를 표시한다.
* 같은 원고로 한 번씩 비교했을 때, 입력부터 게임 내 정답 확인까지 걸린 시간은 **6분에서 1분 50초**로 줄었다.

[원고 형식 검사](https://github.com/qjaxoddl522/NoResultsFound_Scripts/blob/34471f4054556ba7b2771fbce293aeedbff0b025/Assets/Scripts/Program/Report/Editor/ProgramReportDataEditorWindow.cs#L1018-L1053) · [기존 빈칸의 ID 유지 및 재생성](https://github.com/qjaxoddl522/NoResultsFound_Scripts/blob/34471f4054556ba7b2771fbce293aeedbff0b025/Assets/Scripts/Program/Report/Editor/ProgramReportDataEditorWindow.cs#L371-L428)

## 📊 출시 후 개선
### 단서를 찾고도 오답으로 처리된 경우
Steam에서 특정 문항의 답을 모르겠다는 피드백이 반복되었다. 재시도의 영향을 줄이기 위해 Unity Analytics에서 플레이어별 첫 유효 답안만 SQL로 집계하였다.

한글 답안의 약 절반이 같은 표현을 썼는데 모두 오답으로 처리되고 있었다. 기존 정답보다 짧아도 게임 속 문서에서 같은 대상을 가리키는 표현이어서 팀에서는 이 답도 인정하기로 하였다.

이 문항의 첫 유효 답안 정답률은 패치 전 **30.5%**, 패치 후 **81.4%**였다.

[빈칸별 판정 기록](https://github.com/qjaxoddl522/NoResultsFound_Scripts/blob/34471f4054556ba7b2771fbce293aeedbff0b025/Assets/Scripts/Program/Report/ProgramReportController.cs#L318-L349) · [정답 비교](https://github.com/qjaxoddl522/NoResultsFound_Scripts/blob/34471f4054556ba7b2771fbce293aeedbff0b025/Assets/Scripts/Program/Report/ProgramReportAnswerMatcher.cs)

## 💭 개발 회고
정답률만 봤다면 단서가 부족하거나 질문이 어렵다고 생각했을 것이다. 실제 답안을 읽어 보니 단서를 찾고도 게임에서 요구하는 표현을 맞히지 못한 경우가 보였다.

한편 로그를 많이 전송하면서 예상보다 큰 비용이 발생하였다. 다시 설계한다면 문항별로 어떤 판단을 내릴지 먼저 정하고, 그 판단에 필요한 항목과 전송 횟수를 정해 두고 싶다.
