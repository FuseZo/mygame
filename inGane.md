# The Sundered Crusade — In-game Report

## 1. คำอธิบาย

**The Sundered Crusade** เป็น playable prototype แบบ 2D pixel isometric ที่พัฒนาด้วย **Unity 6.3 / C#** โปรเจกต์ปัจจุบันระบุ Editor version `6000.3.31f1`

Milestone 1 baseline ได้ปิดงานและผู้ใช้ยอมรับ draft cardinal art ไว้ก่อนแล้ว การอัปเดตปัจจุบันแทนที่ world generation เดิมด้วย **Perlin + Wave Function Collapse (WFC)**:

- แผนที่ deterministic **64×64** และ seed ที่ปรับได้
- Perlin สร้าง terrain/layout weights ส่วน WFC สร้างการ collapse, adjacency propagation และ world layout/POI
- **120 trees + 80 rocks + 40 ore = 240 regular nodes** พร้อม **หนึ่ง altar/landmark**
- Altar เป็น sprite, collision และ isometric depth sorting เท่านั้น **ไม่มี fuel หรือ refill mechanic**
- Camera ติดตาม Elias และยังคงการเคลื่อนที่พร้อมกัน 8 ทิศ relative กับหน้าจอ รวมถึง opposite-key cancellation

ขอบเขตที่ยังไม่ได้ทำ: darkness/lantern fuel, gathering/respawning, inventory, combat, NPCs และ house/village gameplay

## 2. ผลลัพธ์

- โค้ด generation, layout, altar definition, draft altar sprite, camera follow และ diagnostics ถูกเพิ่มใน workspace แล้ว
- `python3 tools/validate_project.py` ผ่าน: 41 tiles, 18 decals, 11 node/landmark sprites (10 existing node sprites + 1 altar draft), 48 Elias frames และ resource/GUID checks
- การตรวจสอบ config ยืนยัน **64×64**, spawn `(31.5, 31.5)`, **120/80/40 regular nodes + 1 altar** และ tile size 64×32
- Python compilation, C# tree-sitter parsing และ `git diff --check` ผ่านในการตรวจครั้งนี้
- การทดสอบ Unity Compile/Play mode ยังไม่ได้รันใน sandbox; ข้อผิดพลาด local package resolution `com.unity.modules.sprite@1.0.0 cannot be found` ยังคง unresolved
- จากการทดสอบของผู้ใช้ก่อนหน้า: ระบบ 8 ทิศ, diagonal, opposite-key cancellation, collision/depth และ F2 self-test ของ baseline ใช้ได้ และผู้ใช้ยอมรับ draft N/E/S/W placeholder ไว้ก่อน

> ผลการตรวจ structural/parser ไม่ใช่การยืนยันว่า WFC ทำงานใน Unity Play mode แล้ว การทดสอบจริงยังต้องทำใน Unity Editor

## 3. ระบบที่ทำแล้ว

### Perlin + WFC terrain

- `MapGenerator` ใช้ seeded `Mathf.PerlinNoise` เพื่อคำนวณ weight ของ Ash/Grass/Rock ไม่กำหนด terrain โดยตรงจาก threshold เดิม
- `WfcSolver` ทำให้ cell เป็น singleton, propagates compatibility masks และเลือก observation แบบ deterministic
- มี deterministic retry และ relaxed-adjacency fallback สำหรับ terrain attempt ที่ขัดแยงกัน
- Terrain transitions, variants และ decals ยังคงใช้ art และ seeded rendering เดิม

### WFC layout, nodes และ altar

- `NodePlacer` ใช้ WFC symbols สำหรับ Open/Tree/Rock/Ore/Altar และใช้ terrain + Perlin weights เป็นแรงโน้มถ่วงของ layout
- Exact quotas ถูกบังคับก่อน register collision: **120 Tree, 80 Rock, 40 Ore**, และ **1 Altar**
- Poisson-disk-style exclusion zones รักษาระยะระหว่าง objects และกันพื้นที่ spawn/border
- Altar มี `Altar.asset`, draft sprite `Art/Nodes/altar_placeholder.png` และใช้ `WorldNode`/`WorldCollision` เดิมสำหรับ sprite anchoring, collision และ depth sorting
- ไม่มีระบบ fuel/refill ถูกผูกกับ altar

### การเคลื่อนที่ กล้อง และ diagnostics

| Input | การทำงาน |
| --- | --- |
| `W` / Up | เคลื่อนขึ้นบนหน้าจอ |
| `D` / Right | เคลื่อนขวาบนหน้าจอ |
| `S` / Down | เคลื่อนลงบนหน้าจอ |
| `A` / Left | เคลื่อนซ้ายบนหน้าจอ |
| `W` + `A` | เคลื่อนขึ้น-ซ้าย |
| `W` + `D` | เคลื่อนขึ้น-ขวา |
| `S` + `A` | เคลื่อนลง-ซ้าย |
| `S` + `D` | เคลื่อนลง-ขวา |
| `A` + `D` หรือ `W` + `S` | ปุ่มตรงข้ามยกเลิกกัน ไม่เคลื่อนที่ |

- รองรับ simultaneous input และ arrow-key aliases
- Normalize world vector เพื่อให้ diagonal movement มีความเร็วเท่ากับ cardinal movement
- Orthographic camera following ถูกเรียกใน `LateUpdate`
- HUD แสดง seed, map size, regular-node count, altar count, player grid และ current facing direction
- `F1` Toggle verbose logging; `F2` ตรวจ cell count, directions, spawn, exact counts, bounds, spacing, collision registration และ camera follow

## 4. รูปภาพ ingame

### Historical Unity Play mode capture — Milestone 1 baseline

![Historical Unity Play mode — 20×20 baseline map, nodes and eight-direction HUD](docs/images/in-game-01-map.png)

### Historical F2 self-test capture — Milestone 1 baseline

![Historical Unity Console — baseline SELF-TEST PASS with 48 nodes](docs/images/in-game-02-selftest.png)

*ภาพทั้งสองเป็น actual Play mode captures ที่ผู้ใช้แนบจาก baseline 20×20/48 nodes ไม่ใช่ capture ของ WFC update ใหม่ Agent ไม่ได้รัน Unity Editor ใน sandbox และยังไม่มี new WFC Play mode screenshot*
