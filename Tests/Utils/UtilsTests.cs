using NUnit.Framework;
using Unity.Collections;
using Unity.Entities;
using DotsObserver.Tests.Infrastructure;

namespace DotsObserver.Tests.Utils
{
    /// <summary>
    /// Тесты для утилит: BufferHashUtility, EventCapacityUtility.
    /// </summary>
    [TestFixture]
    public class UtilsTests : ECSTestBase
    {
        #region BufferHashUtility Tests

        [Test]
        public void ComputeHash_EmptyBuffer_ReturnsOffsetBasis()
        {
            var entity = CreateEntityWithBuffer<TestBufferElement>();
            var buffer = EntityManager.GetBuffer<TestBufferElement>(entity);

            uint hash = BufferHashUtility.ComputeFnv1aHash(buffer);

            Assert.AreEqual(BufferHashUtility.FnvOffsetBasis, hash);
        }

        [Test]
        public void ComputeHash_SameContent_SameHash()
        {
            var entity1 = CreateEntityWithBuffer<TestBufferElement>();
            var entity2 = CreateEntityWithBuffer<TestBufferElement>();

            var buffer1 = EntityManager.GetBuffer<TestBufferElement>(entity1);
            var buffer2 = EntityManager.GetBuffer<TestBufferElement>(entity2);

            buffer1.Add(new TestBufferElement { Value = 1 });
            buffer1.Add(new TestBufferElement { Value = 2 });
            buffer1.Add(new TestBufferElement { Value = 3 });

            buffer2.Add(new TestBufferElement { Value = 1 });
            buffer2.Add(new TestBufferElement { Value = 2 });
            buffer2.Add(new TestBufferElement { Value = 3 });

            uint hash1 = BufferHashUtility.ComputeFnv1aHash(buffer1);
            uint hash2 = BufferHashUtility.ComputeFnv1aHash(buffer2);

            Assert.AreEqual(hash1, hash2);
        }

        [Test]
        public void ComputeHash_DifferentContent_DifferentHash()
        {
            var entity1 = CreateEntityWithBuffer<TestBufferElement>();
            var entity2 = CreateEntityWithBuffer<TestBufferElement>();

            var buffer1 = EntityManager.GetBuffer<TestBufferElement>(entity1);
            var buffer2 = EntityManager.GetBuffer<TestBufferElement>(entity2);

            buffer1.Add(new TestBufferElement { Value = 1 });
            buffer2.Add(new TestBufferElement { Value = 99 });

            uint hash1 = BufferHashUtility.ComputeFnv1aHash(buffer1);
            uint hash2 = BufferHashUtility.ComputeFnv1aHash(buffer2);

            Assert.AreNotEqual(hash1, hash2);
        }

        [Test]
        public void ComputeHash_DifferentLength_DifferentHash()
        {
            var entity1 = CreateEntityWithBuffer<TestBufferElement>();
            var entity2 = CreateEntityWithBuffer<TestBufferElement>();

            var buffer1 = EntityManager.GetBuffer<TestBufferElement>(entity1);
            var buffer2 = EntityManager.GetBuffer<TestBufferElement>(entity2);

            buffer1.Add(new TestBufferElement { Value = 1 });
            buffer1.Add(new TestBufferElement { Value = 2 });

            buffer2.Add(new TestBufferElement { Value = 1 });

            uint hash1 = BufferHashUtility.ComputeFnv1aHash(buffer1);
            uint hash2 = BufferHashUtility.ComputeFnv1aHash(buffer2);

            Assert.AreNotEqual(hash1, hash2);
        }

        [Test]
        public void ComputeHash_SingleElement_NotOffsetBasis()
        {
            var entity = CreateEntityWithBuffer<TestBufferElement>();
            var buffer = EntityManager.GetBuffer<TestBufferElement>(entity);
            buffer.Add(new TestBufferElement { Value = 42 });

            uint hash = BufferHashUtility.ComputeFnv1aHash(buffer);

            Assert.AreNotEqual(BufferHashUtility.FnvOffsetBasis, hash);
        }

        #endregion

        #region EventCapacityUtility Tests

        [Test]
        public void TryReserveSlot_ZeroMax_AlwaysTrue()
        {
            var counter = new NativeArray<int>(1, Allocator.Temp);
            counter[0] = 0;

            bool result = EventCapacityUtility.TryReserveSlot(counter, 0);

            Assert.IsTrue(result);
            Assert.AreEqual(0, counter[0]); // Не должен инкрементироваться
        }

        [Test]
        public void TryReserveSlot_WithinLimit_ReturnsTrue()
        {
            var counter = new NativeArray<int>(1, Allocator.Temp);
            counter[0] = 0;

            bool result = EventCapacityUtility.TryReserveSlot(counter, 5);

            Assert.IsTrue(result);
            Assert.AreEqual(1, counter[0]);
        }

        [Test]
        public void TryReserveSlot_AtLimit_ReturnsTrue()
        {
            var counter = new NativeArray<int>(1, Allocator.Temp);
            counter[0] = 4;

            bool result = EventCapacityUtility.TryReserveSlot(counter, 5);

            Assert.IsTrue(result);
            Assert.AreEqual(5, counter[0]);
        }

        [Test]
        public void TryReserveSlot_OverLimit_ReturnsFalse()
        {
            var counter = new NativeArray<int>(1, Allocator.Temp);
            counter[0] = 5;

            bool result = EventCapacityUtility.TryReserveSlot(counter, 5);

            Assert.IsFalse(result);
            Assert.AreEqual(5, counter[0]); // Не должен инкрементироваться
        }

        [Test]
        public void TryReserveSlot_MultipleThreads_Concurrent()
        {
            var counter = new NativeArray<int>(1, Allocator.Temp);
            counter[0] = 0;

            int max = 100;
            int successCount = 0;

            // Симуляция конкурентного доступа
            System.Threading.Tasks.Parallel.For(0, 150, i =>
            {
                if (EventCapacityUtility.TryReserveSlot(counter, max))
                {
                    System.Threading.Interlocked.Increment(ref successCount);
                }
            });

            Assert.AreEqual(max, successCount);
            Assert.AreEqual(max, counter[0]);
        }

        #endregion
    }

    public struct TestBufferElement : IBufferElementData
    {
        public int Value;
    }
}