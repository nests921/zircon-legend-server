using System.Runtime.CompilerServices;

namespace Server.Common.Pooling
{
    public interface IPoolable
    {
        void Reset();
    }

    public sealed class ObjectPool<T> where T : class, IPoolable, new()
    {
        private readonly T?[] _items;
        private readonly int _capacity;

        public ObjectPool(int capacity = 256)
        {
            _capacity = capacity;
            _items = new T?[capacity];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T Rent()
        {
            for (int i = 0; i < _capacity; i++)
            {
                var item = Interlocked.Exchange(ref _items[i], null);
                if (item != null) { item.Reset(); return item; }
            }
            return new T();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Return(T item)
        {
            for (int i = 0; i < _capacity; i++)
            {
                if (Interlocked.CompareExchange(ref _items[i], item, null) == null)
                    return;
            }
        }
    }
}
