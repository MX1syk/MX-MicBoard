using System.IO;
using System.Threading;
using MicBoard.Models;

namespace MicBoard.Audio;

public sealed class SoundPlaybackService : IDisposable
{
    private readonly MasterMixer _mixer;
    private readonly AppConfig _config;
    private readonly SynchronizationContext? _sync;
    private readonly object _gate = new();
    private readonly Dictionary<string, List<SoundVoice>> _active = new();
    private readonly Dictionary<SoundVoice, float> _voiceItemVolume = new();
    private readonly Dictionary<string, (DateTime WriteTime, CachedSound Sound)> _cache = new();

    public event Action<string>? PlaybackChanged;
    public event Action<string>? Error;

    public SoundPlaybackService(MasterMixer mixer, AppConfig config)
    {
        _mixer = mixer;
        _config = config;
        _sync = SynchronizationContext.Current;
    }

    public bool Play(SoundItem item)
    {
        try
        {
            if (!File.Exists(item.PlaybackPath))
            {
                Error?.Invoke($"文件不存在：{item.Name}");
                return false;
            }

            bool hasActive;
            lock (_gate)
            {
                hasActive = _active.TryGetValue(item.Id, out var list) && list.Any(v => !v.Finished);
            }

            if (item.Loop && hasActive)
            {
                Stop(item.Id);
                return false;
            }

            if (hasActive && !item.AllowOverlap)
            {
                Stop(item.Id);
            }

            var sound = GetOrLoad(item.PlaybackPath);
            var volume = Math.Clamp(item.Volume * _config.SoundVolume, 0f, 2f);
            var voice = new SoundVoice(item.Id, sound, volume, item.Loop);
            voice.FinishedCallback = OnVoiceFinished;
            lock (_gate)
            {
                if (!_active.TryGetValue(item.Id, out var list))
                {
                    list = new List<SoundVoice>();
                    _active[item.Id] = list;
                }
                list.RemoveAll(v => v.Finished);
                list.Add(voice);
                _voiceItemVolume[voice] = item.Volume;
            }
            _mixer.AddVoice(voice);
            PostChanged(item.Id);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error($"播放音效失败: {item.Name}", ex);
            Error?.Invoke($"播放失败：{item.Name}（{ex.Message}）");
            return false;
        }
    }

    public void Stop(string soundId)
    {
        lock (_gate)
        {
            if (_active.TryGetValue(soundId, out var list))
            {
                foreach (var voice in list) voice.Stop();
                _active.Remove(soundId);
            }
        }
        PostChanged(soundId);
    }

    public void StopAll()
    {
        List<string> ids;
        lock (_gate)
        {
            ids = _active.Keys.ToList();
            _active.Clear();
            _voiceItemVolume.Clear();
        }
        _mixer.StopAllVoices();
        foreach (var id in ids) PostChanged(id);
    }

    public bool IsPlaying(string soundId)
    {
        lock (_gate)
        {
            return _active.TryGetValue(soundId, out var list) && list.Any(v => !v.Finished);
        }
    }

    public bool AnyPaused
    {
        get
        {
            lock (_gate)
            {
                return _active.Values.Any(list => list.Any(v => !v.Finished && v.IsPaused));
            }
        }
    }

    public void PauseAll()
    {
        lock (_gate)
        {
            foreach (var voice in _active.Values.SelectMany(list => list))
            {
                if (!voice.Finished) voice.Pause();
            }
        }
    }

    public void ResumeAll()
    {
        lock (_gate)
        {
            foreach (var voice in _active.Values.SelectMany(list => list))
            {
                if (!voice.Finished) voice.Resume();
            }
        }
    }

    public int ActiveCount
    {
        get { lock (_gate) return _active.Values.Sum(v => v.Count(x => !x.Finished)); }
    }

    public void UpdateVolume(SoundItem item)
    {
        lock (_gate)
        {
            if (!_active.TryGetValue(item.Id, out var list)) return;
            foreach (var voice in list)
            {
                _voiceItemVolume[voice] = item.Volume;
                voice.SetVolume(Math.Clamp(item.Volume * _config.SoundVolume, 0f, 2f));
            }
        }
    }

    public void RefreshMasterVolume()
    {
        lock (_gate)
        {
            foreach (var (voice, itemVolume) in _voiceItemVolume)
                voice.SetVolume(Math.Clamp(itemVolume * _config.SoundVolume, 0f, 2f));
        }
    }

    public void Invalidate(string path)
    {
        lock (_gate)
        {
            var keys = _cache.Keys.Where(k => string.Equals(k, path, StringComparison.OrdinalIgnoreCase)).ToList();
            foreach (var key in keys) _cache.Remove(key);
        }
    }

    private CachedSound GetOrLoad(string path)
    {
        var write = File.GetLastWriteTimeUtc(path);
        lock (_gate)
        {
            if (_cache.TryGetValue(path, out var cached) && cached.WriteTime == write)
                return cached.Sound;
        }
        var sound = CachedSound.Load(path);
        lock (_gate) _cache[path] = (write, sound);
        return sound;
    }

    private void OnVoiceFinished(SoundVoice voice)
    {
        lock (_gate)
        {
            if (_active.TryGetValue(voice.SoundId, out var list))
            {
                list.Remove(voice);
                if (list.Count == 0) _active.Remove(voice.SoundId);
            }
            _voiceItemVolume.Remove(voice);
        }
        PostChanged(voice.SoundId);
    }

    private void PostChanged(string soundId)
    {
        if (_sync is null)
        {
            PlaybackChanged?.Invoke(soundId);
        }
        else
        {
            _sync.Post(_ => PlaybackChanged?.Invoke(soundId), null);
        }
    }

    public void Dispose()
    {
        StopAll();
        lock (_gate) _cache.Clear();
    }
}
