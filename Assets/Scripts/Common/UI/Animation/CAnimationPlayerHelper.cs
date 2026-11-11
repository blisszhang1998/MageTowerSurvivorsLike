using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CAnimationPlayerHelper
{
    private Image _image;
    private float _time;
    private CAnimationConfig _config;
    private float _updateInterval;
    private int _index;

    public bool IsPlaying { get; private set; }
    public bool IsOver { get; private set; }

    public void Play(Image image, CAnimationConfig config)
    {
        Stop();
        if (image == null)
        {
            Debug.LogError("Image Is Null!");
            return;
        }

        if (config == null || config.sprites == null || config.sprites.Length <= 0)
        {
            Debug.LogError("CAnimationConfig Error!");
            return;
        }
        _image = image;

        _config = config;
        _time = 0;
        _index = 0;
        _updateInterval = config.duration / config.sprites.Length;
        IsPlaying = true;
        IsOver = false;
        Paint(0);
    }

    public void Pause()
    {
        IsPlaying = false;
    }

    public void Stop()
    {
        IsPlaying = false;
        IsOver = true;
        _config = null;
        _image = null;
    }

    public void Update(float deltaTime)
    {
        if (!IsPlaying) return;
        _time += deltaTime;

        if(_time >= _updateInterval)
        {
            int moveStep = Mathf.FloorToInt(_time / _updateInterval);
            _time -= moveStep * _updateInterval;
            _index += moveStep;
            if(_index >= _config.sprites.Length)
            {
                if (_config.isLoop)
                    _index = 0;
                else
                {
                    Stop();
                    return;
                }
            }
            
            Paint(_index);
        }
    }

    private void Paint(int index)
    {

        if (_image != null && _config.sprites != null && _config.sprites.Length > index)
        {
            _image.sprite = _config.sprites[index];
            _image.color = _config.color;
        }
    }
}
