#!/bin/sh
# 스토어에 올릴 AAB 를 만든다. 출시용 키의 자리와 비밀번호는 .env 에서 읽는다(docs/19_release_guide.md).
# 실행 (저장소 루트에서): tools/build_release.sh
set -e
cd "$(dirname "$0")/.."
[ -f .env ] || { echo ".env 가 없다. .env.example 을 보고 만든다."; exit 1; }
set -a
. ./.env
set +a
[ -f "$GODOT_ANDROID_KEYSTORE_RELEASE_PATH" ] || { echo "키 파일이 없다: $GODOT_ANDROID_KEYSTORE_RELEASE_PATH"; exit 1; }
mkdir -p build
godot --headless --path . --export-release "Android AAB" build/smashcity.aab
ls -la build/smashcity.aab
