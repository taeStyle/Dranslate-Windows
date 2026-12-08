# Dranslate for Windows (드랜슬레이트)

맥용 [Dranslate](https://github.com/taeStyle/Dranslate)의 Windows 11 버전입니다.

**소개 페이지:** [itchworks.net/dranslate](https://itchworks.net/dranslate) · **내려받기:** [Releases](https://github.com/taeStyle/Dranslate-Windows/releases/latest)

어디서든 글을 드래그해 고르면 바로 옆 작은 창에 번역이 뜹니다. 이름은 *Drag*(드래그)와 *Translate*(번역)를 합친 말입니다.

## 기능

- **트레이 아이콘으로 상주합니다.** 아이콘을 누르면 설정, 오른쪽 클릭하면 메뉴가 열립니다.
- **여는 방법**
  - *드래그:* 마우스로 글을 고르거나 낱말을 두 번 누르면 옆에 작은 번역 버튼이 뜹니다. 누르면 번역합니다. 설정에서 '바로 번역 창 열기'나 '아무것도 안 하기'로 바꿀 수 있습니다.
  - *단축키:* **Ctrl+Alt+E**를 누릅니다. 설정에서 바꿀 수 있습니다. Windows가 이미 쓰는 단축키나 다른 앱이 쓰는 단축키를 고르면 알려 줍니다.
  - *오른쪽 클릭:* Windows에는 macOS의 '서비스'처럼 모든 앱이 함께 쓰는 오른쪽 클릭 메뉴가 없어서 지원하지 않습니다.
- **언어를 알아냅니다.** 기본으로 Windows 표시 언어로 번역하고, 이미 그 언어로 쓰인 글이면 영어로 번역합니다.
- **번역 창**
  - 모든 창 맨 위에 뜹니다. 전용 전체 화면으로 도는 게임 위에는 뜨지 않을 수 있습니다.
  - 고른 글 바로 옆에 뜹니다. 글이 화면 오른쪽에 있으면 글 왼쪽에, 그 밖에는 오른쪽에 뜨고, 화면 밖으로 나가지 않습니다.
  - 가로와 세로 모두 화면의 30%를 넘지 않고, 긴 번역은 스크롤합니다.
  - 위쪽에 **전체 복사**, **선택 복사** 버튼과 번역할 언어 메뉴가 있습니다. Esc를 누르면 닫힙니다.
  - 열리면 키보드 포커스를 가져와서 바로 Ctrl+C, Ctrl+A, Esc를 쓸 수 있습니다.
- **번역 엔진: Gemini.** 내 무료 Gemini API 키를 연결해 씁니다. 번역문은 만들어지는 대로 보입니다. 모델은 기본으로 가장 빠른 최신 Flash-Lite를 고릅니다.

### 왜 Gemini만 쓰나요?

Windows에는 맥의 애플 번역처럼 무료로 쓸 수 있는 번역 기능이 들어 있지 않습니다.
ChatGPT나 Claude 같은 다른 AI는 매달 내는 구독(ChatGPT Plus 등)을 다른 앱에 연결할 수 없습니다. 연결하려면 회사마다 'API 키'를 따로 만들고, 구독료와 별도로 쓴 만큼 돈을 내야 합니다. Gemini는 구글 계정만 있으면 키를 무료로 만들 수 있고 무료 사용량이 있어서, 돈을 더 내지 않고 AI 번역을 쓸 수 있습니다.

오프라인 번역(Firefox 번역 모델 등)은 앱이 100MB 안팎으로 커지고 만드는 데 시간이 들어서 1단계에서는 넣지 않았습니다.

## 언어

Windows 표시 언어를 따라갑니다. 한국어 Windows면 한국어로, 그 밖에는 영어로 나옵니다. 직접 고르려면 **설정 → 일반 → 언어**에서 고르세요.

## 설치

Windows 11(x64)이 필요합니다. .NET을 따로 설치할 필요는 없습니다.

1. `Dranslate.exe`를 원하는 폴더에 두고 실행합니다.
2. 서명하지 않은 앱이라 SmartScreen이 "Windows의 PC 보호" 창을 띄울 수 있습니다. **추가 정보 → 실행**을 누릅니다.
3. 처음 열면 설정 창이 뜹니다. [Google AI Studio](https://aistudio.google.com/apikey)에서 무료 키를 받아 붙여 넣고 **저장**을 누릅니다.
4. 작업 표시줄 오른쪽 트레이(숨겨진 아이콘 ^ 안에 있을 수 있음)에 Dranslate 아이콘이 생깁니다. 글을 골라 써 보세요.

## 개인정보

- 고른 글은 번역할 때만 읽고, 기록을 남기지 않습니다.
- 번역할 글은 구글(Gemini)로 보내집니다. 무료로 쓰는 동안에는 구글이 그 글을 서비스 개선에 쓸 수 있으니, 비밀이 담긴 글은 번역하지 마세요.
- 키는 이 PC의 **Windows 자격 증명 관리자**(일반 자격 증명 `Dranslate/gemini`)에만 저장됩니다. 설정은 `%APPDATA%\Dranslate\settings.json`에 있습니다.
- 고른 글을 알려 주지 않는 앱에서는 단축키가 Ctrl+C로 복사해 읽은 뒤 클립보드를 원래대로 돌려놓습니다. 이때 복사한 글이 Windows 클립보드 기록(Win+V)에 남을 수 있습니다. 터미널 창에서는 Ctrl+C가 실행 중인 프로그램을 멈추므로 이 방법을 쓰지 않습니다.

## 알아 둘 점

- 글은 Windows의 UI Automation으로 읽습니다. 메모장, 브라우저(Edge, Chrome), Word 등 대부분의 앱에서 됩니다. 그림 속 글자나 게임처럼 고른 글을 알려 주지 않는 곳에서는 드래그 버튼이 뜨지 않으니 단축키를 쓰세요.
- Edge·Chrome에서 연 PDF는 고른 글을 알려 주지 않습니다. 그래서 PDF에서는 드래그하면 Edge 자체 메뉴와 함께 번역 버튼이 뜨고, **번역 버튼을 누를 때** Ctrl+C로 복사해 읽은 뒤 클립보드를 되돌립니다. 이때 고른 글이 클립보드 기록(Win+V)에 남을 수 있습니다. 설정에서 '바로 번역 창 열기'를 고르면 드래그하자마자 복사하므로 Edge 메뉴는 닫힙니다.
- 관리자 권한으로 돌고 있는 앱 안에서는 Windows가 막아서 글을 읽지 못합니다.
- 폴란드어 등 일부 자판에서는 오른쪽 Alt(AltGr)가 Ctrl+Alt와 같아서, AltGr+E로 글자를 칠 때 단축키가 겹칠 수 있습니다. 그럴 때는 설정에서 단축키를 바꾸세요.

## 직접 빌드하기

.NET 10 SDK가 필요합니다.

```powershell
dotnet build
dotnet test
.\publish.ps1   # publish\Dranslate.exe 한 파일로 만든다
```

- `src/Dranslate.Core`: 화면과 상관없는 계산(언어 목록과 목표 언어 규칙, 언어 알아내기, 창 위치와 크기, 단축키, Gemini 요청과 응답, 설정). `tests/`의 xUnit 시험으로 확인합니다.
- `src/Dranslate`: WPF 앱(트레이, 마우스 훅, 단축키, UI Automation, 번역 창, 설정 창).
- 개발할 때: `Dranslate.exe --try "글"`은 화면 가운데 글을 번역해 보고, `--log`는 `%LOCALAPPDATA%\Dranslate\debug.log`에 드래그, 글 읽기 경로, 창이 열리고 닫힌 기록을 남깁니다(글 내용은 적지 않습니다).
- 아이콘은 `tools/make-icon.ps1`로 `ref/AppIcon.png`에서 만듭니다.

## 라이선스

[MIT](LICENSE)

---

[Claude Code](https://claude.com/claude-code)와 함께 만들었습니다.
