using NUnit.Framework;
using Unity.Collections;
using Unity.Jobs;
using DotsObserver.MVVM;

namespace DotsObserver.Tests.MVVM
{
    /// <summary>
    /// Тесты для NativeBatchDataDisposeHelper — асинхронного dispose массивов с вложенными NativeContainer.
    /// </summary>
    [TestFixture]
    public class NativeBatchDataDisposeHelperTests
    {
        [Test]
        public void DisposeAsync_UnmanagedArray_DisposesAfterJob()
        {
            var array = new NativeArray<int>(10, Allocator.TempJob);
            for (int i = 0; i < 10; i++) array[i] = i;

            var job = new DummyJob { Data = array };
            var handle = job.Schedule();

            var disposeHandle = NativeBatchDataDisposeHelper.DisposeAsync(ref array, handle);
            disposeHandle.Complete();

            Assert.IsFalse(array.IsCreated);
        }

        [Test]
        public void DisposeAsync_AlreadyDisposedArray_ReturnsInputDep()
        {
            var array = new NativeArray<int>(5, Allocator.TempJob);
            array.Dispose();

            var inputDep = new JobHandle();
            var result = NativeBatchDataDisposeHelper.DisposeAsync(ref array, inputDep);

            Assert.AreEqual(inputDep, result);
        }

        struct DummyJob : IJob
        {
            [Unity.Collections.ReadOnly]
            public NativeArray<int> Data;

            public void Execute()
            {
                // Ничего не делаем, просто держим ссылку
            }
        }
    }
}