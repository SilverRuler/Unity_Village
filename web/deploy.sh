#!/bin/bash
# 🧱 블록 마을 배포: Unity WebGL(G:\gacha\Builds\VillageWebGL) → public/unity → vite 빌드
#                  → gem(/var/www/village/releases/<시각>) 업로드 → current 교체 (최근 3개 보관)
# 사용: ./deploy.sh  /  SKIP_WEB=1 ./deploy.sh (dist만 업로드)
set -euo pipefail
UNITY_OUT=/mnt/g/gacha/Builds/VillageWebGL
WEB=$(cd "$(dirname "$0")" && pwd)
HOST=root@gem.silverruler.cloud
export SSHPASS=$(cat ~/.config/aial/gem_pass)

if [ "${SKIP_WEB:-0}" != "1" ]; then
  [ -d "$UNITY_OUT/Build" ] || { echo "Unity 빌드 없음: $UNITY_OUT"; exit 1; }
  rm -rf "$WEB/public/unity" && mkdir -p "$WEB/public/unity/Build"
  cp "$UNITY_OUT"/Build/* "$WEB/public/unity/Build/"
  cd "$WEB/public/unity/Build"
  python3 - <<PY
import glob, json, os, time
def one(pat):
    m = sorted(glob.glob(pat)); return os.path.basename(m[0]) if m else None
json.dump({"loader": one("*.loader.js"), "framework": one("*.framework.js*"), "data": one("*.data*"),
           "code": one("*.wasm*"), "version": time.strftime("%Y%m%d%H%M%S")}, open("../build.json", "w"))
PY
  cat ../build.json; echo
  cd "$WEB" && npm run build --silent
fi

REL=$(date +%Y%m%d-%H%M%S)
sshpass -e ssh "$HOST" "mkdir -p /var/www/village/releases/$REL"
sshpass -e rsync -a -e ssh "$WEB/dist/" "$HOST:/var/www/village/releases/$REL/"
sshpass -e ssh "$HOST" "set -e; chown -R www-data:www-data /var/www/village/releases/$REL; ln -sfn /var/www/village/releases/$REL /var/www/village/current; cd /var/www/village/releases && ls -1t | tail -n +4 | xargs -r rm -rf"
echo "deployed gem:/var/www/village/releases/$REL"
curl -sI https://village.silverruler.cloud/ | head -1
