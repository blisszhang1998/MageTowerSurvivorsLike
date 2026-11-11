using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Anim", menuName = "Common/Config/AnimConfig", order = 10)]
public class CAnimationConfig : ScriptableObject
{
    public Sprite[] sprites;
    public float duration;
    public bool isLoop;
    public Color32 color = Color.white;
}
