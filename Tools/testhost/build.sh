#!/usr/bin/env bash
# คอมไพล์เกมทั้งชุด (Core + Game + Tests) ด้วย Roslyn แล้วรันเทสต์นอก Unity
# แยก assembly ตามไฟล์ *.asmdef ของ Unity (Core, Game, Tests) เพราะถ้าคอมไพล์รวมเป็นก้อนเดียว
# access level ผิด ๆ จะไม่โผล่ในเครื่องนี้แต่อักแตกใน Unity (เคยเกิดกับ internal class ใน HollowChoir.Game ที่เทสต์เรียกใช้)
# ชื่อไฟล์ผลลัพธ์ต้องเป็น HollowChoir.Tests.EditMode ตรงตาม asmdef เพราะ Core อนุญาต internal ไว้เฉพาะชื่อนี้
# ต้องมี: .NET Core 3.1 runtime และ csc.exe ของ Roslyn ดูวิธีติดตั้งใน README.md หัวข้อ "ทดสอบนอก Unity"
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
HERE="$(cd "$(dirname "$0")" && pwd)"
OUT="${TMPDIR:-/tmp}/hollow-choir-testhost"
CSC="${CSC:-/tmp/rosl/csc.exe}"
DOTNET_ROOT="${DOTNET_ROOT:-/usr/local/lib/python3.11/dist-packages/dotnetcore2/bin}"
DOTNET="$DOTNET_ROOT/dotnet"
REFS_DIR="$DOTNET_ROOT/shared/Microsoft.NETCore.App/3.1.23"

# .NET Core 3.1 ต้องการสองอย่างที่เครื่องรุ่นใหม่ไม่มีให้
# (1) ICU ของ locale และ (2) libssl/libcrypto รุ่น 1.1 ซึ่ง Debian 12 มีแต่รุ่น 3
# ถ้า sandbox ถูกสร้างใหม่ /tmp จะว่างเปล่า จึง build shim จากใน repo เองทุกครั้งที่ไม่เจอ
export DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1
FAKESSL="${FAKESSL:-/tmp/fakessl}"
if [ ! -e "$FAKESSL/libssl.so.1.1" ]; then
  mkdir -p "$FAKESSL"
  gcc -shared -fPIC -o "$FAKESSL/libcrypto.so.1.1" "$HERE/openssl11-shim.c" \
    -Wl,--no-as-needed /usr/lib/x86_64-linux-gnu/libcrypto.so.3 -Wl,-soname,libcrypto.so.1.1
  gcc -shared -fPIC -o "$FAKESSL/libssl.so.1.1" "$HERE/openssl11-shim.c" \
    -Wl,--no-as-needed /usr/lib/x86_64-linux-gnu/libssl.so.3 /usr/lib/x86_64-linux-gnu/libcrypto.so.3 \
    -Wl,-soname,libssl.so.1.1
fi
export LD_LIBRARY_PATH="$FAKESSL${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"

if [ ! -x "$DOTNET" ]; then
  echo "หา dotnet ไม่พบที่ $DOTNET" >&2
  echo "ติดตั้งด้วย: pip install --break-system-packages dotnetcore2" >&2
  exit 1
fi
if [ ! -e "$CSC" ]; then
  echo "หา Roslyn csc ไม่พบที่ $CSC" >&2
  echo "ดึงมาไว้ใน /tmp ด้วย:" >&2
  echo "  cd /tmp && npm pack dotnet-sdk-2.0.0-linux && mkdir -p roslroot && tar xzf dotnet-sdk-2.0.0-linux-*.tgz -C roslroot package/sdk/2.0.0/Roslyn" >&2
  echo "  mkdir -p /tmp/rosl && cp -r /tmp/roslroot/package/sdk/2.0.0/Roslyn/. /tmp/rosl/" >&2
  echo "  (ต้อง cp -r ทั้งโฟลเดอร์ เพราะ csc ต้องใช้ runtimes/ ไปด้วย ไม่งั้นฟ้อง missing dependency)" >&2
  exit 1
fi

