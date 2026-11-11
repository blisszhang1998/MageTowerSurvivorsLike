using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public abstract class GameBaseComponent : MonoBehaviour
{
    public abstract void Init();

    public abstract void UnInit();
}
