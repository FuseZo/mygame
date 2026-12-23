# The Hollow Choir

ดีไซน์และกฎของโปรเจกต์อยู่ใน [hollow-choir-world-and-agent-prompt.md](hollow-choir-world-and-agent-prompt.md)

## เปิดโปรเจกต์
1. ติดตั้ง Unity **6000.3.31f1** (6.3 LTS) ผ่าน Unity Hub
2. ใน Unity Hub เลือก Add > Add project from disk แล้วเลือกโฟลเดอร์นี้
3. เปิดครั้งแรก Unity จะสร้างไฟล์ใน `ProjectSettings/` เพิ่ม ให้ commit ไฟล์เหล่านั้นด้วย

## ความคืบหน้า
| ขั้น | สถานะ |
|---|---|
| 1. Logger | เขียนแล้ว รอทดสอบใน Unity |
| 2. Perlin | ยังไม่เริ่ม |

## Logger
**ทดสอบอัตโนมัติ:** Window > General > Test Runner > EditMode > Run All

**ทดสอบด้วยมือ:** กด Play แล้วเลือกเมนู Hollow Choir > Log > Write sample logs จากนั้นเลือก Open log folder ตัวอย่างนี้มี ERROR สองรายการโดยตั้งใจ

**ใช้ในโค้ด**
```csharp
static readonly ModuleLog Log = GameLog.For("Digging");

Log.Received("dig", new { x, y, tool }, chunk);        // ทุกครั้งที่รับข้อมูล
Log.Info("Tile broken", new { ore, amount }, chunk);
Log.Error("Dig failed", new { x, y, tool }, ex, chunk); // ต้องส่งค่าที่รับเข้ามาเสมอ
```
ไฟล์ ฟังก์ชัน และเลขบรรทัดเติมให้อัตโนมัติ

**ตั้งค่า:** แก้ `Assets/StreamingAssets/Config/logging.json` แล้วกด Play ใหม่

| ค่า | ความหมาย |
|---|---|
| `defaultLevel` | ระดับต่ำสุดที่บันทึก: DEBUG, INFO, WARN, ERROR |
| `consoleLevel` | ระดับต่ำสุดที่แสดงใน Unity Console |
| `modules` | ระดับแยกตามระบบ เช่น `{ "name": "Digging", "level": "WARN" }` |
| `maxPerSecondPerCallSite` | จำนวน log ต่อวินาทีของโค้ดหนึ่งบรรทัด ส่วนที่เกินจะถูกนับและสรุปให้ |
| `maxFileBytes`, `maxFiles` | ขนาดก่อนขึ้นไฟล์ใหม่ และจำนวนไฟล์ที่เก็บ |

ERROR ปิดไม่ได้ และเวลาใน log เป็น UTC เพื่อเทียบกันข้ามเครื่องใน co-op
