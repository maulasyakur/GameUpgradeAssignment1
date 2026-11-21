using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceShooter
{
    /// <summary>Minimal pool for frequently spawned objects (projectiles, XP orbs, sparks).</summary>
    public class GameObjectPool<T> where T : Component
    {
        private readonly Func<T> create;
        private readonly Stack<T> free = new Stack<T>();

        public GameObjectPool(Func<T> create, int prewarm = 0)
        {
            this.create = create;
            for (int i = 0; i < prewarm; i++)
            {
                T item = create();
                item.gameObject.SetActive(false);
                free.Push(item);
            }
        }

        public T Get()
        {
            T item = null;
            while (free.Count > 0 && item == null) item = free.Pop();
            if (item == null) item = create();
            item.gameObject.SetActive(true);
            return item;
        }

        public void Release(T item)
        {
            if (item == null || !item.gameObject.activeSelf) return;
            item.gameObject.SetActive(false);
            free.Push(item);
        }
    }
}
