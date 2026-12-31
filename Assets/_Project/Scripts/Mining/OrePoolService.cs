using System;
using UnityEngine;
using UnityEngine.Pool;
using Object = UnityEngine.Object;

public sealed class OrePoolService : IDisposable
{
    private readonly ObjectPool<OreView> _pool;
    private bool _isDisposed;

    public int CountActive => !_isDisposed && _pool != null ? _pool.CountActive : 0;
    public int CountInactive => !_isDisposed && _pool != null ? _pool.CountInactive : 0;

    public OrePoolService(OreView prefab, Transform parent, int defaultCapacity, int maxSize)
    {
        if (prefab == null)
        {
            Debug.LogError("OrePoolService에 OreView 프리팹이 필요합니다.");
            return;
        }

        maxSize = Math.Max(1, maxSize);
        defaultCapacity = Math.Min(Math.Max(0, defaultCapacity), maxSize);

        _pool = new ObjectPool<OreView>(
            createFunc: () => Object.Instantiate(prefab, parent),
            actionOnGet: OnGet,
            actionOnRelease: OnRelease,
            actionOnDestroy: OnDestroy,
            collectionCheck: true,
            defaultCapacity: defaultCapacity,
            maxSize: maxSize);
    }

    public OreView Get()
    {
        return !_isDisposed && _pool != null ? _pool.Get() : null;
    }

    public void Release(OreView view)
    {
        if (view == null || _pool == null)
        {
            return;
        }

        if (_isDisposed)
        {
            // Clear는 대여 중인 뷰를 회수하지 않으므로 뒤늦은 반환도 정리한다.
            OnRelease(view);
            OnDestroy(view);
            return;
        }

        _pool.Release(view);
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _pool?.Clear();
    }

    private static void OnGet(OreView view)
    {
        view.gameObject.SetActive(true);
    }

    private static void OnRelease(OreView view)
    {
        // 다음 대여에서 이전 광석의 데이터와 표시가 남지 않도록 연결도 해제한다.
        view.Bind(null);
        view.gameObject.SetActive(false);
    }

    private static void OnDestroy(OreView view)
    {
        Object.Destroy(view.gameObject);
    }
}
