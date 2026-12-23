using System;
using System.Runtime.CompilerServices;

namespace HollowChoir.Logging
{
    /// <summary>
    /// ตัวเขียน log ของแต่ละระบบ สร้างด้วย GameLog.For("ชื่อระบบ")
    /// ไฟล์ ฟังก์ชัน และเลขบรรทัดมาจาก compiler ห้ามส่งพารามิเตอร์ file/member/line เอง
    /// </summary>
    public sealed class ModuleLog
    {
        readonly string _module;

        internal ModuleLog(string module)
        {
            _module = module;
        }

        /// <summary>ใช้เช็กก่อนสร้างข้อความที่แพงใน loop ที่ทำงานหนัก</summary>
        public bool IsEnabled(LogLevel level)
        {
            return GameLog.IsEnabled(_module, level);
        }

        /// <summary>บันทึกว่าระบบรับข้อมูลอะไรเข้ามา (กฎ Log ข้อ 2) เช่น Received("dig", new { x, y })</summary>
        public void Received(string what, object input, ChunkCoord? chunk = null,
            [CallerFilePath] string file = "", [CallerMemberName] string member = "", [CallerLineNumber] int line = 0)
        {
            GameLog.Write(LogLevel.Debug, _module, "Received " + what, input ?? "null", null, chunk, file, member, line);
        }

        public void Debug(string message, object input = null, ChunkCoord? chunk = null,
            [CallerFilePath] string file = "", [CallerMemberName] string member = "", [CallerLineNumber] int line = 0)
        {
            GameLog.Write(LogLevel.Debug, _module, message, input, null, chunk, file, member, line);
        }

        public void Info(string message, object input = null, ChunkCoord? chunk = null,
            [CallerFilePath] string file = "", [CallerMemberName] string member = "", [CallerLineNumber] int line = 0)
        {
            GameLog.Write(LogLevel.Info, _module, message, input, null, chunk, file, member, line);
        }

        public void Warn(string message, object input = null, Exception exception = null, ChunkCoord? chunk = null,
            [CallerFilePath] string file = "", [CallerMemberName] string member = "", [CallerLineNumber] int line = 0)
        {
            GameLog.Write(LogLevel.Warn, _module, message, input, exception, chunk, file, member, line);
        }

        /// <summary>input เป็นพารามิเตอร์บังคับ เพราะกฎ Log ข้อ 4 ให้บันทึกค่าที่รับเข้ามาทุกครั้งที่ผิดพลาด</summary>
        // GameLog.Write ข้ามสองเฟรมบนสุดของ stack ถ้า compiler รวมเมธอดนี้เข้ากับผู้เรียก ผู้เรียกจริงจะถูกข้ามไปแทน
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void Error(string message, object input, Exception exception = null, ChunkCoord? chunk = null,
            [CallerFilePath] string file = "", [CallerMemberName] string member = "", [CallerLineNumber] int line = 0)
        {
            GameLog.Write(LogLevel.Error, _module, message, input, exception, chunk, file, member, line);
        }
    }
}
