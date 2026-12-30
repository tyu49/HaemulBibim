using UnityEngine;

// Shared cues which aren't owned by an individual scene component.
public sealed class GameAudioSet : ScriptableObject
{
    public AudioClip uiClick, mainMenuMusic, lobbyMusic;
    public AudioClip map1Music, map2Music, map3Music, map4Music, transitionWind;
    public AudioClip transaction, jail, trainDoor, badCard, fired, shock;
    public AudioClip courtEntrance, armStrain, classroomMusic, teacherWatching, shotReaction;
    public AudioClip bombWarning, randomDeath, dogBark;
    public AudioClip goodCard, coin, itemThrow, itemHit, itemBlock, itemBoost, reward, cardFlip, bombMusic;
    public AudioClip timerMusic, memoryMusic, raceWaitMusic;

    // 맵마다 함께 쓰는 다른 곡과 음량 보정. 음량의 0번은 mapNMusic이고 그다음부터 추가 곡이다.
    public AudioClip[] map1Extra, map2Extra, map3Extra, map4Extra;
    public float[] map1Gain, map2Gain, map3Gain, map4Gain;

    // 설정창의 음악 음량을 따르는 곡
    public bool IsMusic(AudioClip clip) => clip &&
        (clip == classroomMusic || clip == teacherWatching || clip == bombMusic || clip == timerMusic || clip != armStrain && clip.length >= 15f);

    [System.NonSerialized] private int songMap;
    [System.NonSerialized] private int song;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ForgetSong()
    {
        if (HaemulAudio.Clips) HaemulAudio.Clips.songMap = 0;
    }

    /// <summary>맵의 곡 중 하나를 고른다. 맵이 바뀔 때만 다시 뽑고, 곡이 없는 맵에서는 맵 1의 곡을 튼다.</summary>
    public AudioClip BoardTrack(int map, out float gain)
    {
        (AudioClip main, AudioClip[] extra, float[] gains) = map switch
        {
            1 => (map2Music, map2Extra, map2Gain),
            2 => (map3Music, map3Extra, map3Gain),
            3 => (map4Music, map4Extra, map4Gain),
            _ => (map1Music, map1Extra, map1Gain)
        };
        if (songMap != map + 1)
        {
            songMap = map + 1;
            song = Random.Range(0, 1 + (extra?.Length ?? 0));
        }
        AudioClip track = song == 0 ? main : extra[song - 1];
        gain = track && gains != null && song < gains.Length ? gains[song] : 1f;
        return track ? track : map1Music;
    }
}
