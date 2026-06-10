using System;
using NUnit.Framework;
using Unity.Entities;
using Unity.Jobs;
using DotsObserver.MVVM;
using DotsObserver.Tests.Infrastructure;

namespace DotsObserver.Tests.MVVM
{
    /// <summary>
    /// Тесты для BatchRegistry, ObserverBatchManager и связанных batch-структур.
    /// </summary>
    [TestFixture]
    public class BatchManagerTests : ECSTestBase
    {
        [TearDown]
        public override void TearDown()
        {
            // Очистка статических кешей между тестами
            base.TearDown();
        }

        #region BatchRegistry

        [Test]
        public void GetOrCreateComponentBatch_SameType_ReturnsSameInstance()
        {
            var batch1 = BatchRegistry.GetOrCreateComponentBatch<TestComponent>();
            var batch2 = BatchRegistry.GetOrCreateComponentBatch<TestComponent>();

            Assert.AreSame(batch1, batch2);
        }

        [Test]
        public void GetOrCreateComponentBatch_DifferentTypes_ReturnsDifferentInstances()
        {
            var batch1 = BatchRegistry.GetOrCreateComponentBatch<TestComponent>();
            var batch2 = BatchRegistry.GetOrCreateComponentBatch<TestEquatableComponent>();

            Assert.AreNotSame(batch1, batch2);
        }

        [Test]
        public void GetOrCreateBufferBatch_SameType_ReturnsSameInstance()
        {
            var batch1 = BatchRegistry.GetOrCreateBufferBatch<TestBufferElement>();
            var batch2 = BatchRegistry.GetOrCreateBufferBatch<TestBufferElement>();

            Assert.AreSame(batch1, batch2);
        }

        [Test]
        public void GetAllComponentBatches_EnumeratesCorrectly()
        {
            // Сначала создаём батчи
            var batch = BatchRegistry.GetOrCreateComponentBatch<TestComponent>();

            int count = 0;
            foreach (var b in BatchRegistry.GetAllComponentBatches())
                count++;

            Assert.GreaterOrEqual(count, 1);
        }

        #endregion

        #region ObserverBatchManager

        [Test]
        public void ObserverBatchManager_AddRemove_Works()
        {
            var manager = new ObserverBatchManager<TestComponent>();
            var config = ObserverConfig.Default.With(trackEntityLifecycle: true);
            
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = PresentationEntityScope<TestComponent>.Create(World, entity, config);

            Assert.AreEqual(0, manager.Count);
            
            manager.Add(scope);
            Assert.AreEqual(1, manager.Count);

            manager.Remove(scope);
            Assert.AreEqual(0, manager.Count);

            scope.Dispose();
        }

        [Test]
        public void ObserverBatchManager_ScheduleUpdate_WithNoScopes_ReturnsInputDep()
        {
            var manager = new ObserverBatchManager<TestComponent>();
            var sys = ObserverPresentationSystem.GetOrCreate(World);
            
            var inputDep = sys.CheckedStateRef.Dependency;
            var result = manager.ScheduleUpdate(sys, inputDep);

            Assert.AreEqual(inputDep, result);
        }

        #endregion

        #region ObserverBufferBatchManager

        [Test]
        public void ObserverBufferBatchManager_AddRemove_Works()
        {
            var manager = new ObserverBufferBatchManager<TestBufferElement>();
            var config = ObserverConfig.Default.With(trackEntityLifecycle: true);
            
            var entity = CreateEntityWithBuffer<TestBufferElement>();
            var scope = PresentationBufferScope<TestBufferElement>.Create(World, entity, config);

            Assert.AreEqual(0, manager.Count);
            
            manager.Add(scope);
            Assert.AreEqual(1, manager.Count);

            manager.Remove(scope);
            Assert.AreEqual(0, manager.Count);

            scope.Dispose();
        }

        #endregion
    }

    public struct TestEquatableComponent : IComponentData, System.IEquatable<TestEquatableComponent>
    {
        public int Value;

        public bool Equals(TestEquatableComponent other) => Value == other.Value;
        public override int GetHashCode() => Value.GetHashCode();
    }
}