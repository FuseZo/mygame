# ชุดทดสอบนอก Unity

คอมไพล์โค้ดทั้งเกม (Core + Game + Tests) แล้วรันเทสต์ชุดเดียวกับ Test Runner ใน Unity โดยไม่ต้องเปิด Unity
ใช้ตอนแก้โค้ดในเครื่องที่ไม่มี Unity เช่นเครื่องของ agent

## วิธีใช้

    ./Tools/testhost/build.sh                 # รันทั้งหมด
    ./Tools/testhost/build.sh SurfaceTests    # เฉพาะคลาสที่มีชื่อนี้

ผลลัพธ์หน้าตาเหมือนของ Unity: `Passed! - Failed: 0, Passed: 108, Total: 108`

## ต้องมีอะไรบ้าง

| อย่าง | ที่มา |
|---|---|
| `csc.exe` ของ Roslyn | มากับ .NET SDK ในแพ็กเกจ npm ชื่อ `dotnet-sdk-2.0.0-linux` (แตกไฟล์แล้วใช้ `sdk/2.0.0/Roslyn/`) |
| .NET Core 3.1 runtime | `pip install dotnetcore2` |
| ไลบรารี OpenSSL 1.1 | .NET Core 3.1 หา `libssl.so.1.1` ตอนเริ่มทำงาน แต่เครื่องรุ่นใหม่มี OpenSSL 3 จึงต้องมี shim (ดูข้างล่าง) |

ตัวแปรที่ build.sh อ่าน: `CSC`, `DOTNET_ROOT`, `LD_LIBRARY_PATH`

## shim OpenSSL (ทำไมต้องมี)

.NET Core 3.1 เรียก API ของ OpenSSL 1.1 ซึ่งถูกเปลี่ยนชื่อหรือถอดออกใน OpenSSL 3 บน Debian 12
จึงต้องคอมไพล์ shim สั้น ๆ แล้วชี้ `LD_LIBRARY_PATH` ไปที่นั่น

    mkdir -p /tmp/fakessl && cd /tmp/fakessl
    # shim.c: ส่งต่อ EVP_MD_size ฯลฯ ไปยังของจริงใน libcrypto.so.3 และใส่สัญลักษณ์ที่ถูกถอดออกเป็นตัวเปล่า
    gcc -shared -fPIC -o libcrypto.so.1.1 shim.c -Wl,--no-as-needed /usr/lib/x86_64-linux-gnu/libcrypto.so.3 -Wl,-soname,libcrypto.so.1.1
    gcc -shared -fPIC -o libssl.so.1.1  shim.c -Wl,--no-as-needed /usr/lib/x86_64-linux-gnu/libssl.so.3 /usr/lib/x86_64-linux-gnu/libcrypto.so.3 -Wl,-soname,libssl.so.1.1
    LD_LIBRARY_PATH=/tmp/fakessl ./Tools/testhost/build.sh

## อะไรที่จำลองไว้ ไม่ได้ทดสอบจริง

| ไฟล์ | จำลองอะไร |
|---|---|
| `UnityEngine.cs` | คณิตศาสตร์ (Vector3, Quaternion, Mathf) คิดเองให้ตรงกับของจริง ส่วน GameObject/Mesh/Camera/Input/GUI เป็นโครงเปล่า ๆ ที่จำค่าไว้ให้เทสต์อ่านได้ |
| `JsonUtility.cs` | ตัวอ่านและเขียน JSON ของตัวเอง อ่านเฉพาะ field public แบบที่ JsonUtility ทำ |
| `UnityEditor.cs` | `OpenPreviewScene` อ่านไฟล์ `.unity` เป็นข้อความจริง จึงยังจับได้ถ้าฉากเสีย แต่ `ShaderUtil` ไม่ได้คอมไพล์ shader จริง |
| `NUnit.cs` | `Assert.That` กับ constraint เท่าที่เทสต์ในโปรเจกต์นี้ใช้ |

