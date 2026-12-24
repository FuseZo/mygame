# The Hollow Choir

ดีไซน์และกฎของโปรเจกต์อยู่ใน [hollow-choir-world-and-agent-prompt.md](hollow-choir-world-and-agent-prompt.md)

## เปิดโปรเจกต์
1. ติดตั้ง Unity **6000.3.31f1** (6.3 LTS) ผ่าน Unity Hub
2. ใน Unity Hub เลือก Add > Add project from disk แล้วเลือกโฟลเดอร์นี้
3. เปิดครั้งแรก Unity จะสร้างไฟล์ใน `ProjectSettings/` เพิ่ม ให้ commit ไฟล์เหล่านั้นด้วย

## ความคืบหน้า
| ขั้น | สถานะ |
|---|---|
| 1. Logger | ใช้งานได้ใน Unity |
| 2. Perlin | ผ่านเทสต์ใน Unity |
| 3. WFC และเส้นทางไปถึงบอส | ผ่านเทสต์ใน Unity |
| 4. โหลดและวาด chunk ตัวละครเดินได้ กล้อง isometric | เขียนแล้ว รอทดสอบใน Unity |
| 5. ขุดและสร้าง | ยังไม่เริ่ม |

## ทดสอบอัตโนมัติ
Window > General > Test Runner > EditMode > Run All (62 ข้อ)

## เดินในแผนที่ใต้ดิน
เปิดฉาก `Assets/HollowChoir/Scenes/Underground.unity` แล้วกด Play เดินด้วย WASD หรือลูกศร

![ภาพจำลองของฉากใต้ดิน](docs/underground-play.png)

ภาพนี้วาดนอก Unity จาก mesh ชุดเดียวกับในเกม รูปทรงและสีทั้งหมดเป็นของชั่วคราว

- **เดินผ่านไม่ได้:** หิน น้ำ และวัตถุทึบ (ใส่ `"solid": true` ใน `underground_tiles.json`) วัตถุทึบวางบนทางไปบอสหรือลานบอสไม่ได้
- **กำแพงที่บังตัวละคร** จะโปร่งเป็นวงรอบตัว
- **กรอบขาว** คือช่องที่เมาส์ชี้ ใช้เลือกช่องขุดในขั้นถัดไป

**ปรับค่า:** เลือก GameObject ชื่อ Underground แล้วแก้ใน Inspector ก่อนกด Play

| ค่า | ความหมาย |
|---|---|
| World Seed | โลกใบไหน |
| Walk Speed | ความเร็วเดิน หน่วยเป็นช่องต่อวินาที |
| Camera Size | ยิ่งมากยิ่งเห็นกว้าง |
| Load Radius | โหลดรอบตัวละครกี่ chunk ถ้าเพิ่ม Camera Size แล้วเห็นขอบดำ ให้เพิ่มค่านี้ |
| Show Info | แสดงข้อมูลมุมซ้ายบน |

**ดู ERROR:** เปลี่ยน Tag ของ Main Camera เป็น Untagged แล้วกด Play (อย่าบันทึกฉาก)

## แผนที่ใต้ดิน
สร้างจาก seed เป็น 3 ขั้น: **Perlin** กำหนดเขต ไบโอม หิน น้ำ แร่ → **เส้นทาง** เปิดทางจากศูนย์กลางถึงลานบอสทุกตัว → **WFC** วางไทล์ละเอียด

**ดูแผนที่:** เมนู Hollow Choir > World > Underground preview แล้วกด Generate (ไม่ต้องกด Play)

![แผนที่ใต้ดินทั้งใบจาก seed 20261223](docs/underground-preview.png)

สีเข้ม = หิน, สีอ่อน = พื้นว่าง, น้ำเงิน = น้ำ, จุดสว่าง = แร่, เส้นครีม = ทางไปบอส, วงแดง = ลานบอส (สีใช้ดูใน Editor เท่านั้น)

**ดูไทล์ WFC:** ใส่ Chunk ตามตำแหน่งบอสที่แสดงในหน้าต่าง แล้วกด Show tiles at this chunk

![ไทล์ WFC รอบลานบอส gate_warden](docs/underground-tiles.png)

เส้นขาว = แนวที่ต่อกัน (ราก ราง ถนน), กรอบเหลือง = วัตถุหลายช่อง เช่น ซากรถถัง, จุดเหลือง = ของตกแต่ง บรรทัด `Joints that break the rules` ต้องเป็น 0 เสมอ

**ดู ERROR:** ใส่ Chunk เป็น (99, 0) ซึ่งอยู่นอกโลก

**ปรับแผนที่:** แก้ไฟล์ใน `Assets/StreamingAssets/Config/` แล้วกด Generate ใหม่

| ไฟล์ | ค่า | ความหมาย |
|---|---|---|
| `underground.json` | `rock`, `water`, `amount` | สัดส่วนพื้นที่ เช่น 0.65 = ประมาณ 65% |
| | `bosses` | เขต ไบโอม ระยะจากศูนย์กลาง และขนาดลานของบอสแต่ละตัว |
| | `route` | ความกว้างของทาง และค่าที่ทำให้ทางเลี่ยงหินหรือน้ำ |
| `underground_tiles.json` | `on`, `biomes` | ไทล์นี้วางบนพื้นแบบไหน ในไบโอมไหน |
| | `edges` | ชื่อขอบ เหนือ ตะวันออก ใต้ ตะวันตก ชื่อเดียวกันต่อกันได้ |
| | `weight` | ยิ่งมากยิ่งพบบ่อย |

แผนที่ขึ้นกับ seed และสองไฟล์นี้เท่านั้น การแก้ไฟล์จึงทำให้โลกเดิมเปลี่ยนไปด้วย

**ใช้ในโค้ด**
```csharp
if (!UndergroundLoader.TryCreateWorld(seed, out UndergroundWorld world)) return; // log สาเหตุไว้แล้ว

UndergroundChunk chunk = world.GenerateChunk(new ChunkCoord(0, 0)); // เรียกจากหลาย thread ได้
MacroTile ground = chunk.Macro[y * chunkSize + x];                  // พื้น ไบโอม แร่
TileVariant tile = world.Tiles[chunk.Tiles[y * chunkSize + x]];     // ไทล์ละเอียดและทิศที่หมุน
```

## Logger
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
