# The Sundered Crusade: World & Agent Prompt

เครื่องหมาย **[เสนอ]** คือข้อเสนอที่ยังไม่ได้ยืนยัน แก้ได้

## ส่วนที่ 1: สรุปเกม

- **แนว:** 2D pixel, isometric, ผจญภัยล่าบอสและเอาชีวิตรอดในความมืด
- **โครงหลัก [เสนอ]:** action survival แบบ Terraria และมีระบบสุสานแบบ Graveyard Keeper เป็นระบบเสริม
- **แกนเกม [เสนอ]:** ไฟคือระยะสำรวจ น้ำมันตะเกียงหมดเมื่อไรก็อันตราย

### โลก
- ปี ค.ศ. 1348 ในปี 1099 นักรบครูเสดเปิดรอยแยกนรก (The Breach) ใต้กรุงเยรูซาเล็ม
- เถ้าถ่านบังอาทิตย์ หมอกคำสาป (Miasma) พา Black Blight ทำให้เสียสติ กลายพันธุ์ หรือเน่า
- 3 ชั้น: Ashlands (ผิวดิน), Catacombs (สุสานใต้ดิน), Hellmouth (ปากนรก)
- กฎ: แสงสร้าง Sanctuary, อาวุธต้องปลุกเสกจึงสู้ปีศาจระดับสูงได้, พื้นที่มืดนานจะถูก Corruption กิน
- ฝ่าย: Iron Church, Order of the Raven, Flagellants, Heretic Legions

### ตัวละครและเรื่อง
- **ตัวเอก:** อดีตเพชฌฆาตของศาสนจักรที่ติดเชื้อ เขาเผาหมู่บ้านจนจบ ชื่อ **เอลิอัส [เสนอ]**
- **ตะเกียง [เสนอ]:** รับจากเด็กหญิงในหมู่บ้านหลังจุดไฟแล้ว ไฟนี้กดอาการติดเชื้อ
- **จุดหักมุม [เสนอ]:** ไฟในตะเกียงมาจากนรก
- **มาร์ธา [เสนอ]:** ช่างตีเหล็ก แม่ของเด็กหญิง ยังไม่รู้ว่าเอลิอัสคือใคร
- **การเปิดความจริง [เสนอ]:** ความทรงจำกลับมาหลังชนะบอสแต่ละตัว
- **ฉากจบ [เสนอ]:** ปิด The Breach / ใช้ไฟต่อ / ให้มาร์ธาตัดสิน

### ระบบ
- **ทรัพยากร:** เก็บจากโหนด ไม่ขุดบล็อก เกิดใหม่แบบสุ่ม มีเส้นขอบไฮไลต์ และอุปกรณ์จำกัดขั้นที่เก็บได้
- **คราฟ:** แบบ Terraria
- **อาวุธ:** เลือกสายได้ ประชิด ธนู ระเบิดและยา คำสวด [เสนอ]
- **Accessories:** 3 ช่อง ปลดได้ถึง 5 และรวมชิ้นได้ [เสนอจำนวนช่อง]
- **มอนสเตอร์:** สไตล์ Terraria หลายชนิด พฤติกรรมต่างกัน ดรอปของคราฟ
- **บอสแรก:** ระฆังที่ยังดัง เสียงของมันดับไฟ
- **หมู่บ้าน:** คือหมู่บ้านที่เขาเผา อาคารหลักมีจุดตายตัว ของรอบๆ วางอิสระ NPC ย้ายเข้ามา
- **บ้าน [เสนอ]:** เดินเข้าได้ หลังคาและผนังหน้าจางหาย

### ขอบเขต V0.1 [เสนอ]
แผนที่ Ashlands, ตะเกียง, เก็บของและคราฟ, ประชิดกับธนู, มอนสเตอร์ 6 ชนิด, บอสระฆัง, accessories 6-8 ชิ้นและสูตรรวม 2 สูตร, แท่นบูชา, โรงตีเหล็กกับมาร์ธา, บ้านตัวเอก

### สถานะงานภาพ
ใช้เป็นภาพชั่วคราวได้: พื้น Batch A v3, ต้นไม้ ตอ ขอนไม้ (Batch B), หินและแร่ชุดใหม่, เอลิอัสเดินทิศ SW
ยังขาด: เอลิอัสทิศอื่นที่แก้แล้ว, บ้าน, มอนสเตอร์, บอส

## ส่วนที่ 2: Master Prompt สำหรับ Coding Agent

```text
You are the programmer for The Sundered Crusade, a 2D pixel isometric
action-survival game (grimdark, year 1348). This document is the
agreed design: follow it and ask before changing it.

ENGINE: Unity 6.3 LTS, C#. Tiles 64x32, characters about 48x64.

CORE FANTASY
Light is safety. The hero, an infected former church executioner,
explores a dark ash land with an oil lantern.

MILESTONE 1 (build in this order, stop after each step)
1. 20x20 map. Terrain regions from Perlin noise, tile transitions,
   decals. Seed is configurable.
2. Trees, rocks and ore placed with Poisson disk sampling.
   Correct isometric depth sorting.
3. Player movement in 8 screen-relative directions (WASD/arrows and paired diagonals), with collision.
4. Darkness and lantern light. Fuel drains, radius shrinks,
   refill at the altar.
5. White outline on nodes in range. Gather, leave stump or rubble,
   respawn later at a random free spot. Tier 2 ore needs a tier 1
   pickaxe.
6. Inventory counter for wood, stone, ore and fuel.
No combat, NPCs or houses in this milestone.

ARCHITECTURE
- Data-driven: items, nodes and (later) monsters and accessories
  are data assets, so new content needs no code changes.
- All tuning values (fuel, radius, respawn time) live in config.
- Keep map generation, lighting, gathering and inventory separate.

LOGGING (required)
- Log every input received and every system action run.
- Every error log must show the file, line number and function.
- Provide a switch to turn verbose logs off.

ART
Use the supplied sprites as base art. Clearly marked placeholders or
original draft sprites may be generated for missing directions. Point
filtering, no smoothing.

REPORTING
After each step: what was built, how to test it, what is not done.
Never claim something works if you have not run it.
```

**ก่อนส่ง:** เช็กบรรทัด `ENGINE` ให้ตรงกับที่จะใช้จริง และแนบไฟล์ภาพที่ผ่านแล้วไปด้วย