rm -rf "$OUT/src"
mkdir -p "$OUT/src"
# คอมไพเลอร์รุ่นนี้รู้จัก C# 7.1 แต่โค้ดใช้ readonly struct (C# 7.2) จึงคัดลอกซอร์สมาแก้เฉพาะตรงนั้น
python3 - "$ROOT" "$OUT/src" <<'PYTHON'
import os, re, sys
root, out = sys.argv[1], sys.argv[2]
groups = {
    "Core": ["Assets/HollowChoir/Core"],
    "Game": ["Assets/HollowChoir/Game"],
    "Tests": ["Assets/HollowChoir/Tests/EditMode", "Tools/testhost/Runner.cs"],
    "Shim": ["Tools/testhost/UnityEngine.cs", "Tools/testhost/UnityEditor.cs", "Tools/testhost/JsonUtility.cs", "Tools/testhost/NUnit.cs"],
}
for group, bases in groups.items():
    target_folder = os.path.join(out, group)
    os.makedirs(target_folder, exist_ok=True)
    for base in bases:
        full = os.path.join(root, base)
        sources = []
        if os.path.isdir(full):
            for folder, _, files in os.walk(full):
                sources += [os.path.join(folder, name) for name in files if name.endswith(".cs")]
        elif os.path.isfile(full):
            sources = [full]
        else:
            raise SystemExit("nothing to compile at " + base)
        for source in sources:
            text = open(source, encoding="utf-8-sig").read()
            if group == "Shim":   # ไฟล์ shim มี operator == (Vector4 ...) จึงห้ามแก้ข้อความข้างใน
                open(os.path.join(target_folder, os.path.relpath(source, root).replace(os.sep, "_").replace("/", "_")), "w", encoding="utf-8").write(text)
                continue
            text = text.replace("readonly struct", "struct")
            # ValueTuple ของ .NET Core ชุดนี้ไม่มีตัวเทียบ == แบบที่ Unity มี จึงเขียนใหม่ให้เรียก Equals แทน
            text = re.sub(r"([A-Za-z_][A-Za-z0-9_]*(?:\.[A-Za-z_][A-Za-z0-9_]*)*)\s*(!=|==)\s*\(([^()]*,[^()]*)\)",
                           lambda m: ("!" if m.group(2) == "!=" else "") + "object.Equals(" + m.group(1) + ", (" + m.group(3) + "))", text)
            unique = os.path.relpath(source, root).replace(os.sep, "_").replace("/", "_")
            open(os.path.join(target_folder, unique), "w", encoding="utf-8").write(text)
PYTHON

export DOTNET_ROOT DOTNET_ROLL_FORWARD=LatestMajor

R=""
for dll in System.Runtime System.Private.CoreLib System.Console System.Collections System.Linq System.Linq.Expressions \
           System.Runtime.Extensions System.IO.FileSystem System.Threading System.Threading.Tasks System.Text.RegularExpressions \
           System.Collections.Concurrent System.Threading.Tasks.Parallel System.ObjectModel System.ComponentModel.Primitives \
           System.Diagnostics.Debug System.Diagnostics.Process System.Globalization System.Private.Uri \
           System.Runtime.InteropServices.RuntimeInformation netstandard; do
  R="$R -r:$REFS_DIR/$dll.dll"
done
FLAGS="-nologo -nostdlib+ -noconfig -langversion:7.1 -nowarn:CS0649,CS0414,CS0169,CS0436"

# ลำดับนี้คือลำดับเดียวกับที่ Unity ผูก assembly ให้
"$DOTNET" "$CSC" $FLAGS -target:library -out:"$OUT/HollowChoir.Shim.dll" $R "$OUT"/src/Shim/*.cs
"$DOTNET" "$CSC" $FLAGS -target:library -out:"$OUT/HollowChoir.Core.dll" $R -r:"$OUT/HollowChoir.Shim.dll" "$OUT"/src/Core/*.cs
"$DOTNET" "$CSC" $FLAGS -target:library -out:"$OUT/HollowChoir.Game.dll" $R \
  -r:"$OUT/HollowChoir.Shim.dll" -r:"$OUT/HollowChoir.Core.dll" "$OUT"/src/Game/*.cs
"$DOTNET" "$CSC" $FLAGS -target:exe -main:HollowChoir.TestHost.Runner -out:"$OUT/HollowChoir.Tests.EditMode.exe" $R \
  -r:"$OUT/HollowChoir.Shim.dll" -r:"$OUT/HollowChoir.Core.dll" -r:"$OUT/HollowChoir.Game.dll" \
  "$OUT"/src/Tests/*.cs

cp "$HERE/testhost.runtimeconfig.json" "$OUT/HollowChoir.Tests.EditMode.runtimeconfig.json"
"$DOTNET" "$OUT/HollowChoir.Tests.EditMode.exe" "$ROOT" "${1:-}"
