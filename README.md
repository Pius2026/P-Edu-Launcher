# P-Edu-Launcher for macOS

[English](README.en.md) · MIT License

**메뉴 막대에 상주하는 원클릭 교육용 앱 런처.** 맨 위 메뉴 막대의 아이콘에 마우스를 **올리기만 하면** 런처가 떠오르고, 마우스가 벗어나면 스르륵 사라집니다. 클릭이 서툰 학생도, 수업 준비에 바쁜 선생님도 자주 쓰는 앱·파일·폴더·웹사이트를 한 번에 실행할 수 있습니다.

Apple Silicon(M1 이후)과 Intel Mac을 모두 지원하는 **유니버설 앱** 하나로 배포됩니다.

![P-Edu-Launcher 스크린샷](docs/screenshot.png)

## 주요 기능

| 기능 | 설명 |
| --- | --- |
| 호버 소환 | 메뉴 막대 아이콘에 마우스를 올리면 런처가 버블 애니메이션과 함께 나타나고, 벗어나면 자동으로 숨습니다. 클릭이 필요 없습니다. |
| 3개 위젯 × 10 슬롯 | 총 30개의 슬롯을 과목·용도별 위젯 3개로 나눠 관리합니다. 위젯 탭도 호버만으로 전환됩니다. |
| 슬롯당 최대 10개 일괄 실행 | 슬롯 하나에 앱·파일·폴더·웹사이트를 최대 10개까지 담아 클릭 한 번에 전부 실행합니다(그룹 슬롯). |
| 모든 대상 지원 | 앱(.app), 문서, 폴더, 웹사이트 URL. 아이콘은 Finder에서 자동으로 가져옵니다. |
| 앱 수정 모드 | 드래그 앤 드롭으로 추가, 슬롯 드래그로 순서 변경, 슬롯 이름 변경·비우기, 대상 개별 삭제. |
| 이름 바꾸기 | 런처 제목, 위젯 이름, 슬롯 이름을 자유롭게 변경(더블클릭 또는 우클릭). |
| 설정 | 한글/English 전환, 현재 구성을 JSON으로 저장/불러오기, 전체 초기화, 위젯별 초기화. |
| 로그인 자동 시작 | 첫 실행 시 로그인 시 자동 시작이 등록됩니다(해제 방법은 아래 참고). |
| 아이콘 메뉴 | 메뉴 막대 아이콘 클릭 → 런처 열기 / 위젯 1~3 열기 / 종료. |

## 설치

1. [Releases](../../releases)에서 `P-Edu-Launcher-universal-macos.zip`을 내려받아 압축을 풉니다.
2. `P-Edu-Launcher-universal.app`을 원하는 곳(예: 응용 프로그램 폴더)으로 옮기고 더블클릭합니다.
3. 서명·공증되지 않은 앱이라 처음에는 macOS가 차단할 수 있습니다. **우클릭 → 열기**로 실행하고, macOS 15 이상에서 "열기" 버튼이 없으면 **시스템 설정 → 개인정보 보호 및 보안**에서 "확인 없이 열기"를 누른 뒤 다시 실행하세요. 터미널이 편하면 `xattr -cr P-Edu-Launcher-universal.app` 한 줄로 차단 속성을 지울 수 있습니다.

실행하면 Dock에는 나타나지 않고 **맨 위 메뉴 막대에 아이콘**이 생깁니다. 아이콘에 마우스를 올려 보세요.

## 요구 사항

- macOS 11.0 이상, Apple Silicon 또는 Intel
- 별도 런타임 설치 불필요(.NET 9 자체 포함)

## 데이터와 자동 시작

| 항목 | 위치 |
| --- | --- |
| 현재 레이아웃 | `~/Library/Application Support/PiusLauncher/launcher-items.json` |
| 언어 설정 | `~/Library/Application Support/PiusLauncher/ui-preferences.json` |
| 저장된 설정 기본 폴더 | `~/Library/Application Support/PiusLauncher/저장된 설정` |
| 로그인 자동 시작 | `~/Library/LaunchAgents/com.pius.p-edu-launcher.plist` (파일 삭제 시 해제) |

## 소스에서 빌드

요구 사항: [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0), Xcode Command Line Tools(`clang`, `lipo`).

```zsh
# 개발 실행
dotnet run --project src/PiusLauncher.Mac/PiusLauncher.Mac.csproj

# 테스트
dotnet test

# 배포용 유니버설 앱 + Release zip 생성
./build-macos.sh
```

`./build-macos.sh` 실행 시 `artifacts/macos/P-Edu-Launcher-universal.app`과 `artifacts/P-Edu-Launcher-universal-macos.zip`이 생성됩니다.

## 구현 메모

- UI 프레임워크는 [Avalonia](https://avaloniaui.net/) 11이며, 전체 UI를 코드로 구성합니다.
- macOS는 메뉴 막대 아이콘에 호버 이벤트를 주지 않으므로, 100ms 간격으로 전역 마우스 좌표와 상태 아이콘 프레임을 비교해 호버를 감지합니다.
- 유니버설 번들은 arm64/x64 자체 포함 빌드 두 벌과, 실행 시 아키텍처에 맞는 쪽을 자식 프로세스로 띄우는 작은 fat 셀렉터로 구성됩니다.
- 이 앱은 원래 Windows(WPF)용으로 만들어졌던 런처를 macOS로 완전 이식한 것입니다. Windows 소스는 이 저장소의 git 히스토리에서 볼 수 있습니다.

## 라이선스

[MIT License](LICENSE) — 자유롭게 사용·수정·재배포할 수 있습니다. 서드파티 고지는 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)를 참고하세요.