**แปลว่า:** เทสต์ที่ผ่านที่นี่ยังต้องรันใน Unity อีกรอบ โดยเฉพาะ `Shaders_Compile` และ `Atlas_IsImportedAsSharpPixelArt`
ที่นี่ผ่านเพราะ shim ตอบให้ ไม่ได้พิสูจน์ว่า shader คอมไพล์ได้จริง

## ทำไมต้องแก้ซอร์สก่อนคอมไพล์

คอมไพเลอร์รุ่นนี้รู้จัก C# 7.1 แต่โค้ดในเกมใช้ `readonly struct` (C# 7.2) และเทียบ `ValueTuple` ด้วย `==`
ซึ่ง .NET Core ชุดนี้ไม่มีให้ build.sh จึงคัดลอกซอร์สไปที่ `/tmp` แล้วแก้สองจุดนั้น เฉพาะสำเนาที่ใช้ทดสอบ
**ไม่ได้แตะไฟล์จริงใน Assets** — ใน Unity คอมไพล์ด้วย C# 9 ตามปกติ

## ทำไม build.sh ต้องคอมไพล์แยก assembly (รอบที่ 11)

เดิม build.sh รวม Core + Game + Tests เป็น assembly เดียว จึงมองไม่เห็นปัญหาที่ Unity เห็น
เคสจริงคือ `GroundDropArt` (ชั้น `HollowChoir.Game`) เป็น `internal` แล้วเทสต์เรียกใช้ —
ที่เครื่องนี้ผ่านหมด 323 ข้อ แต่ Unity แยก assembly ตามไฟล์ `*.asmdef` จึงฟ้อง

    error CS0122: 'GroundDropArt' is inaccessible due to its protection level

ตอนนี้ build.sh คอมไพล์ตามลำดับเดียวกับ Unity

| ลำดับ | OUTPUT | แหล่งที่มา | อ้างถึง |
|---|---|---|---|
| 1 | `HollowChoir.Shim.dll` | `Tools/testhost/UnityEngine.cs`, `UnityEditor.cs`, `JsonUtility.cs`, `NUnit.cs` | .NET Core |
| 2 | `HollowChoir.Core.dll` | `Assets/HollowChoir/Core` | shim |
| 3 | `HollowChoir.Game.dll` | `Assets/HollowChoir/Game` | shim, Core |
| 4 | `HollowChoir.Tests.EditMode.exe` | `Assets/HollowChoir/Tests/EditMode` + `Runner.cs` | shim, Core, Game |

- **ชื่อไฟล์ผลลัพธ์ต้องตรงกับชื่อ asmdef** เพราะ `Assets/HollowChoir/Core/AssemblyInfo.cs` อนุญาต internal ไว้เฉพาะ
  `InternalsVisibleTo("HollowChoir.Tests.EditMode")` ถ้าเปลี่ยนชื่อไฟล์ ไล่ `GameLog.Clock`, `Farm.Save`,
  `SurfaceMap.FollowsRules` จะหายทั้งชุด
- **shim ไม่ถูกแก้ข้อความ** เพราะมี `operator == (Vector4, Vector4)` ที่ Regex แก้ ValueTuple ทำพัง
- namespace ว่างใน shim (`UnityEditor.Rendering`, `UnityEngine.SceneManagement`) ต้องมี type สาธารณะอย่างน้อยหนึ่งตัว
  ไม่งั้น `using` ของเทสต์จะไม่เห็น namespace เมื่อมันอยู่คนละ assembly (CS0234)
- `ScriptType()` ใน shim ไล่ทุก assembly ที่โหลดอยู่ เพราะชนิดของ `HollowGame` ไม่ได้อยู่ assembly เดียวกับ shim อีกแล้ว

ถ้าจะเพิ่ม assembly ใหม่ (เช่นแยกระบบเอนทิตีออกจาก Game) ให้เพิ่มบรรทัดใน `groups` ของ build.sh แล้วคอมไพล์ต่อลำดับ
