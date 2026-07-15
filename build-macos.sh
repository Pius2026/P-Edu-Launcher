#!/bin/zsh
# Builds P-Edu-Launcher for macOS: one self-contained universal .app bundle that
# runs natively on both Apple Silicon (arm64) and Intel (x64) Macs, plus a zip
# ready to attach to a GitHub Release.
#
# Usage:  ./build-macos.sh
# Output: artifacts/macos/P-Edu-Launcher-universal.app
#         artifacts/P-Edu-Launcher-universal-macos.zip
#
# Requires the .NET 9 SDK (https://dotnet.microsoft.com/download/dotnet/9.0)
# and Xcode Command Line Tools (clang, lipo).

set -euo pipefail

SCRIPT_DIR="${0:A:h}"
PROJECT="$SCRIPT_DIR/src/PiusLauncher.Mac/PiusLauncher.Mac.csproj"
PLIST="$SCRIPT_DIR/src/PiusLauncher.Mac/Info.plist"
ICNS="$SCRIPT_DIR/src/PiusLauncher.Mac/Assets/AppIcon.icns"
OUT="$SCRIPT_DIR/artifacts/macos"
EXECUTABLE="P-Edu-Launcher"

if ! command -v dotnet >/dev/null 2>&1 && [ -x "$HOME/.dotnet/dotnet" ]; then
  export PATH="$HOME/.dotnet:$PATH"
fi

# Finder can drop a fresh .DS_Store into the folder mid-delete when it is open in a
# window, which makes a single rm -rf fail with "Directory not empty" - retry once.
rm -rf "$OUT" 2>/dev/null || rm -rf "$OUT"
mkdir -p "$OUT"

publish_rid() {
  local rid="$1"
  echo "==> dotnet publish ($rid)"
  dotnet publish "$PROJECT" -c Release -r "$rid" --self-contained true \
    -p:PublishSingleFile=false -p:DebugType=none -v q \
    -o "$OUT/publish-$rid"
}

publish_rid osx-arm64
publish_rid osx-x64

# .NET ships architecture-specific ReadyToRun assemblies (System.Private.CoreLib etc.)
# that lipo cannot merge, so the universal bundle carries both full publishes in arch
# subfolders behind a tiny fat Mach-O selector that execs the matching one.
echo "==> universal bundle (fat selector + per-arch payloads)"
UNI="$OUT/$EXECUTABLE-universal.app"
mkdir -p "$UNI/Contents/MacOS/arm64" "$UNI/Contents/MacOS/x64" "$UNI/Contents/Resources"
cp -R "$OUT/publish-osx-arm64/"* "$UNI/Contents/MacOS/arm64/"
cp -R "$OUT/publish-osx-x64/"* "$UNI/Contents/MacOS/x64/"
cp "$PLIST" "$UNI/Contents/Info.plist"
cp "$ICNS" "$UNI/Contents/Resources/AppIcon.icns"
SELECTOR_SRC="$OUT/selector.c"
cat > "$SELECTOR_SRC" <<'EOF'
#include <mach-o/dyld.h>
#include <errno.h>
#include <libgen.h>
#include <limits.h>
#include <signal.h>
#include <spawn.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/wait.h>
#include <unistd.h>

#if defined(__arm64__)
#define ARCH_DIR "arm64"
#else
#define ARCH_DIR "x64"
#endif

extern char **environ;

static pid_t child_pid = 0;

static void forward_signal(int signo)
{
	if (child_pid > 0)
	{
		kill(child_pid, signo);
	}
}

