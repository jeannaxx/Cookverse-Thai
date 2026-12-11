# ผัดกะเพราในบ้านไทยใหม่: ระบบเกมผูกกับโมเดลยังไง

อัปเดต: 9 ธันวาคม 2026
Branch: `feature/gameplay-content-ui` (M1) · ฉาก `Assets/Scenes/GameplayTest_M1.unity`
บ้าน: `Assets/XR-Web/Art/ThaiHouse/ThaiHouse.prefab` (M5 สร้างจาก `Docs/Model/ThaiKitchen/HouseThai_UnityExport.blend`)

## หลักการ

- **ระบบเกม (สคริปต์ โซน Trigger ของที่หยิบได้) อยู่ใต้ `GameplaySystems` ในฉาก** ไม่อยู่ในบ้าน
- **หน้าตามาจากโมเดลบ้าน**: เมนู Fit ย้ายระบบเกมไปวางตรงโมเดลบ้าน และเอาหน้าตาโมเดลบ้านมาใส่ให้ของที่หยิบได้
- ของในบ้านที่ถูกเอาไปใช้ในเกมจะถูก **ซ่อน** (ปิด Renderer) กันซ้อนสองชิ้น ไม่ได้ลบออกจาก prefab
- เมนู Fit **กดซ้ำได้** (วางตามตำแหน่งโมเดลบ้านทุกครั้ง) และ **Undo ได้** (Cmd+Z) → M5 อัปเดตบ้านแล้ว M1 กด Fit ใหม่ได้เลย
- หมายเหตุ CLAUDE.md: โมเดล Meshy เก่าเลิกใช้ ลบได้เมื่อมีของใหม่แทน (ดู "ของเก่าที่รอลบ")

## ขั้นตอนตั้งฉาก (M1 · ทำตามลำดับ)

| # | เมนู (Tools › Cookverse Thai) | ทำอะไร |
|---|---|---|
| 1 | M5 › Put Thai House In Scene | วางบ้านครั้งแรก หมุนให้หน้าบ้านตรงบันไดเดิม ซ่อนบ้านจำลอง (ทำครั้งเดียว) |
| 2 | M1 › Fit Gameplay To Thai House (Chili + Krapow) | สวน · ยกครัว · ป้าแสง · ทางลาดบันได · ตะกร้า · จุดเกิด |
| 3 | M1 › Fit Kitchen To Thai House (Wash · Cut · Stove · Fridge) | ย้ายสถานีทำอาหารไปบนโมเดลครัว · ของที่หยิบได้ใช้โมเดลใหม่ · ตู้เย็น · ลบโมเดล Meshy ใต้ GameplaySystems |
| 4 | Cmd+S | เซฟฉาก |
| 5 | M1 › Build Web + Zip | ลดขนาดสำหรับเว็บ → บิลด์ → `Builds/WedXr/CookverseThai_WebXR_vNN.zip` |

ไฟล์: `Assets/Gameplay/Editor/M1ThaiHouseGameplayFit.cs` (ข้อ 2) · `Assets/Gameplay/Editor/M1KitchenFit.cs` (ข้อ 3) · `Assets/Gameplay/Editor/M1WebBuildZip.cs` (ข้อ 5)

## เส้นทางเล่นผัดกะเพรา

| ขั้น | ผู้เล่นทำ | ระบบเกม (ในฉาก) | โมเดลบ้านที่ผูก |
|---|---|---|---|
| เริ่ม | กด Play → เข้าเมนูผัดกะเพราเลย | `StartBoardUI` ช่อง Only Menu Id = `krapow_chicken`, Auto Player Name = `player` (ว่างทั้งคู่ = กลับมามีหน้าใส่ชื่อ/เลือกเมนู) | — |
| เกิด | ลานโล่งหน้าบันได หันเข้าบ้าน | XR Origin (Fit ข้อ 2 หาจุดที่ไม่ชนอะไร) | `SM_TK_Stairs` |
| รับภารกิจ | เดินเข้าใกล้ป้าแสง | `MissionInteractionZone` ครอบตัวป้า (Fit ย้ายตามป้า) | — |
| เก็บผัก | หยิบตะกร้าตีนบันได → เด็ดกะเพรา 1 กำ + พริก 3 เม็ด ใส่ตะกร้า | `GardenBasket` (`IngredientBasket`) นับเข้าภารกิจทันทีที่ใส่ · ผักที่เด็ดแล้วตกตามแรงโน้มถ่วง (`GardenPickPhysics`) | แปลงผักเดิม `Garden_Blockout` (เหลือพริก/กะเพรา) ย้ายไป `EMPTY_GardenZone` |
| ขึ้นครัว | เดินขึ้นบันได | ทางลาดล่องหน `ThaiHouse_StairsRamp` | — |
| เก็บของในครัว | เปิดตู้เย็นหยิบไก่ · หยิบกระเทียม → วางที่จุดเก็บ (กล่องเขียว) | `Chicken_Collectible`, `Garlic_Collectible_1–3`, `CollectionZone_Krapow` | อกไก่ `SM_TK_Meat_ChickenBreast_01` · กระเทียม `SM_TK_Veg_Garlic_01–03` · จุดเก็บบน `SM_TK_WashCounter` |
| ตู้เย็น | จับบานประตู = เปิด/ปิด มีไอเย็น | `ThaiHouse_Fridge` (`HouseFridge` + `FridgeMist`) | `SM_TK_Fridge_Door` (จุดหมุน = บานพับ) · `EMPTY_FridgeMist_Main` |
| ล้าง | ล้างพริก/กะเพรา/กระเทียม | `WashStation` | รางล้าง `SM_TK_WashTrough` |
| หั่น | หั่นบนเขียงด้วยมีด | `CutStation`, `Kitchen_Knife` | เขียง `SM_TK_ChoppingBoard` · มีด `SM_TK_Utensil_Cleaver` |
| ผัด | หมุนปุ่มไฟ → น้ำมัน → กระเทียม พริก → คน → ไก่ → ปรุง → กะเพรา → คน | `StoveStation` (`GasStove`, `PanContents`, `SpatulaStirrer`) | กระทะ `SM_TK_Wok` บนเตาอั้งโล่ · ไฟ `SM_TK_AngLo_02_Flame` · ตะหลิว `SM_TK_Spatula` |
| ปรุง | เทน้ำปลา ซอสหอยนางรม น้ำตาล | `Seasoning_*`, `Sauce_Bowl` | `SM_TK_Cond_FishSauce`, `SM_TK_Cond_Oil`, `SM_TK_SauceBowl` (หอยนางรม/น้ำตาล ยังไม่มีโมเดล) |
| จัดจาน · เสิร์ฟ | ตักใส่จาน → วางบนโต๊ะเตี้ย | `Serving_Plate` (`DishPlate`), `ServePoint` (`ServeZone`) | จาน `SM_TK_ServePlate_01` · โต๊ะ `SM_TK_LowTable` |

