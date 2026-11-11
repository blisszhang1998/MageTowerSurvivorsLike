using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(CAnimationConfig))]
public class AnimationConfigInspector : Editor
{
    private static Dictionary<string, Texture2D> TexturesCache = new Dictionary<string, Texture2D>();
    private static Rect PreviewRect = new Rect(0, 500, 300, 300);

    private const float ReplayInterval = 1.5f;
    private const float RepaintInterval = 0.01f;

    private List<Texture2D> _textures = new List<Texture2D>();
    private bool _hasInited = false;

    private float _duration = 1f;
    private float _switchInterval = 1f;
    private int _index;
    private float _time = 0f;
    private float _lastTime = 0f;
    private bool _isOver = false;
    private Color _color = Color.white;
    private float _repaintTime = 0f;
    private float _lastRepaintTime = 0f;

    public override void OnInspectorGUI()
    {
        base.OnInspectorGUI();
        if (GUILayout.Button("更新动画"))
        {
            ReleasePreviewTextures();
            DestroyTextureCache();
        }
        Init();
        DrawPreviewTexture();
        EditorApplication.update -= RepaintEachFrame;
        if (Selection.activeObject == target)
        {
            EditorApplication.update += RepaintEachFrame;
        }
    }

    private void Init()
    {
        CAnimationConfig config = target as CAnimationConfig;
        if (config.sprites == null || config.sprites.Length <= 0)
        {
            ReleasePreviewTextures();   // 配置被清空时释放旧预览，避免继续显示过期帧
            return;
        }

        if (_hasInited)
        {
            return;
        }

        _duration = config.duration;
        ReleasePreviewTextures();

        for (int i = 0; i < config.sprites.Length; i++)
        {
            Sprite sprite = config.sprites[i];
            Texture2D texture = sprite.texture;
            Texture2D sourceTextures = null;
            if (TexturesCache.ContainsKey(texture.name))
            {
                sourceTextures = TexturesCache[texture.name];
            }

            if (sourceTextures == null)
            {
                sourceTextures = GetSourceTextrue(texture);
            }

            TexturesCache[texture.name] = sourceTextures;

            Rect rect = sprite.rect;
            Texture2D texture2D = new Texture2D((int)rect.width, (int)rect.height);

            for (int x = 0; x < (int)rect.width; x++)
            {
                for (int y = 0; y < (int)rect.height; y++)
                {
                    texture2D.SetPixel(x, y, sourceTextures.GetPixel((int)(rect.x) + x, (int)(rect.y) + y));
                }
            }
            texture2D.Apply();
            _textures.Add(texture2D);
        }

        _index = 0;
        _switchInterval = _duration / _textures.Count;
        _time = 0f;
        _hasInited = true;
        _lastTime = Time.realtimeSinceStartup;
        _isOver = false;
        _color = config.color;
        EditorGUI.DrawPreviewTexture(PreviewRect, _textures[0]);
    }

    private void OnDisable()
    {
        EditorApplication.update -= RepaintEachFrame;
        ReleasePreviewTextures();
    }

    /// <summary>
    /// 释放每次初始化时复制出来的预览帧纹理。它们是运行时 new 出来的 native 对象，
    /// 托管 GC 不会回收，必须显式 DestroyImmediate，否则每点一次「更新动画」都会泄漏一批。
    /// </summary>
    private void ReleasePreviewTextures()
    {
        for (int i = 0; i < _textures.Count; i++)
        {
            if (_textures[i] != null)
            {
                DestroyImmediate(_textures[i]);
            }
        }
        _textures.Clear();
        _hasInited = false;
    }

    /// <summary>
    /// TexturesCache 里是整张源图的可读副本，同样是 native 对象。
    /// 它按纹理名缓存、跨 Inspector 复用，所以只在手动刷新时一并释放。
    /// </summary>
    private static void DestroyTextureCache()
    {
        foreach (var texture in TexturesCache.Values)
        {
            if (texture != null)
            {
                DestroyImmediate(texture);
            }
        }
        TexturesCache.Clear();
    }


    private void DrawPreviewTexture()
    {
        if (!_hasInited)
        {
            return;
        }

        _time += Time.realtimeSinceStartup - _lastTime;
        _lastTime = Time.realtimeSinceStartup;
        if (_isOver)
        {
            if(_time > ReplayInterval)
            {
                _isOver = false;
                _time = 0f;
            }
            return;
        }
        if (_time > _switchInterval)
        {
            _time -= _switchInterval;
            _index++;
            if (_textures.Count <= _index)
            {
                _index = 0;
                _isOver = true;
            }
        }
        if (_textures.Count > _index)
        {
            GUI.DrawTexture(PreviewRect, _textures[_index], ScaleMode.StretchToFill, true, 0f, _color, 0f, 0f);
        }
    }

    private Texture2D GetSourceTextrue(Texture2D texture)
    {
        RenderTexture tmp = RenderTexture.GetTemporary(
                               texture.width,
                               texture.height,
                               0,
                               RenderTextureFormat.Default,
                               RenderTextureReadWrite.Linear);


        // Blit the pixels on texture to the RenderTexture
        Graphics.Blit(texture, tmp);


        // Backup the currently set RenderTexture
        RenderTexture previous = RenderTexture.active;


        // Set the current RenderTexture to the temporary one we created
        RenderTexture.active = tmp;


        // Create a new readable Texture2D to copy the pixels to it
        Texture2D sourceTexture = new Texture2D(texture.width, texture.height);


        // Copy the pixels from the RenderTexture to the new Texture
        sourceTexture.ReadPixels(new Rect(0, 0, tmp.width, tmp.height), 0, 0);
        sourceTexture.Apply();

        // Reset the active RenderTexture
        RenderTexture.active = previous;


        // Release the temporary RenderTexture
        RenderTexture.ReleaseTemporary(tmp);
        return sourceTexture;
    }

    private void RepaintEachFrame()
    {
        if (Selection.activeObject != target)
        {
            EditorApplication.update -= RepaintEachFrame;
            return;
        }
        _repaintTime += Time.realtimeSinceStartup - _lastRepaintTime;
        if (_repaintTime >= RepaintInterval)
        {
            _repaintTime = 0f;
            _lastRepaintTime = Time.realtimeSinceStartup;
            Repaint();
        }
    }
}