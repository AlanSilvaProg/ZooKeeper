using System;
using System.Collections.Generic;
using UnityEngine;

public class AudioService : Service, IAudio
{
    [Serializable]
    private struct SoundEntry
    {
        public SoundType Type;
        public AudioClip Clip;
        public float Volume;
        public float MinInterval;
    }

    [SerializeField] private AudioSource _musicSource;
    [SerializeField] private AudioSource _sfxSource;
    [SerializeField] private float _musicVolume = 0.35f;
    [SerializeField] private Vector2 _pitchRange = new Vector2(0.95f, 1.05f);
    [SerializeField] private SoundEntry[] _sounds;

    private readonly Dictionary<SoundType, SoundEntry> _lookup = new Dictionary<SoundType, SoundEntry>();
    private readonly Dictionary<SoundType, float> _lastPlayed = new Dictionary<SoundType, float>();

    public override void DoRegistry() => ServiceLocator.Register<IAudio>(this);

    protected override void Awake()
    {
        base.Awake();

        foreach (var sound in _sounds)
        {
            _lookup[sound.Type] = sound;
        }
    }

    private void Start()
    {
        if (_musicSource == null) return;

        _musicSource.loop = true;
        _musicSource.volume = _musicVolume;
        if (_musicSource.clip != null) _musicSource.Play();
    }

    private void OnDestroy() => ServiceLocator.Unregister<IAudio>(this);

    public void Play(SoundType type)
    {
        if (_sfxSource == null || !_lookup.TryGetValue(type, out SoundEntry entry) || entry.Clip == null) return;

        float now = Time.unscaledTime;

        if (entry.MinInterval > 0f && _lastPlayed.TryGetValue(type, out float last) && now - last < entry.MinInterval) return;

        _lastPlayed[type] = now;
        _sfxSource.pitch = UsesRandomPitch(type) ? UnityEngine.Random.Range(_pitchRange.x, _pitchRange.y) : 1f;
        _sfxSource.PlayOneShot(entry.Clip, entry.Volume);
    }

    private static bool UsesRandomPitch(SoundType type)
    {
        return type == SoundType.COLLECT || type == SoundType.FEED || type == SoundType.STAR;
    }
}
