using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

[RequireComponent(typeof(RectTransform))]
public class CButton : MonoBehaviour,
    IPointerClickHandler, IPointerDownHandler,
    IPointerUpHandler, IPointerExitHandler
{
    [Header("缩放")]
    [SerializeField]
    private float _pressedScale = 0.92f;
    [SerializeField]
    private float _shrinkDuration = 0.06f;
    [SerializeField]
    private float _restoreDuration = 0.12f;
    [SerializeField]
    private float _backOvershoot = 1.70158f;

    [Header("音效")]
    [SerializeField]
    private AudioSource _audioSource;
    [SerializeField]
    private AudioClip _clickClip;
    [SerializeField]
    [Range(0f, 1f)] private float _volume = 1f;

    [Header("交互")]
    [SerializeField]
    private bool _interactable = true;
    public bool Interactable
    {
        get { return _interactable; }
        set { _interactable = value; }
    }

    private Action _onClick;

    private RectTransform rect;
    private Vector3 originalScale;
    private Coroutine animCoroutine;
    private bool isPressed;

    private void Awake()
    {
        rect = GetComponent<RectTransform>();
        originalScale = rect.localScale;

        if (_audioSource == null)
            _audioSource = GetComponent<AudioSource>();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!_interactable) return;

        isPressed = true;
        StopAnim();
        animCoroutine = StartCoroutine(
            ScaleTo(originalScale * _pressedScale, _shrinkDuration, EaseOutQuad)
        );
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!_interactable) return;

        isPressed = false;
        StopAnim();
        animCoroutine = StartCoroutine(
            ScaleTo(originalScale, _restoreDuration, EaseOutBack)
        );
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        // 按下后拖出按钮，直接恢复，避免一直保持缩小
        if (isPressed)
        {
            isPressed = false;
            StopAnim();
            animCoroutine = StartCoroutine(
                ScaleTo(originalScale, _restoreDuration, EaseOutBack)
            );
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!_interactable) return;
        if (eventData.dragging) return;

        PlayClickSound();
        OnClick();
    }

    private void PlayClickSound()
    {
        if (_clickClip == null) return;

        if (_audioSource != null)
        {
            _audioSource.PlayOneShot(_clickClip, _volume);
        }
        else
        {
            // 没挂 AudioSource 时，在相机位置播放一个临时 2D 音效
            Vector3 pos = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            AudioSource.PlayClipAtPoint(_clickClip, pos, _volume);
        }
    }

    private IEnumerator ScaleTo(Vector3 target, float duration, System.Func<float, float> ease)
    {
        Vector3 start = rect.localScale;

        if (duration <= 0f)
        {
            rect.localScale = target;
            yield break;
        }

        float time = 0f;
        while (time < duration)
        {
            time += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(time / duration);
            float e = ease(t);
            rect.localScale = Vector3.LerpUnclamped(start, target, e);
            yield return null;
        }

        rect.localScale = target;
    }

    private void StopAnim()
    {
        if (animCoroutine != null)
        {
            StopCoroutine(animCoroutine);
            animCoroutine = null;
        }
    }

    private void OnDisable()
    {
        StopAnim();

        if (rect != null)
            rect.localScale = originalScale;

        isPressed = false;
    }

    // 缓动函数
    private float EaseOutQuad(float t)
    {
        return 1f - (1f - t) * (1f - t);
    }

    private float EaseOutBack(float t)
    {
        float c1 = _backOvershoot;
        float c3 = c1 + 1f;
        float p = t - 1f;
        return 1f + c3 * p * p * p + c1 * p * p;
    }

    public void Bind(Action onClick)
    {
        _onClick = onClick;
    }

    protected virtual void OnClick()
    {
        _onClick?.Invoke();
    }
}
