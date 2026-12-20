using UnityEngine;
namespace HoneyTrap
{
    public sealed class HiveAudioClips : ScriptableObject
    {
        public AudioClip music, introMusic;
        [Header("효과음 (SFX)")]
        [InspectorName("클리어 화면")] public AudioClip clear;
        [InspectorName("실패 화면")] public AudioClip failure;
        [InspectorName("UI 클릭")] public AudioClip uiClick;
        [InspectorName("꿀 획득")] public AudioClip pickup;
        [InspectorName("로열젤리 획득")] public AudioClip royalJelly;
    }
}