int main(int argc, char **argv)
{
	char self[PATH_MAX];
	uint32_t size = sizeof(self);
	if (_NSGetExecutablePath(self, &size) != 0)
	{
		return 1;
	}
	char resolved[PATH_MAX];
	if (realpath(self, resolved) == NULL)
	{
		strlcpy(resolved, self, sizeof(resolved));
	}
	char target[PATH_MAX];
	snprintf(target, sizeof(target), "%s/" ARCH_DIR "/P-Edu-Launcher", dirname(resolved));
	argv[0] = target;
	/* execv would replace the process image LaunchServices registered for the app; on
	 * macOS that leaves the menu-bar status item half-registered (a 38x0 collapsed item,
	 * so hover never works when the app is started from Finder). Spawning the payload as
	 * a child keeps the registered process alive and the child behaves exactly like a
	 * terminal launch, which is the configuration the status item works in. */
	if (posix_spawn(&child_pid, target, NULL, NULL, argv, environ) != 0)
	{
		perror(target);
		return 1;
	}
	signal(SIGTERM, forward_signal);
	signal(SIGINT, forward_signal);
	signal(SIGHUP, forward_signal);
	int status = 0;
	for (;;)
	{
		if (waitpid(child_pid, &status, 0) >= 0)
		{
			break;
		}
		if (errno != EINTR)
		{
			return 1;
		}
	}
	if (WIFEXITED(status))
	{
		return WEXITSTATUS(status);
	}
	if (WIFSIGNALED(status))
	{
		signal(WTERMSIG(status), SIG_DFL);
		raise(WTERMSIG(status));
	}
	return 1;
}
EOF
clang -arch arm64 -O2 -o "$OUT/selector-arm64" "$SELECTOR_SRC"
clang -arch x86_64 -O2 -o "$OUT/selector-x64" "$SELECTOR_SRC"
lipo -create "$OUT/selector-arm64" "$OUT/selector-x64" -output "$UNI/Contents/MacOS/$EXECUTABLE"
chmod +x "$UNI/Contents/MacOS/$EXECUTABLE"
rm -f "$SELECTOR_SRC" "$OUT/selector-arm64" "$OUT/selector-x64"
codesign --force --deep --sign - "$UNI" >/dev/null 2>&1 || true

rm -rf "$OUT/publish-osx-arm64" "$OUT/publish-osx-x64"

echo "==> release zip"
STAGE="$OUT/zip-stage/$EXECUTABLE"
rm -rf "$OUT/zip-stage"
mkdir -p "$STAGE"
cp -R "$UNI" "$STAGE/"
cat > "$STAGE/처음 실행 방법 (Read me first).txt" <<'TXT'
P-Edu-Launcher for macOS — 처음 실행 방법 / First run

[한국어]
1. P-Edu-Launcher-universal.app 을 원하는 곳(예: 응용 프로그램)으로 옮깁니다.
2. 앱을 "우클릭 → 열기"로 실행합니다. (더블클릭하면 macOS가 처음에 차단할 수 있습니다.)
3. "열기" 버튼이 없으면: 시스템 설정 → 개인정보 보호 및 보안 → 맨 아래 "확인 없이 열기"를
   누른 뒤 다시 실행합니다.
   또는 터미널에서:  xattr -cr P-Edu-Launcher-universal.app
4. 실행하면 Dock에는 나타나지 않습니다. 화면 맨 위 메뉴 막대의 아이콘에 마우스를
   올리면 런처가 나타납니다.

[English]
1. Move P-Edu-Launcher-universal.app anywhere you like (e.g. Applications).
2. Launch it with "right-click → Open" (a plain double-click may be blocked at first).
3. If there is no "Open" button: System Settings → Privacy & Security → click
   "Open Anyway" at the bottom, then launch again.
   Or from a terminal:  xattr -cr P-Edu-Launcher-universal.app
4. The app does not appear in the Dock. Hover the icon in the menu bar at the
   top of the screen and the launcher will appear.

Apple Silicon + Intel universal · MIT License · https://github.com/Pius2026/P-Edu-Launcher
TXT
ZIP="$SCRIPT_DIR/artifacts/$EXECUTABLE-universal-macos.zip"
rm -f "$ZIP"
ditto -c -k --keepParent "$STAGE" "$ZIP"
rm -rf "$OUT/zip-stage"

echo ""
echo "Done:"
ls -d "$OUT"/*.app
ls -lh "$ZIP" | awk '{print $9, "("$5")"}'
