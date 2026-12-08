# Dranslate Windows 버전 인수인계

맥용 Dranslate(드래그 + 번역)를 Windows 11용으로 새로 만든다.

## 꼭 지킬 것
- **모든 답은 한국어로.**
- 비밀번호, 토큰, API 키(Gemini 키 포함)는 대신 입력하거나 읽지 않는다. 채팅에 붙여 넣으라고 하지도 않는다. 키는 사용자가 앱 설정 창에 직접 넣는다.
- Windows 보안 창(UAC, SmartScreen)은 사용자가 직접 누른다.
- 이 저장소는 **비공개**. 공개, 릴리스, 사이트 반영은 사용자가 말할 때만.

## 맥 버전 (참고)
- 공개 저장소: https://github.com/taeStyle/Dranslate (MIT), 소개 https://itchworks.net/dranslate
- `ref/mac-code/`: 맥 코드. 언어 목록과 목표 언어 규칙, 창 크기와 위치(`Core.swift`), Gemini 요청(`Translate.swift`)이 정답이다.
- `ref/mac-screens/`: 화면 캡처, `ref/mac-README.ko.md`: 기능 설명, `ref/AppIcon.png`: 아이콘.

## 앱이 하는 일 (맥과 같게)
- 트레이 아이콘으로 상주한다.
- **여는 방법:**
  - 드래그: 글을 드래그하거나 더블클릭하면 옆에 작은 번역 버튼이 뜬다. 설정에서 바로 번역하기나 끄기를 고를 수 있다.
  - 단축키: 기본 Ctrl+Alt+E처럼 Windows가 이미 쓰지 않는 조합으로 한다. 설정에서 바꿀 수 있고, 겹치면 알린다.
  - 오른쪽 클릭: Windows에는 맥의 '서비스' 메뉴 같은 전체 앱 공용 메뉴가 없다. 그래서 1단계에서는 빼고 사용자에게 알린다.
- **목표 언어:** Windows 표시 언어를 기본으로 한다. 이미 그 언어로 쓴 글이면 영어로 옮긴다(`effectiveTarget`).
- **번역 창:**
  - 모든 창 위에 뜬다(Topmost). 전용 전체 화면 게임 위에는 뜨지 않을 수 있다.
  - 글 옆에 연다. 화면 오른쪽에 있는 글이면 왼쪽에, 아니면 오른쪽에 열고, 화면 밖으로 나가지 않게 한다.
  - 크기는 화면의 30%를 넘지 않고, 긴 번역은 스크롤한다.
  - 위쪽에 '전체 복사', '선택 복사' 버튼을 고정하고, 대상 언어 메뉴를 둔다. Esc로 닫는다.
  - 열리면 키보드 포커스를 가져간다.
- **글 읽기:** UI Automation `TextPattern`으로 선택한 글을 읽는다. 안 되는 앱에서는 Ctrl+C로 복사해 읽고, 클립보드는 원래대로 되돌린다. 기록은 남기지 않는다.
- **언어:** 한국어/영어, 기본은 시스템 언어를 따른다.

## 먼저 사용자와 정해야 할 것: 기본 번역 엔진
맥은 무료·오프라인인 Apple 번역이 기본이고 Gemini는 선택이었다. **Windows에는 Apple 번역 같은 무료 기본 번역 API가 없다.** 코드를 쓰기 전에 아래를 조사하고, 장단점(용량, 품질, 한국어 지원, 라이선스)을 정리해 사용자에게 고르게 한다.
- 오프라인 모델을 앱에 넣기: Firefox 번역(Bergamot) 모델, Argos Translate/CTranslate2 등. 한국어↔영어 지원 여부를 꼭 확인한다.
- Gemini만 쓰기: 사용자가 무료 키를 넣어야 한다. 무료 등급에서는 보낸 글을 Google이 쓸 수 있다는 점도 알린다.
- Gemini만 지원하는 이유 설명(다른 AI는 유료 API 키가 필요하고, 구독은 다른 앱에서 못 쓴다)은 맥 README처럼 앱과 문서에 넣는다.
- Gemini 키는 Windows 자격 증명 관리자에만 저장한다. 맥처럼 스트리밍하고 Flash-Lite 계열 최신 모델을 기본으로 쓴다(`Translate.swift` 참고).

## 기술 선택 (추천)
- C# / .NET 8, WPF, 트레이 아이콘
- 전역 단축키는 `RegisterHotKey`, 드래그 감지는 저수준 마우스 훅(`WH_MOUSE_LL`), 선택 영역 위치는 UI Automation으로 얻는다.
- 계산(언어 규칙, 창 위치와 크기, 단축키 표시, Gemini 요청과 응답 해석)은 UI 없는 Core 프로젝트에 두고 xUnit으로 시험한다.
- 배포는 `dotnet publish -r win-x64 --self-contained -p:PublishSingleFile=true`. 서명하지 않으므로 README에 SmartScreen '추가 정보 → 실행'을 적는다.

## 끝났다고 말하기 전에
- 빌드와 시험이 통과해야 한다.
- 실제로 켜서 메모장, 브라우저, PDF 같은 곳에서 드래그, 단축키, 창 위치를 확인한다.
- 한국어로 커밋하고 이 비공개 저장소에 올린다.
- 마무리는 한국어로, 된 것과 남은 것, 사용자가 할 일을 적는다.

## 진행 상황 (2026-12-08)
- 기본 번역 엔진: 사용자가 **Gemini만** 쓰기로 정했다. 오프라인 모델(Firefox 번역 등)은 2단계 후보.
- .NET 8 SDK가 없어서 .NET 10(LTS)으로 만들었다. WPF Fluent 테마(`ThemeMode="System"`)를 쓴다.
- 언어 알아내기: Windows에는 맥의 NLLanguageRecognizer 같은 것이 없어서 `LanguageDetector`(문자 체계 + 자주 나오는 낱말)로 가늠한다.
- 확인한 것: Core 시험 72개, 메모장에서 드래그 → 버튼 → 번역, 더블클릭, Ctrl+Alt+E, 전체 복사, Esc, 설정 창, 단일 exe(publish).
- 사용자가 확인: Edge/Chrome 드래그와 단축키, Edge PDF(드래그 → Edge 메뉴와 번역 버튼이 함께 뜨고, 버튼을 누를 때 Ctrl+C로 읽음).
- 아직 직접 확인하지 못한 것: Ctrl+C로 읽기(UI Automation이 안 되는 앱), 어두운 모드, 배율이 다른 모니터.
