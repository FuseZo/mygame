#!/usr/bin/env bash
# ติดตั้งเครื่องมือที่ Tools/testhost/build.sh ต้องใช้ ลงใน /tmp (sandbox ที่ถูกสร้างใหม่จะเสียของเหล่านี้)
# ใช้: ./Tools/testhost/setup.sh
set -euo pipefail

DOTNET_ROOT="${DOTNET_ROOT:-/usr/local/lib/python3.11/dist-packages/dotnetcore2/bin}"
ROSL="${ROSL:-/tmp/rosl}"

if [ ! -x "$DOTNET_ROOT/dotnet" ]; then
  echo "ติดตั้ง .NET Core runtime ผ่าน pip (dotnetcore2) ..."
  pip install --break-system-packages dotnetcore2
else
  echo "พบ dotnet แล้วที่ $DOTNET_ROOT/dotnet"
fi

if [ ! -e "$ROSL/csc.exe" ]; then
  echo "ดึง Roslyn csc จากแพ็กเกจ npm dotnet-sdk-2.0.0-linux (~130MB) ..."
  mkdir -p /tmp/roslfetch "$ROSL"
  (cd /tmp/roslfetch && npm pack dotnet-sdk-2.0.0-linux --silent >/dev/null)
  rm -rf /tmp/roslfetch/root && mkdir -p /tmp/roslfetch/root
  tar xzf /tmp/roslfetch/dotnet-sdk-2.0.0-linux-*.tgz -C /tmp/roslfetch/root package/sdk/2.0.0/Roslyn
  # ต้องคัดลอกทั้งโฟลเดอร์ เพราะ csc.exe อ่าน dependencies จาก runtimes/ ข้าง ๆ ตัวมันเอง
  cp -r /tmp/roslfetch/root/package/sdk/2.0.0/Roslyn/. "$ROSL/"
else
  echo "พบ Roslyn แล้วที่ $ROSL/csc.exe"
fi

# shim OpenSSL 3 -> 1.1 ไม่ต้องติดตั้งตรงนี้ build.sh จะคอมไพล์ Tools/testhost/openssl11-shim.c เอง
echo "เสร็จแล้ว รัน: ./Tools/testhost/build.sh   (build.sh จะสร้าง /tmp/fakessl ให้เองถ้ายังไม่มี)"
