using HollowChoir.Logging;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>เรียก GameLog.Tick ทุกเฟรม LogBootstrap เป็นผู้สร้าง ไม่ต้องวางในฉากเอง</summary>
    [AddComponentMenu("")]
    sealed class LogTicker : MonoBehaviour
    {
        void Update()
        {
            GameLog.Tick();
        }
    }
}
