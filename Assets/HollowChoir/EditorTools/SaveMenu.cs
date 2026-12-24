using System.IO;
using HollowChoir.Game;
using UnityEditor;

namespace HollowChoir.EditorTools
{
    /// <summary>เมนูเปิดโฟลเดอร์เซฟ ใช้ตอนอยากเริ่มโลกใหม่หรือกู้ไฟล์ .bak</summary>
    static class SaveMenu
    {
        [MenuItem("Hollow Choir/Save/Open save folder")]
        static void OpenFolder()
        {
            Directory.CreateDirectory(UndergroundSaves.DefaultDirectory);
            EditorUtility.RevealInFinder(UndergroundSaves.DefaultDirectory);
        }
    }
}
