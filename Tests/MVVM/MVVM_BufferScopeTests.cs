using System;
using NUnit.Framework;
using Unity.Entities;
using DotsObserver.MVVM;
using DotsObserver.Tests.Infrastructure;

namespace DotsObserver.Tests.MVVM
{
    /// <summary>
    /// Тесты для MVVM PresentationBufferScope — managed обёртки над BufferObserver с C# events.
    /// </summary>
    [TestFixture]
    public class MVVM_BufferScopeTests : ECSTestBase
    {
        #region Create / Lifecycle

        [Test]
        public void Create_WithValidWorld_ReturnsScope()
        {
            var entity = CreateEntityWithBuffer<TestBufferElement>();

            var scope = DotsObserver.MVVM.PresentationBufferScope<TestBufferElement>.Create(World, entity, ObserverConfig.Default);

            Assert.IsNotNull(scope);
            Assert.AreEqual(entity, scope.WatchedEntity);

            scope.Dispose();
        }

        [Test]
        public void Create_WithNullWorld_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() =>
            {
                DotsObserver.MVVM.PresentationBufferScope<TestBufferElement>.Create(null, Entity.Null, ObserverConfig.Default);
            });
        }

        [Test]
        public void CreateWildcard_WatchesAllEntities()
        {
            CreateEntityWithBuffer<TestBufferElement>();

            var scope = DotsObserver.MVVM.PresentationBufferScope<TestBufferElement>.CreateWildcard(World, ObserverConfig.Default);

            Assert.IsNotNull(scope);
            Assert.AreEqual(Entity.Null, scope.WatchedEntity);

            scope.Dispose();
        }

        [Test]
        public void Dispose_CleansResources()
        {
            var entity = CreateEntityWithBuffer<TestBufferElement>();
            var scope = DotsObserver.MVVM.PresentationBufferScope<TestBufferElement>.Create(World, entity, ObserverConfig.Default);

            Assert.DoesNotThrow(() => scope.Dispose());
            Assert.DoesNotThrow(() => scope.Dispose());
        }

        #endregion

        #region Events

        [Test]
        public void OnBufferCreated_FiresWhenBufferAppears()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntityWithBuffer<TestBufferElement>();
            var scope = DotsObserver.MVVM.PresentationBufferScope<TestBufferElement>.Create(World, entity, config);

            Entity capturedEntity = Entity.Null;
            scope.OnBufferCreated += (in Entity e) => capturedEntity = e;

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.AreEqual(entity, capturedEntity);

            scope.Dispose();
        }

        [Test]
        public void OnBufferChanged_FiresWhenBufferModified()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntityWithBuffer<TestBufferElement>();
            var scope = DotsObserver.MVVM.PresentationBufferScope<TestBufferElement>.Create(World, entity, config);

            // First tick — Created
            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Entity capturedEntity = Entity.Null;
            scope.OnBufferChanged += (in Entity e) => capturedEntity = e;

            // Modify buffer
            var buffer = EntityManager.GetBuffer<TestBufferElement>(entity);
            buffer.Add(new TestBufferElement { Value = 42 });

            sys.Update();

            Assert.AreEqual(entity, capturedEntity);

            scope.Dispose();
        }

        [Test]
        public void OnBufferDestroyed_FiresWhenBufferRemoved()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntityWithBuffer<TestBufferElement>();
            var scope = DotsObserver.MVVM.PresentationBufferScope<TestBufferElement>.Create(World, entity, config);

            // First tick — Created
            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Entity capturedEntity = Entity.Null;
            scope.OnBufferDestroyed += (in Entity e) => capturedEntity = e;

            // Remove buffer component
            EntityManager.RemoveComponent<TestBufferElement>(entity);

            sys.Update();

            Assert.AreEqual(entity, capturedEntity);

            scope.Dispose();
        }

        [Test]
        public void Events_MultipleSubscribers_AllCalled()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntityWithBuffer<TestBufferElement>();
            var scope = DotsObserver.MVVM.PresentationBufferScope<TestBufferElement>.Create(World, entity, config);

            int callCount = 0;
            scope.OnBufferCreated += (in Entity e) => callCount++;
            scope.OnBufferCreated += (in Entity e) => callCount++;

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.AreEqual(2, callCount);

            scope.Dispose();
        }

        #endregion

        #region Manual Flush

        [Test]
        public void ManualFlush_UpdateThenFlush_Works()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntityWithBuffer<TestBufferElement>();
            var scope = DotsObserver.MVVM.PresentationBufferScope<TestBufferElement>.Create(World, entity, config);

            var sys = World.CreateSystemManaged<TestSystemBase>();

            bool createdCalled = false;
            scope.OnBufferCreated += (in Entity e) => createdCalled = true;

            scope.Update(sys);
            scope.Flush(sys);

            Assert.IsTrue(createdCalled);

            scope.Dispose();
        }

        [Test]
        public void ManualFlush_UpdateAndFlush_Works()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntityWithBuffer<TestBufferElement>();
            var scope = DotsObserver.MVVM.PresentationBufferScope<TestBufferElement>.Create(World, entity, config);

            var sys = World.CreateSystemManaged<TestSystemBase>();

            bool createdCalled = false;
            scope.OnBufferCreated += (in Entity e) => createdCalled = true;

            scope.UpdateAndFlush(sys);

            Assert.IsTrue(createdCalled);

            scope.Dispose();
        }

        #endregion

        #region Disposed Guard

        [Test]
        public void Update_AfterDispose_ThrowsObjectDisposedException()
        {
            var entity = CreateEntityWithBuffer<TestBufferElement>();
            var scope = DotsObserver.MVVM.PresentationBufferScope<TestBufferElement>.Create(World, entity, ObserverConfig.Default);
            scope.Dispose();

            var sys = World.CreateSystemManaged<TestSystemBase>();
            Assert.Throws<ObjectDisposedException>(() => scope.Update(sys));
        }

        [Test]
        public void Flush_AfterDispose_ThrowsObjectDisposedException()
        {
            var entity = CreateEntityWithBuffer<TestBufferElement>();
            var scope = DotsObserver.MVVM.PresentationBufferScope<TestBufferElement>.Create(World, entity, ObserverConfig.Default);
            scope.Dispose();

            var sys = World.CreateSystemManaged<TestSystemBase>();
            Assert.Throws<ObjectDisposedException>(() => scope.Flush(sys));
        }

        #endregion
    }

    // public struct TestBufferElement : IBufferElementData
    // {
    //     public int Value;
    // }
}