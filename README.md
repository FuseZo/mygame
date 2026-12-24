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
| 4. โหลดและวาด chunk ตัวละครเดินได้ กล้อง isometric | ใช้งานได้ใน Unity |
| 5. ขุด สร้าง และเซฟ | เขียนแล้ว รอทดสอบใน Unity |
| 6. ฟาร์ม | ยังไม่เริ่ม |

## ทดสอบอัตโนมัติ
Window > General > Test Runner > EditMode > Run All (79 ข้อ)

## เล่นในแผนที่ใต้ดิน
เปิดฉาก `Assets/HollowChoir/Scenes/Underground.unity` แล้วกด Play

| ปุ่ม | ทำอะไร |
|---|---|
| WASD หรือลูกศร | เดิน |
| คลิกซ้ายค้าง | ขุดช่องที่เล็ง เลื่อนเมาส์ไปช่องอื่นได้โดยไม่ต้องปล่อย |
| 1, 2 | เลือกกำแพงหิน หรือทางหิน |
| คลิกขวา | วางสิ่งที่เลือก |

![ภาพจำลองของฉากใต้ดิน](docs/underground-play.png)

ภาพนี้วาดนอก Unity จาก mesh ชุดเดียวกับในเกม รูปทรงและสีทั้งหมดเป็นของชั่วคราว

- **เดินผ่านไม่ได้:** หิน น้ำ และวัตถุทึบ (ใส่ `"solid": true` ใน `underground_tiles.json`) วัตถุทึบวางบนทางไปบอสหรือลานบอสไม่ได้
- **กำแพงที่บังตัวละคร** จะโปร่งเป็นวงรอบตัว
- **กรอบขาว** คือช่องที่เมาส์ชี้ กรอบเทาคือไกลเกินเอื้อม
- **ขุดได้:** หิน แร่ วัตถุ และสิ่งที่สร้างไว้ (ได้ของคืนครบ) วัตถุหลายช่องหายไปทั้งชิ้น
- **สร้างได้:** กำแพงหินบนพื้น และทางหินบนน้ำ ใช้หินอย่างละ 1 ก้อน

![ห้องที่สร้างด้วยกำแพงหิน กำลังขุดกำแพงออกหนึ่งช่อง](docs/underground-dig.png)

**ปรับค่า:** เลือก GameObject ชื่อ Underground แล้วแก้ใน Inspector ก่อนกด Play

| ค่า | ความหมาย |
|---|---|
| World Seed | โลกใบไหน |
| Walk Speed | ความเร็วเดิน หน่วยเป็นช่องต่อวินาที |
| Camera Size | ยิ่งมากยิ่งเห็นกว้าง |
| Load Radius | โหลดรอบตัวละครกี่ chunk ถ้าเพิ่ม Camera Size แล้วเห็นขอบดำ ให้เพิ่มค่านี้ |
| Show Info | แสดงข้อมูลมุมซ้ายบน |

**ดู ERROR:** เปลี่ยน Tag ของ Main Camera เป็น Untagged แล้วกด Play (อย่าบันทึกฉาก)

## ปรับการขุดและสร้าง
แก้ `Assets/StreamingAssets/Config/digging.json` แล้วกด Play ใหม่ ไฟล์นี้ไม่ทำให้แผนที่เปลี่ยน

| ค่า | ความหมาย |
|---|---|
| `reach` | ระยะเอื้อม หน่วยเป็นช่อง วัดถึงขอบที่ใกล้ที่สุด |
| `dig` | เวลาขุด (วินาที) และของที่ได้ ต้องมีครบทั้ง `rock` แร่ทุกชนิด และวัตถุทุกชิ้น |
| `blocks` | สิ่งที่สร้างได้: `on` = วางบน `floor` หรือ `water`, `solid` = เป็นกำแพง, `cost` = จำนวนที่ใช้ |

อย่าลบหรือเปลี่ยน `id` ใน `blocks` ที่มีผู้เล่นสร้างไว้แล้ว เซฟนั้นจะเปิดไม่ได้

## เซฟ
เซฟให้เองทุก 60 วินาทีและตอนออกจาก Play เปิดโฟลเดอร์ได้จากเมนู Hollow Choir > Save > Open save folder

- หนึ่งไฟล์ต่อหนึ่ง World Seed เก็บเฉพาะช่องที่ขุดหรือสร้าง ของที่มี และตำแหน่งผู้เล่น
- **เริ่มโลกเดิมใหม่:** หยุด Play แล้วลบไฟล์ `underground_<seed>.json`
- **เซฟเสีย:** เกมจะไม่เริ่มและไม่เขียนทับไฟล์นั้น ให้ลบคำว่า `.bak` ท้ายชื่อไฟล์สำรองมาใช้แทน
- **แก้ไฟล์แผนที่หลังเซฟ:** ยังเล่นต่อได้ แต่ log จะเตือน เพราะรอบ ๆ ที่ขุดไว้อาจเปลี่ยน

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

แผนที่ตั้งต้นขึ้นกับ seed และสองไฟล์นี้เท่านั้น การแก้ไฟล์จึงทำให้โลกเดิมเปลี่ยนไปด้วย

**ใช้ในโค้ด**
```csharp
if (!UndergroundLoader.TryCreateGround(seed, out EditedUnderground ground, out _)) return; // log สาเหตุไว้แล้ว

UndergroundChunk chunk = ground.World.GenerateChunk(new ChunkCoord(0, 0)); // แผนที่ตั้งต้น เรียกจากหลาย thread ได้
GroundTile[] tiles = ground.Apply(chunk);                                  // รวมที่ผู้เล่นขุดและสร้างแล้ว
bool canWalk = tiles[y * chunkSize + x].Walkable;
```
ระบบอื่นต้องใช้ `GroundTile` เสมอ ถ้าอ่าน `UndergroundChunk` ตรง ๆ จะไม่เห็นสิ่งที่ผู้เล่นเปลี่ยน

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