## ไก่ในลาน (ของตกแต่ง)

- `ChickenWalk.cs` (ไม่ใช้ NavMesh) · M5 › Build Thai House Prefab สร้างไก่ใน prefab
- ไก่นอกสุ่ม 5 ตัว (03–07) เดินไปจิกไป (หยุดจิกเกือบทุกครั้ง) · ตัวอื่นอยู่กับที่ · ไก่ข้างถาดอาหารจัดยืนรอบขอบถาด (`SM_TK_ChickenFeeder`)

## บิลด์เว็บ (WebXR)

- ใช้เมนู **M1 › Build Web + Zip** เท่านั้น (บิลด์จาก File › Build Profiles จะไม่ผ่านขั้นลดขนาด ไฟล์ ~59 MB)
- ลดขนาดเฉพาะแพลตฟอร์ม Web: พื้นผิวใหญ่สุด 1024 (normal 512) + Crunch · mesh บ้าน Compression กลาง · บีบ Brotli + Decompression Fallback
- อย่า commit ระหว่างบิลด์หรือหลังบิลด์ถูกยกเลิก: ไฟล์ XR Simulation จะไปค้างที่ `Assets/XR/Temp` (ที่ถูกคือ `Assets/XR/Resources`, `Assets/XR/UserSimulationSettings/Resources`)
- **ห้ามใส่ XR Interaction Simulator ในบิลด์**: ตัวจำลองลบอุปกรณ์ XR จริงทิ้ง (`SimulatedDeviceLifecycleManager` remove other devices) → จอยในแว่นใช้ไม่ได้ · บนคอมเล่นผ่านเว็บไม่ได้ (เกมรับจอย VR อย่างเดียว) ใช้ Play ใน Unity แทน

## ปัญหาค้าง (9 ธ.ค.)

- [ ] **จอยใช้ไม่ได้ในแว่น (WebXR)**: ไม่เห็นจอย/มือ/เลเซอร์ หันหัวได้ปกติ · v19 ไม่มีตัวจำลองแล้วก็ยังเป็น · เปิด `M1DebugHUD` ไว้ชั่วคราว (`Enabled = true`) ดูบรรทัด "จอย / อุปกรณ์ / ตัวผู้เล่น ซ้อน N" แล้วค่อยปิด (หรือเปิดเฉพาะลิงก์ `?debug`)
- [ ] เล่นผัดกะเพราให้จบใน Unity หลังกด Fit Kitchen (ยังไม่เคยลองครบ) · ตำแหน่งของในครัวอาจเพี้ยน
- [ ] FPS บน Quest: ของในครัว ~171k สามเหลี่ยม · วัสดุ 262
- [ ] โมเดลที่ยังไม่มี: ซอสหอยนางรม · น้ำตาล · ตะกร้าเก็บผัก (ตอนนี้กล่องสาน primitive) · ไก่หั่น/กระเทียมสับแบบแยกโมเดล (ตอนนี้ย่อโมเดลทั้งชิ้นเป็น 3 ชิ้น)

## ของเก่าที่รอลบ (ลบเมื่อผัดกะเพราเล่นจบในแว่นแล้ว)

| ของ | ที่อยู่ | แทนด้วย |
|---|---|---|
| โมเดล Meshy: Wok, Board, Sink, Stove, Spatula, Cleaver, ChefKnife, Plate, Tray | `Assets/XR-Web/Art/Kitchen/` | โมเดลบ้าน (ตารางด้านบน) |
| บ้านจำลอง (ซ่อนอยู่) | ฉาก `Enivronment/House_Blockout` | `ThaiHouse.prefab` |
| ตู้เย็นต้นแบบ `Fridge_Interactive` | ในฉาก (ของเดิมก่อนมีบ้านใหม่) | `HouseFridge` |
| กล่องผัก/แปลงอื่นในสวนเดิม (ซ่อนอยู่) | `Garden_Blockout` | รอสวนใหม่ `COL_TK_Garden` |

ยังลบไม่ได้: Mortar, Pestle, Pot, PotLid, Bowl (ใช้ในเมนูต้มยำ/ต้มข่า) · ก่อนลบให้ค้นว่ามีฉาก/prefab/สคริปต์ไหนยังอ้างถึง (รวมเมนู M5 › Kitchen › Dress Kitchen ที่อ้างชื่อโฟลเดอร์)
