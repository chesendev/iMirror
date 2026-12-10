#!/usr/bin/env bash
# Build UxPlay and assemble a standalone, relocatable engine/ folder for iMirror.
# Run this script from an MSYS2 UCRT64 shell on Windows:
#   ./scripts/build-engine.sh
#
# Environment overrides:
#   UXPLAY_REF    Git commit SHA or tag to build (default: pinned 1.74 master commit)
#   SKIP_PACMAN   Set to 1 to skip installing MSYS2 packages via pacman
#   BUILD_DIR     Temporary build directory outside the repo (default: mktemp)

set -euo pipefail

if [[ "${MSYSTEM:-}" != "UCRT64" ]]; then
  echo "ERROR: Run this script inside the MSYS2 UCRT64 shell (MSYSTEM=UCRT64)." >&2
  exit 1
fi

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
ENGINE_DIR="${REPO_ROOT}/engine"

UXPLAY_REPO="https://github.com/FDH2/UxPlay.git"
UXPLAY_REF="${UXPLAY_REF:-248d3c270addc999dca151b765c7ba4868627d46}"
UXPLAY_VERSION_LABEL="${UXPLAY_VERSION_LABEL:-1.74 (Experimental, master branch)}"

# Curated GStreamer plugins required for AirPlay mirroring (H.264/H.265 + AAC/ALAC)
PLUGINS=(
  libgstcoreelements.dll
  libgstapp.dll
  libgsttypefindfunctions.dll
  libgstplayback.dll
  libgstvideoparsersbad.dll
  libgstvideoconvertscale.dll
  libgstvideofilter.dll
  libgstd3d11.dll
  libgstd3d12.dll
  libgstautodetect.dll
  libgstaudioconvert.dll
  libgstaudioresample.dll
  libgstvolume.dll
  libgstlevel.dll
  libgstwasapi.dll
  libgstwasapi2.dll
  libgstdirectsound.dll
  libgstlibav.dll
)

if [[ "${SKIP_PACMAN:-0}" != "1" ]]; then
  echo "==> Installing MSYS2 UCRT64 build and runtime dependencies..."
  pacman -S --needed --noconfirm \
    git \
    mingw-w64-ucrt-x86_64-gcc \
    mingw-w64-ucrt-x86_64-cmake \
    mingw-w64-ucrt-x86_64-ninja \
    mingw-w64-ucrt-x86_64-pkgconf \
    mingw-w64-ucrt-x86_64-openssl \
    mingw-w64-ucrt-x86_64-libplist \
    mingw-w64-ucrt-x86_64-gstreamer \
    mingw-w64-ucrt-x86_64-gst-plugins-base \
    mingw-w64-ucrt-x86_64-gst-plugins-good \
    mingw-w64-ucrt-x86_64-gst-plugins-bad \
    mingw-w64-ucrt-x86_64-gst-libav \
    mingw-w64-ucrt-x86_64-ntldd
fi

OWN_BUILD_DIR=0
if [[ -z "${BUILD_DIR:-}" ]]; then
  BUILD_DIR="$(mktemp -d /tmp/uxplay-build.XXXXXX)"
  OWN_BUILD_DIR=1
fi

DLL_LIST="$(mktemp)"
PKG_LIST="$(mktemp)"
cleanup() {
  rm -f "${DLL_LIST}" "${PKG_LIST}"
  if [[ "${OWN_BUILD_DIR}" == "1" ]]; then
    rm -rf "${BUILD_DIR}"
  fi
}
trap cleanup EXIT

echo "==> Cloning UxPlay (${UXPLAY_REF}) into ${BUILD_DIR}..."
git clone "${UXPLAY_REPO}" "${BUILD_DIR}"
git -C "${BUILD_DIR}" checkout "${UXPLAY_REF}"

UXPLAY_SHA="$(git -C "${BUILD_DIR}" rev-parse HEAD)"
UXPLAY_COMMIT_DATE="$(git -C "${BUILD_DIR}" show -s --format=%cI HEAD)"

echo "==> Building uxplay.exe (portable: -DNO_MARCH_NATIVE=ON)..."
mkdir -p "${BUILD_DIR}/build"
cmake -S "${BUILD_DIR}" -B "${BUILD_DIR}/build" \
  -G Ninja \
  -DCMAKE_BUILD_TYPE=Release \
  -DNO_MARCH_NATIVE=ON
ninja -C "${BUILD_DIR}/build"

echo "==> Assembling ${ENGINE_DIR}..."
rm -rf "${ENGINE_DIR}"
mkdir -p "${ENGINE_DIR}/bin" "${ENGINE_DIR}/lib/gstreamer-1.0" "${ENGINE_DIR}/LICENSES"

cp "${BUILD_DIR}/build/uxplay.exe" "${ENGINE_DIR}/bin/uxplay.exe"

for plugin in "${PLUGINS[@]}"; do
  src="/ucrt64/lib/gstreamer-1.0/${plugin}"
  if [[ ! -f "${src}" ]]; then
    echo "ERROR: Required GStreamer plugin not found: ${src}" >&2
    exit 1
  fi
  cp "${src}" "${ENGINE_DIR}/lib/gstreamer-1.0/"
done

echo "==> Collecting transitive UCRT64 runtime DLLs via ntldd -R..."
# Run ntldd per binary and strip CR from Windows line endings.
for target in "${ENGINE_DIR}/bin/uxplay.exe" "${ENGINE_DIR}/lib/gstreamer-1.0/"*.dll; do
  ntldd -R "${target}"
