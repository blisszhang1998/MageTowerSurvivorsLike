using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SoundEffectManager : GameBaseComponent, IUpdatableComponent
{
    public ComponentUpdateOrder UpdateOrder { get { return ComponentUpdateOrder.SoundEffect; } }
    public bool StopUpdateWhenPause { get { return false; } }

    [Header("Voice 池")]
    [SerializeField] private int _voiceCount = 16;          // 运行时改无效，重开一局才重建

    [Header("全局默认（SoundEffectData 里 <= 0 时回落）")]
    [SerializeField] private float _defaultVolume = 0.8f;
    [SerializeField] private float _defaultMinInterval = 0.08f;
    [SerializeField] private int _defaultMaxConcurrent = 3;

    [Header("抖动")]
    [SerializeField] private float _volumeJitter = 0.15f;   // 只向下抖，避免削顶
    [SerializeField] private float _pitchJitter = 0.08f;    // ±8% ≈ ±1.3 半音

    private const float VoiceReleasePadding = 0.02f;
    private const float MinAudibleVolume = 0.001f;

    private static SoundEffectManager _instance;
    private struct Voice
    {
        public AudioSource Source;
        public int ClipId;              // 0 = 空闲
        public double ReleaseTime;      // <= _audioClock 即空闲
    }

    private Voice[] _voices;
    private Dictionary<int, int> _lastPlayFrameByClip;     // ① clip ID -> frameCount [用于做同帧去重]
    private Dictionary<int, double> _lastPlayTimeByClip;   // ② clip ID -> 音频时钟 [过滤掉短最小间隔内播放过的clip]
    private double _audioClock;                            // 随暂停冻结
    private bool _listenerPaused;

    public override void Init()
    {
        _instance = this;
        _lastPlayFrameByClip = new();
        _lastPlayTimeByClip = new();
        _audioClock = 0;
        _listenerPaused = false;
        AudioListener.pause = false;
        BuildVoices();
        UpdatableComponentManager.Register(this);
    }

    private void BuildVoices() 
    {
        DestroyVoices();
        _voices = new Voice[_voiceCount];
        for (int i = 0; i < _voiceCount; i++)
        {
            GameObject child = new GameObject("Voice");
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;      // 关键：否则创建瞬间就会播
            source.spatialBlend = 0f;            // 0 = 纯 2D
            source.dopplerLevel = 0f;
            source.loop = false;
            source.priority = 128;               // 0=最高 256=最低；将来 BGM 用 0-32，别被虚拟化掉
            source.ignoreListenerPause = false;  // 让 AudioListener.pause 能冻住它

            _voices[i] = new Voice()
            {
                Source = source,
                ClipId = 0,
                ReleaseTime = 0
            };
        }
    }

    private void DestroyVoices()
    {
        if(_voices != null)
        {
            foreach(var voice in _voices)
            {
                var source = voice.Source;
                source.Stop();
                source.clip = null;
                Destroy(source.gameObject);
            }
        }
        _voices = null;
    }

    public void OnUpdate(float deltaTime)
    {
        if (!GameSetting.IsPause) _audioClock += deltaTime;
        if (GameSetting.IsPause == _listenerPaused) return;
        _listenerPaused = GameSetting.IsPause;
        AudioListener.pause = _listenerPaused;
    }

    public override void UnInit()
    {
        UpdatableComponentManager.Unregister(this);
        AudioListener.pause = false;
        _listenerPaused = false;
        DestroyVoices();
        _lastPlayFrameByClip?.Clear();
        _lastPlayTimeByClip?.Clear();
        _lastPlayFrameByClip = null;
        _lastPlayTimeByClip = null;
        _audioClock = 0;
        if (_instance == this) _instance = null;
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    public static void Play(SoundEffectData data)   // 唯一入口；未来的敌人音/UI 音复用它
    {
        if (_instance == null) return;      // 未接线 / 重开局的 1 秒空窗
        if (GameSetting.IsPause) return;
        var clip = data.Clip;
        if (clip == null) return;           // 未配置音效 = 正常状态，静默跳过
        _instance.PlayInternal(data, clip);
    }

    private void PlayInternal(SoundEffectData data, AudioClip clip)
    {
        int clipId = clip.GetInstanceID();
        int frame = Time.frameCount;

        // ① 同帧去重
        if (_lastPlayFrameByClip.TryGetValue(clipId, out int lastFrame) && lastFrame == frame) return;

        // ② 最小间隔
        float minInterval = data.MinInterval > 0f ? data.MinInterval : _defaultMinInterval;
        if (_lastPlayTimeByClip.TryGetValue(clipId, out double lastTime)
            && _audioClock - lastTime < minInterval) return;

        // ③ 一次扫描同时得到「同 clip 并发数」和「第一个空闲槽」
        int maxConcurrent = data.MaxConcurrent > 0 ? data.MaxConcurrent : _defaultMaxConcurrent;
        int sameClipCount = 0; // 正在播放的同clip的数量
        int freeIndex = -1; // 空闲槽位下标
        for (int i = 0; i < _voices.Length; i++)
        {
            if (_voices[i].ReleaseTime <= _audioClock)
            {
                if (freeIndex < 0) freeIndex = i;
            }
            else if (_voices[i].ClipId == clipId) sameClipCount++;
        }
        // 超出同clip并发数量时直接丢弃
        if (sameClipCount >= maxConcurrent) return;
        // 无空闲槽位时，直接丢弃而非替换
        if (freeIndex < 0) return;

        // ④ 播放 + 随机抖动
        float baseVolume = data.Volume > 0f ? data.Volume : _defaultVolume;
        float volume = baseVolume * UnityEngine.Random.Range(1f - _volumeJitter, 1f);
        volume *= GameSetting.SoundEffectVolume;
        // 音量过小的直接丢弃
        if (volume <= MinAudibleVolume) return;

        // 音效随机化，使同一个音效听起来不会机械和重复。
        float pitch = 1f + UnityEngine.Random.Range(-_pitchJitter, _pitchJitter);
        var voice = _voices[freeIndex];
        voice.Source.clip = clip;
        voice.Source.volume = Mathf.Clamp01(volume);
        // pitch字段决定了音频的播放速度和音高‌，默认值是 1，代表原始速度
        voice.Source.pitch = Mathf.Clamp(pitch, 0.01f, 3f);
        voice.Source.Play();

        voice.ClipId = clipId;
        voice.ReleaseTime = _audioClock + clip.length / voice.Source.pitch + VoiceReleasePadding;
        _voices[freeIndex] = voice;                    // struct 数组必须写回

        _lastPlayFrameByClip[clipId] = frame;
        _lastPlayTimeByClip[clipId] = _audioClock;
    }
}

[Serializable]
public struct SoundEffectData
{
    [SerializeField] private AudioClip _clip;
    public AudioClip Clip { get { return _clip; } }

    [SerializeField, Range(0f, 1f)] private float _volume;        // 该音效的相对音量
    public float Volume { get { return _volume; } }

    [SerializeField] private float _minInterval;                   // 同一音效两次播放的最小间隔（秒）
    public float MinInterval { get { return _minInterval; } }

    [SerializeField] private int _maxConcurrent;                   // 同一音效并发上限
    public int MaxConcurrent { get { return _maxConcurrent; } }

    public static SoundEffectData CreateDefault()
    {
        return new SoundEffectData
        {
            _volume = 0.8f,
            _minInterval = 0.08f,
            _maxConcurrent = 3,
        };
    }
}