#!/bin/bash
# Karantin Azərbaycan - iki repo köməkçisi (CI).
#   Kod (bu public repo): Assets/{Scripts,Editor,Shaders,Settings,Prefabs} + kök asset-lər, ProjectSettings, Packages, tools...
#   Assetlər (private Faiqresulzade/Baku-quarantine): Assets altında qalan hər şey (Asset Store, Mixamo, səs, FX, tekstura,
#   model, səhnə, yaradılan prefab-lar) + preview/. Asset Store EULA: bu fayllar public repoya düşməməlidir (.gitignore da qoruyur).
#
#   bash ci/private.sh overlay        - _private (actions/checkout, LFS çəkilmiş) içindəki private hissələri layihəyə köçürür
#   bash ci/private.sh push "mesaj"   - layihədəki private hissələri _private-ə qaytarır, commit + push (ASSETS_TOKEN ilə)
set -euo pipefail
PRIV=_private
PUBLIC_ASSETS="Scripts Scripts.meta Editor Editor.meta Shaders Shaders.meta Settings Settings.meta Prefabs Prefabs.meta
UniversalRenderPipelineGlobalSettings.asset UniversalRenderPipelineGlobalSettings.asset.meta DefaultVolumeProfile.asset
DefaultVolumeProfile.asset.meta DefaultNetworkPrefabs.asset DefaultNetworkPrefabs.asset.meta"
is_public() { for k in $PUBLIC_ASSETS; do [ "$1" = "$k" ] && return 0; done; return 1; }

case "${1:-}" in
  overlay)
    [ -d "$PRIV/.git" ] || { echo "::error::$PRIV yoxdur (ASSETS_TOKEN secret?)"; exit 1; }
    mkdir -p Assets
    n=0
    for e in $(ls -A "$PRIV/Assets" 2>/dev/null); do
      is_public "$e" && continue
      rm -rf "Assets/$e"; mv "$PRIV/Assets/$e" "Assets/$e"; n=$((n+1))
    done
    if [ -d "$PRIV/preview" ]; then rm -rf preview; mv "$PRIV/preview" preview; fi
    echo "Private assetlər yerləşdirildi: $n element ($(du -sh Assets 2>/dev/null | cut -f1))"
    ;;
  push)
    MSG="${2:-ci: assetlər yeniləndi}"
    cd "$PRIV"
    git config user.name "assets-bot"; git config user.email "assets-bot@users.noreply.github.com"
    git lfs install --local >/dev/null
    for e in $(ls -A ../Assets 2>/dev/null); do
      is_public "$e" && continue
      rm -rf "Assets/$e"; mv "../Assets/$e" "Assets/$e"
    done
    if [ -d ../preview ]; then rm -rf preview; mv ../preview preview; fi
    git add -A Assets preview 2>/dev/null || git add -A Assets
    # kod hissəsi artıq public repodadır - private-də köhnə nüsxə saxlanmır
    for k in $PUBLIC_ASSETS; do git rm -r -q --cached --ignore-unmatch "Assets/$k" >/dev/null 2>&1 || true; done
    git add --renormalize Assets preview 2>/dev/null || true
    if git diff --cached --quiet; then echo "Private: dəyişiklik yoxdur"; exit 0; fi
    git commit -q -m "$MSG [skip ci]"
    # izlənməyən kod nüsxələri (public hissə) rebase-də "untracked would be overwritten" xətası verir - işçi qovluqdan sil
    git clean -fdq -- Assets preview 2>/dev/null || true
    for attempt in 1 2 3; do
      if git push -q origin HEAD:main; then echo "Private push OK: $(git diff --shortstat HEAD~1)"; exit 0; fi
      echo "Private push rədd edildi, yenidən ($attempt)"; sleep 5
      git fetch -q origin main && git rebase -q -X theirs origin/main || { git rebase --abort || true; }
    done
    exit 1
    ;;
  *) echo "istifadə: $0 overlay | push \"mesaj\""; exit 2 ;;
esac
