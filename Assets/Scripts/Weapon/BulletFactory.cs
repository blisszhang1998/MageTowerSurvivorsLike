using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BulletFactory : GameBaseComponent
{
    [SerializeField]
    private Bullet _template;
    [SerializeField]
    private Transform _bulletParent;

    private static readonly Vector3 DefaultGeneratePosition = new Vector3(-1000, -1000, 0);
    private static BulletFactory Instance;

    private Stack<Bullet> _pool;

    public override void Init()
    {
        _pool = new();
        Instance = this;
    }
    public static Bullet SpawnBullet()
    {
        if (Instance == null)
            return null;

        Bullet bullet;
        if (Instance._pool.TryPeek(out _))
        {
            bullet = Instance._pool.Pop();
        }
        else
        {
            bullet = Instantiate(Instance._template, Instance._bulletParent);
        }

        bullet.transform.position = DefaultGeneratePosition;
        return bullet;
    }

    public static void RecycleBullet(Bullet bullet)
    {
        bullet.transform.position = DefaultGeneratePosition;
        Instance._pool.Push(bullet);
    }

    private void DestroyBulletsInPool()
    {
        if (_pool == null) return;
        while(_pool.TryPop(out var bullet))
        {
            Destroy(bullet.gameObject);
        }
    }

    public override void UnInit()
    {
        DestroyBulletsInPool();
        _pool = null;
        Instance = null;
    }
}
