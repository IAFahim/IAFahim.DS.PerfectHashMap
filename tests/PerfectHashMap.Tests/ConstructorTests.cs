extern alias product;
using product::Unity.Collections;
using System;
using System.Collections.Generic;
using Map = product::IAFahim.DS.PerfectHashMap.NativePerfectHashMap<int, int>;
using Xunit;

public sealed class ConstructorTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(64)]
    [InlineData(513)]
    public void MapOwnsItsCopyButNotTheInputs(int count)
    {
        var keys = new NativeArray<int>(count, Allocator.Persistent);
        var values = new NativeArray<int>(count, Allocator.Persistent);
        Map map = default;
        try
        {
            for (int i = 0; i < count; i++)
                (keys[i], values[i]) = (2 * i, i + 10);
            map = new Map(keys, values, -1, Allocator.Persistent);
            Assert.True(map.IsCreated);
            if (count > 0) values[0] = 123456;
            for (int i = 0; i < count; i++)
            {
                Assert.True(map.TryGetValue(2 * i, out var value));
                Assert.Equal(i + 10, value);
                map[2 * i] = i;
                Assert.Equal(i, map[2 * i]);
            }
            if (count != 1) Assert.False(map.TryGetValue(1, out _));
            map.Dispose();
            Assert.False(map.IsCreated);
            if (count > 0)
            {
                Assert.Equal(2 * (count - 1), keys[count - 1]);
                Assert.Equal(123456, values[0]);
            }
        }
        finally
        {
            map.Dispose();
            values.Dispose();
            keys.Dispose();
        }
    }

    [Fact]
    public void MissingKeyWithAnOccupiedHashSlotIsNotPresent()
    {
        var keys = new NativeArray<int>(1, Allocator.Persistent);
        var values = new NativeArray<int>(1, Allocator.Persistent);
        Map map = default;
        try
        {
            keys[0] = 7;
            values[0] = 42;
            map = new Map(keys, values, -1, Allocator.Persistent);
            Assert.True(map.TryGetValue(7, out var value));
            Assert.Equal(42, value);
            Assert.False(map.TryGetValue(8, out var missing));
            Assert.Equal(default, missing);
            map[7] = 0;
            Assert.True(map.TryGetValue(7, out var zero));
            Assert.Equal(0, zero);
            map[7] = -1;
            Assert.False(map.TryGetValue(7, out var empty));
            Assert.Equal(default, empty);
        }
        finally
        {
            map.Dispose();
            values.Dispose();
            keys.Dispose();
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(17)]
    [InlineData(73241)]
    public void LookupsMatchTheKeySetOnHitsAndOccupiedOrEmptyMisses(int seed)
    {
        const int count = 65;
        var rng = new Random(seed);
        var known = new Dictionary<int, int>();
        var keys = new NativeArray<int>(count, Allocator.Persistent);
        var values = new NativeArray<int>(count, Allocator.Persistent);
        Map map = default;
        try
        {
            int offset = rng.Next(-8000, 8000);
            for (int i = 0; i < count; i++)
            {
                int key = offset + 4 * i;
                int value = i % 8 == 0 ? 0 : rng.Next(1, int.MaxValue);
                known.Add(key, value);
                (keys[i], values[i]) = (key, value);
            }
            map = new Map(keys, values, -1, Allocator.Persistent);
            for (int query = offset - 1024; query <= offset + 1024; query++)
            {
                bool expected = known.TryGetValue(query, out int expectedValue);
                Assert.Equal(expected, map.TryGetValue(query, out var actual));
                Assert.Equal(expectedValue, actual);
            }
        }
        finally
        {
            map.Dispose();
            values.Dispose();
            keys.Dispose();
        }
    }

    [Fact]
    public void CollisionFreeSlotCanBeAddedUpdatedClearedAndReused()
    {
        var keys = new NativeArray<int>(2, Allocator.Persistent);
        var values = new NativeArray<int>(2, Allocator.Persistent);
        Map map = default;
        try
        {
            (keys[0], keys[1], values[0], values[1]) = (0, 2, 11, 22);
            map = new Map(keys, values, -1, Allocator.Persistent);
            Assert.False(map.TryGetValue(1, out var missing));
            Assert.Equal(default, missing);
            map[1] = 43;
            Assert.True(map.TryGetValue(1, out var inserted));
            Assert.Equal(43, inserted);
            map[1] = 0;
            Assert.True(map.TryGetValue(1, out var updated));
            Assert.Equal(0, updated);
            map[1] = -1;
            Assert.False(map.TryGetValue(1, out var cleared));
            Assert.Equal(default, cleared);
            map[5] = 17;
            Assert.True(map.TryGetValue(5, out var reused));
            Assert.Equal(17, reused);
            Assert.False(map.TryGetValue(1, out missing));
            Assert.Equal(default, missing);
            Assert.Equal(11, map[0]);
            Assert.Equal(22, map[2]);
        }
        finally
        {
            map.Dispose();
            values.Dispose();
            keys.Dispose();
        }
    }

    [Fact]
    public void AnAliasingWriteCannotOverwriteOrClearTheOccupiedSlot()
    {
        var keys = new NativeArray<int>(1, Allocator.Persistent);
        var values = new NativeArray<int>(1, Allocator.Persistent);
        Map map = default;
        try
        {
            (keys[0], values[0]) = (7, 42);
            map = new Map(keys, values, -1, Allocator.Persistent);
#if UNITY_DOTS_DEBUG
            Assert.Throws<ArgumentException>(() => { map[8] = 99; });
            Assert.Throws<ArgumentException>(() => { map[8] = -1; });
#else
            map[8] = 99;
            map[8] = -1;
#endif
            Assert.True(map.TryGetValue(7, out var original));
            Assert.Equal(42, original);
            Assert.False(map.TryGetValue(8, out var missing));
            Assert.Equal(default, missing);
        }
        finally
        {
            map.Dispose();
            values.Dispose();
            keys.Dispose();
        }
    }
}
