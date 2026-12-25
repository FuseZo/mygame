#!/usr/bin/env bash
# คอมไพล์เกมทั้งชุด (Core + Game + Tests) ด้วย Roslyn แล้วรันเทสต์นอก Unity
# ต้องมี: .NET Core 3.1 runtime และ csc.exe ของ Roslyn ดูวิธีติดตั้งใน README.md หัวข้อ "ทดสอบนอก Unity"
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
HERE="$(cd "$(dirname "$0")" && pwd)"
OUT="${TMPDIR:-/tmp}/hollow-choir-testhost"
CSC="${CSC:-/tmp/rosl/csc.exe}"
DOTNET_ROOT="${DOTNET_ROOT:-/usr/local/lib/python3.11/dist-packages/dotnetcore2/bin}"
DOTNET="$DOTNET_ROOT/dotnet"

mkdir -p "$OUT"
# คอมไพเลอร์รุ่นนี้รู้จัก C# 7.1 แต่โค้ดใช้ readonly struct (C# 7.2) จึงคัดลอกซอร์สมาแก้เฉพาะตรงนั้น
rm -rf "$OUT/src"
mkdir -p "$OUT/src"
python3 - "$ROOT" "$OUT/src" <<'PYTHON'
import os, re, sys
root, out = sys.argv[1], sys.argv[2]
for base in ("Assets/HollowChoir/Core", "Assets/HollowChoir/Game", "Assets/HollowChoir/Tests/EditMode"):
    for folder, _, files in os.walk(os.path.join(root, base)):
        for name in files:
            if not name.endswith(".cs"): continue
            source = os.path.join(folder, name)
            target = os.path.join(out, os.path.relpath(source, root).replace("/", "_"))
            text = open(source, encoding="utf-8-sig").read()
            text = text.replace("readonly struct", "struct")
            # ValueTuple ของ .NET Core ชุดนี้ไม่มีตัวเทียบ == แบบที่ Unity มี จึงเขียนใหม่ให้เรียก Equals แทน
            text = re.sub(r"([A-Za-z_][A-Za-z0-9_]*(?:\.[A-Za-z_][A-Za-z0-9_]*)*)\s*(!=|==)\s*\(([^()]*,[^()]*)\)",
                           lambda m: ("!" if m.group(2) == "!=" else "") + "object.Equals(" + m.group(1) + ", (" + m.group(3) + "))", text)
            open(target, "w", encoding="utf-8").write(text)
PYTHON
SOURCES=$(find "$OUT/src" -name '*.cs' | sort)
SOURCES="$SOURCES $(find "$HERE" -maxdepth 1 -name '*.cs' | sort)"

export DOTNET_ROOT DOTNET_ROLL_FORWARD=LatestMajor
export LD_LIBRARY_PATH="${LD_LIBRARY_PATH:-/tmp/fakessl}"
"$DOTNET" "$CSC" -nologo -nostdlib+ -noconfig -target:exe -out:"$OUT/HollowChoir.Tests.exe" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.Runtime.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.Private.CoreLib.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.Console.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.Collections.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.Linq.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.Linq.Expressions.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.Runtime.Extensions.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.IO.FileSystem.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.Threading.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.Threading.Tasks.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.Text.RegularExpressions.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.Collections.Concurrent.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.Threading.Tasks.Parallel.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.ObjectModel.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.ComponentModel.Primitives.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.Runtime.Extensions.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.Diagnostics.Debug.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.Diagnostics.Process.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.Globalization.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.Private.Uri.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/System.Runtime.InteropServices.RuntimeInformation.dll" \
  -r:"$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23/netstandard.dll" \
  -langversion:7.1 -nowarn:CS0649,CS0414,CS0169 \
  $SOURCES

cp "$HERE/testhost.runtimeconfig.json" "$OUT/HollowChoir.Tests.runtimeconfig.json"
"$DOTNET" "$OUT/HollowChoir.Tests.exe" "$ROOT" "${1:-}"
