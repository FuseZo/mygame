# The Sundered Crusade — Milestone 1 In-game Report

## 1. คำอธิบาย

**The Sundered Crusade — Milestone 1, steps 1–3** เป็น playable prototype แบบ 2D pixel isometric ที่พัฒนาด้วย **Unity 6.3 / C#** โปรเจกต์ปัจจุบันระบุ Editor version `6000.3.31f1`

เป้าหมายของ Milestone 1 คือสร้างแผนที่ Ashlands ขนาด 20×20 จาก seed, วาง trees/rocks/ore อย่าง deterministic, จัดการ collision และ isometric depth sorting รวมถึงให้ Elias เคลื่อนที่และแสดง animation ได้ตามทิศทางบนหน้าจอ

ขอบเขตที่ยังไม่ได้ทำใน Milestone 1: darkness/lantern fuel, gathering/respawning, inventory, combat, NPCs และ house/village gameplay

## 2. ผลลัพธ์

- ผู้ใช้รายงานว่าผลการทดสอบใน Unity **ใช้ได้**
- ผู้ใช้ยืนยันยอมรับ draft N/E/S/W placeholder ไว้ก่อน และเลือกปิด Milestone 1
- Structural/asset validation ผ่าน: 41 tiles, 18 decals, 10 node sprites และ 48 Elias frames พร้อมตรวจ resource paths, Unity GUIDs, script metadata และ configuration แล้ว
- จาก `in-game-02-selftest.png`: World ถูกสร้างด้วย **400 cells และ 48 nodes**
- จาก screenshot เดียวกัน: F2 รายงาน **`SELF-TEST PASS: 0 error(s), 48 nodes`**
- Screenshot input logging แสดงการรับ input `W`, `D`, `S` และ `A`
- การทดสอบ Unity ในครั้งนี้เป็นการทดสอบของผู้ใช้; agent ไม่ได้รัน Unity Editor ใน sandbox

> หมายเหตุ: ภาพในส่วน 4 เป็นการ crop จาก screenshot Unity play-test ที่ผู้ใช้แนบ ไม่ใช่ capture จาก build ปัจจุบันที่ agent รันเอง ใช้เป็นหลักฐานของ map/nodes/self-test/input logging และไม่ได้ใช้เป็นหลักฐานว่า HUD ปัจจุบันแสดง controls 8 ทิศแล้ว

## 3. ระบบที่ทำแล้ว

### แผนที่และ nodes

- Seeded 20×20 isometric map ด้วย Perlin-noise regions, terrain transitions และ decals
- การ regeneration ด้วยปุ่ม `R` ใช้ seed เดิมทำให้ได้ layout เดิม
- Trees, rocks และ ore วางด้วย deterministic Poisson-disk sampling
- Default node data: 24 trees + 16 rocks + 8 ore = **48 nodes**
- Continuous player collision, map boundaries และ isometric depth sorting

### การเคลื่อนที่และการควบคุม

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
- HUD แสดง seed, map size, node count, player grid และ current facing direction

### Elias sprites และ diagnostics

- Elias มี **8 logical direction sets / 48 frames** ที่ขนาด 48×64
- สี่ supplied sets ใช้สำหรับ diagonal directions; N/E/S/W ใช้ draft placeholder frames ที่มี magenta corner tag และ palette flag `placeholder: 1`
- Point filtering และ mipmaps disabled
- `F1` Toggle verbose logging; `F2` Run diagnostics/self-test

## 4. รูปภาพ ingame

### แผนที่และ nodes

![Cropped Unity Game view — isometric map, trees, rocks and ore](docs/images/in-game-01-map.png)

### F2 self-test

![Cropped Unity Console — SELF-TEST PASS with 0 errors and 48 nodes](docs/images/in-game-02-selftest.png)

### Input logging

![Cropped Unity Console — W, D, S and A input logging](docs/images/in-game-03-input.png)

*Images are cropped from Unity play-test captures supplied by the user. They are evidence of the tested map, nodes, diagnostics and input logging, not new captures from the current build.*
