#!/bin/bash
# Unity 프로젝트 원본은 G:\gacha\aial-village-unity (Unity 에디터·빌드는 Windows 드라이브에서).
# 커밋 전에 이 스크립트로 unity/ 에 소스(Assets·Packages·ProjectSettings)만 복사한다.
set -euo pipefail
SRC=/mnt/g/gacha/aial-village-unity
DST=$(cd "$(dirname "$0")" && pwd)/unity
mkdir -p "$DST"
rsync -a --delete "$SRC/Assets/" "$DST/Assets/"
rsync -a --delete "$SRC/Packages/" "$DST/Packages/"
rsync -a --delete "$SRC/ProjectSettings/" "$DST/ProjectSettings/"
echo "synced $SRC → $DST"
