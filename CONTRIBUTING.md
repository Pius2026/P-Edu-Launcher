# Contributing / 기여 안내

## 한국어

기여해 주셔서 감사합니다.

1. macOS와 .NET 9 SDK, Xcode Command Line Tools를 준비합니다.
2. 별도 브랜치에서 한 가지 목적의 변경만 작업합니다.
3. 기존 명령형 Avalonia 코드 구조와 사용자 데이터(JSON 레이아웃) 호환성을 유지합니다.
4. 다음 명령으로 전체 빌드와 테스트를 실행합니다.

```zsh
dotnet restore P-Edu-Launcher.sln
dotnet build P-Edu-Launcher.sln -c Release --no-restore
dotnet test P-Edu-Launcher.sln -c Release --no-build
./build-macos.sh   # 배포 번들까지 확인할 때
```

Pull Request에는 변경 이유, 사용자에게 보이는 동작, 검증 방법을 적어 주세요. UI를 변경했다면 한글과 English 양쪽에서 확인해야 합니다. 메뉴 막대 호버 동작을 건드렸다면 반드시 Finder에서 앱 번들을 더블클릭해 실행하는 경로로도 확인하세요(터미널 실행과 동작이 다를 수 있습니다).

다음 파일은 커밋하지 마세요.

- 사용자 설정 JSON, 실제 파일 경로, 개인용 항목
- `bin/`, `obj/`, `artifacts/`, `TestResults/`
- 실행파일, 앱 번들, ZIP, QA 스크린샷과 로그
- 토큰, 비밀번호, 이메일 주소 등 민감정보

## English

Thank you for contributing.

1. Use macOS with the .NET 9 SDK and Xcode Command Line Tools installed.
2. Make one focused change on a separate branch.
3. Preserve the existing imperative Avalonia code structure and stored-data (JSON layout) compatibility.
4. Run the full build and test commands shown above; run `./build-macos.sh` when the change affects packaging.

Describe the reason for the change, user-visible behavior, and verification in the Pull Request. UI changes must be checked in both Korean and English. If you touch the menu-bar hover behavior, also verify by double-clicking the app bundle in Finder — LaunchServices launches can behave differently from terminal launches.

Do not commit user settings, personal paths, build artifacts, app bundles, release zips, QA captures, logs, credentials, or other sensitive information.
