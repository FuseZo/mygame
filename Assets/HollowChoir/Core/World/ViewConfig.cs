using System;
using System.Collections.Generic;

namespace HollowChoir.World
{
    /// <summary>
    /// ตัวเลขที่ควบคุมว่าโลกถูกวาดอย่างไร หัวข้อ 13 และขั้น C1: ตัวเลขต้องอยู่ในไฟล์ ไม่ใช่ฝังในโค้ด
    /// ไฟล์นี้ไม่ใช่ส่วนของการกำเนิดโลก จึงไม่อยู่ใน mapVersion และเซฟเดิมยังเปิดได้หลังแก้ค่า
    /// </summary>
    [Serializable]
    public class ViewConfig
    {
        /// <summary>ความสูงของผนังที่ดูยกขึ้นหนึ่งช่อง (ค่าเดิมที่เคยเป็น const RockHeight)</summary>
        public float wallHeight = 1f;

        /// <summary>ความสูงของวัตถุที่ตั้งบนพื้น เช่น ก้อนหิน ก้อนแร่ (ค่าเดิม ObjectHeight)</summary>
        public float objectHeight = 0.6f;

        /// <summary>ยกรายละเอียดขึ้นจากพื้นกันภาพกระพริบ</summary>
        public float detailLift = 0.01f;

        /// <summary>ครึ่งความกว้างของแนวที่ต่อกันข้ามช่อง (รากไม้ ราง Mine)</summary>
        public float lineHalfWidth = 0.09f;

        /// <summary>ความหนาของกรอบช่องเป้าหมาย</summary>
        public float outlineWidth = 0.08f;

        /// <summary>ครึ่งความกว้างของแถบความคืบหน้าใต้วัตถุที่กำลังทุบ</summary>
        public float progressRadius = 0.42f;

        public Shading shading = new Shading();

        /// <summary>ตัวคูณแสงของแต่ละด้าน กล้องอยู่ทาง -x, -z เสมอจึงเห็นแค่สองด้าน</summary>
        [Serializable]
        public class Shading
        {
            public float left = 0.72f;
            public float right = 0.52f;
            public float floor = 0.42f;
            public float checker = 0.94f;
            public float wallShadow = 0.35f;

            public List<string> Validate(List<string> problems)
            {
                Range(problems, "shading.left", left);
                Range(problems, "shading.right", right);
                Range(problems, "shading.floor", floor);
                Range(problems, "shading.checker", checker);
                Range(problems, "shading.wallShadow", wallShadow);
                return problems;
            }

            static void Range(List<string> problems, string name, float value)
            {
                if (!(value > 0f && value <= 1f)) problems.Add("view." + name + " must be above 0 and at most 1, found " + value);
            }
        }

        public List<string> Validate()
        {
            var problems = new List<string>();
            Height(problems, "wallHeight", wallHeight);
            Height(problems, "objectHeight", objectHeight);
            if (!(detailLift >= 0f && detailLift <= 0.5f)) problems.Add("view.detailLift must be 0 to 0.5, found " + detailLift);
            if (!(lineHalfWidth > 0f && lineHalfWidth <= 0.5f)) problems.Add("view.lineHalfWidth must be above 0 and at most 0.5, found " + lineHalfWidth);
            if (!(outlineWidth > 0f && outlineWidth <= 0.5f)) problems.Add("view.outlineWidth must be above 0 and at most 0.5, found " + outlineWidth);
            if (!(progressRadius > 0f && progressRadius <= 1f)) problems.Add("view.progressRadius must be above 0 and at most 1, found " + progressRadius);
            (shading ?? new Shading()).Validate(problems);
            return problems;
        }

        static void Height(List<string> problems, string name, float value)
        {
            if (!(value >= 0f && value <= 8f)) problems.Add("view." + name + " must be 0 to 8 tiles, found " + value);
        }
    }
}
