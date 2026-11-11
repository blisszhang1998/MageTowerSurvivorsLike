using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "Unit", menuName = "Config/UnitConfig", order = 1)]
public class UnitConfig : ScriptableObject
{
    [SerializeField]
    private Sprite[] _sprites;
    public Sprite[] Sprites
    {
        get { return _sprites; }
        set { _sprites = value; }
    }

    [SerializeField]
    private int _health;
    public int Health
    {
        get { return _health; }
        set { _health = value; }
    }

    [SerializeField]
    private int _attack;
    public int Attack
    {
        get { return _attack; }
        set { _attack = value; }
    }

    [SerializeField]
    private int _moveSpeed;
    public int MoveSpeed
    {
        get { return _moveSpeed; }
        set { _moveSpeed = value; }
    }

    [SerializeField]
    private UnitReward _reward;
    public UnitReward Reward
    {
        get { return _reward; }
    }

    [SerializeField]
    private WeaponConfig[] _weapons;
    public WeaponConfig[] Weapons
    {
        get { return _weapons; }
    }

    [SerializeField]
    private CAnimationConfig _deadAnim;
    public CAnimationConfig DeadAnim
    {
        get { return _deadAnim; }
    }

    [SerializeField]
    private Vector2 _collisionSize;
    public Vector2 CollisionSize
    {
        get { return _collisionSize; }
    }
}

[System.Serializable]
public struct UnitReward
{
    [SerializeField]
    private int _max;
    public int Max
    {
        get { return _max; }
        set { _max = value; }
    }

    [SerializeField]
    private int _min;
    public int Min
    {
        get { return _min; }
        set { _min = value; }
    }
}
