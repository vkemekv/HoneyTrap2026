using UnityEngine;
namespace HoneyTrap
{
    public sealed class HiveAudioClips : ScriptableObject
    {
        [Header("배경음악")]
        [InspectorName("평상시")] public AudioClip music;
        [InspectorName("타이틀 / 무음 도입 영상")] public AudioClip introMusic;
        [InspectorName("경비벌 대결")] public AudioClip battle;
        [Header("효과음 (SFX)")]
        [InspectorName("클리어 화면")] public AudioClip clear;
        [InspectorName("실패 화면")] public AudioClip failure;
        [InspectorName("UI 클릭")] public AudioClip uiClick;
        [InspectorName("꿀 획득")] public AudioClip pickup;
        [InspectorName("로열젤리 획득")] public AudioClip royalJelly;
    }
}