done | tr -d '\r' | awk '/=>/ && tolower($3) ~ /ucrt64/ {print $3}' | sort -fu > "${DLL_LIST}"

COPIED_PATHS=()
while IFS= read -r winpath; do
  msyspath="$(cygpath -u "${winpath}")"
  if [[ -f "${msyspath}" ]]; then
    cp -u "${msyspath}" "${ENGINE_DIR}/bin/"
    COPIED_PATHS+=("${msyspath}")
  else
    echo "WARNING: ntldd reported missing DLL: ${msyspath}" >&2
  fi
done < "${DLL_LIST}"

for plugin in "${PLUGINS[@]}"; do
  COPIED_PATHS+=("/ucrt64/lib/gstreamer-1.0/${plugin}")
done

echo "==> Collecting license notices..."
mkdir -p "${ENGINE_DIR}/LICENSES/uxplay"
cp "${BUILD_DIR}/LICENSE" "${ENGINE_DIR}/LICENSES/uxplay/LICENSE"
cp "${BUILD_DIR}/LICENSE" "${ENGINE_DIR}/LICENSES/GPL-3.0-LICENSE.txt"
if [[ -f "${BUILD_DIR}/lib/llhttp/LICENSE-MIT" ]]; then
  cp "${BUILD_DIR}/lib/llhttp/LICENSE-MIT" "${ENGINE_DIR}/LICENSES/uxplay/llhttp-LICENSE-MIT"
fi
if [[ -f "/ucrt64/share/licenses/glib2/COPYING" ]]; then
  cp "/ucrt64/share/licenses/glib2/COPYING" "${ENGINE_DIR}/LICENSES/LGPL-2.1-COPYING.txt"
fi

pacman -Qoq "${COPIED_PATHS[@]}" 2>/dev/null | sort -u > "${PKG_LIST}"

# Copy any available license directories from MSYS2 and write a single-pass package manifest.
while IFS= read -r pkg; do
  short="${pkg#mingw-w64-ucrt-x86_64-}"
  if [[ -d "/ucrt64/share/licenses/${short}" ]]; then
    mkdir -p "${ENGINE_DIR}/LICENSES/${short}"
    cp -r "/ucrt64/share/licenses/${short}/." "${ENGINE_DIR}/LICENSES/${short}/"
  fi
done < "${PKG_LIST}"

{
  echo "# Shipped MSYS2 UCRT64 Packages and Licenses"
  echo "# Generated on $(date -u +"%Y-%m-%dT%H:%M:%SZ")"
  echo ""
  xargs -a "${PKG_LIST}" pacman -Qi | awk -F' : ' '
    /^Name/     { name=$2 }
    /^Version/  { ver=$2 }
    /^URL/      { url=$2 }
    /^Licenses/ { lic=$2; printf "%-45s %-22s %-35s %s\n", name, ver, lic, url }
  '
} > "${ENGINE_DIR}/LICENSES/PACKAGES.txt"

echo "==> Writing ENGINE_VERSION.txt..."
BUILD_DATE="$(date -u +"%Y-%m-%dT%H:%M:%SZ")"
cat > "${ENGINE_DIR}/ENGINE_VERSION.txt" <<EOF
UxPlay Engine Build Metadata
============================
Version: ${UXPLAY_VERSION_LABEL}
Commit: ${UXPLAY_SHA}
Commit-Date: ${UXPLAY_COMMIT_DATE}
Source-URL: https://github.com/FDH2/UxPlay/tree/${UXPLAY_SHA}
License: GPL-3.0-or-later (see LICENSES/uxplay/LICENSE)
Build-Date: ${BUILD_DATE}
Build-Env: MSYS2 UCRT64 (x86_64)
CMake-Flags: -G Ninja -DCMAKE_BUILD_TYPE=Release -DNO_MARCH_NATIVE=ON

MSYS2 UCRT64 Package Versions
-----------------------------
$(pacman -Q \
  mingw-w64-ucrt-x86_64-gcc \
  mingw-w64-ucrt-x86_64-cmake \
  mingw-w64-ucrt-x86_64-ninja \
  mingw-w64-ucrt-x86_64-openssl \
  mingw-w64-ucrt-x86_64-libplist \
  mingw-w64-ucrt-x86_64-gstreamer \
  mingw-w64-ucrt-x86_64-gst-plugins-base \
  mingw-w64-ucrt-x86_64-gst-plugins-good \
  mingw-w64-ucrt-x86_64-gst-plugins-bad \
  mingw-w64-ucrt-x86_64-gst-plugins-bad-libs \
  mingw-w64-ucrt-x86_64-gst-libav \
  mingw-w64-ucrt-x86_64-ffmpeg)

Upstream Source URLs
--------------------
UxPlay:    https://github.com/FDH2/UxPlay/tree/${UXPLAY_SHA}
GStreamer: https://gitlab.freedesktop.org/gstreamer/gstreamer
FFmpeg:    https://ffmpeg.org/
OpenSSL:   https://github.com/openssl/openssl
libplist:  https://github.com/libimobiledevice/libplist
MSYS2:     https://github.com/msys2/MINGW-packages
EOF

echo "==> Done."
echo "    bin/ files:               $(ls -1 "${ENGINE_DIR}/bin" | wc -l)"
echo "    lib/gstreamer-1.0/ files: $(ls -1 "${ENGINE_DIR}/lib/gstreamer-1.0" | wc -l)"
echo "    LICENSES/ entries:        $(ls -1 "${ENGINE_DIR}/LICENSES" | wc -l)"
du -sh "${ENGINE_DIR}"
