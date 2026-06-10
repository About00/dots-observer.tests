using NUnit.Framework;
using Unity.Collections;
using DotsObserver.Tests.Infrastructure;

namespace DotsObserver.Tests.Core
{
    /// <summary>
    /// Тесты для BufferObserver&lt;T&gt; — отслеживания изменений DynamicBuffer.
    /// </summary>
    [TestFixture]
    public class BufferObserverTests : ECSTestBase
    {
        private BufferObserver<TestBufferElement> _observer;

        public override void SetUp()
        {
            base.SetUp();
            _observer = new BufferObserver<TestBufferElement>();
        }

        public override void TearDown()
        {
            _observer.Dispose();
            base.TearDown();
        }

        #region OnCreate / Lifecycle

        [Test]
        public void OnCreate_InitializesState()
        {
            Assert.DoesNotThrow(() =>
            {
                _observer.OnCreate(ref TestSystem.GetSystemState(), ObserverConfig.Default);
            });
        }

        [Test]
        public void OnDestroy_DisposesResources()
        {
            _observer.OnCreate(ref TestSystem.GetSystemState(), ObserverConfig.Default);
            _observer.OnDestroy(ref TestSystem.GetSystemState());
            Assert.DoesNotThrow(() => _observer.Dispose());
        }

        #endregion

        #region Buffer Change Detection

        [Test]
        public void Update_BufferCreated_FiresCreatedEvent()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntityWithBuffer<TestBufferElement>();
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();

            var events = _observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(1, events.Length);
                Assert.AreEqual(ChangeEventType.Created, events[0].Type);
                Assert.AreEqual(entity, events[0].Entity);
            }
            finally
            {
                events.Dispose();
            }
        }

        [Test]
        public void Update_BufferContentChanged_FiresChangedEvent()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntityWithBuffer<TestBufferElement>();
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            // First tick — Created
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            _observer.FlushEvents(Allocator.Temp).Dispose();

            // Modify buffer
            var buffer = EntityManager.GetBuffer<TestBufferElement>(entity);
            buffer.Add(new TestBufferElement { Value = 42 });

            // Second tick — Changed
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();

            var events = _observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(1, events.Length);
                Assert.AreEqual(ChangeEventType.Changed, events[0].Type);
                Assert.AreEqual(entity, events[0].Entity);
            }
            finally
            {
                events.Dispose();
            }
        }

        [Test]
        public void Update_BufferLengthChanged_FiresChangedEvent()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntityWithBuffer<TestBufferElement>();
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            // First tick — Created
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            _observer.FlushEvents(Allocator.Temp).Dispose();

            // Add element
            var buffer = EntityManager.GetBuffer<TestBufferElement>(entity);
            buffer.Add(new TestBufferElement { Value = 1 });
            buffer.Add(new TestBufferElement { Value = 2 });

            // Second tick — Changed
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();

            var events = _observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(1, events.Length);
                Assert.AreEqual(ChangeEventType.Changed, events[0].Type);
            }
            finally
            {
                events.Dispose();
            }
        }

        [Test]
        public void Update_BufferUnchanged_NoEvent()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntityWithBuffer<TestBufferElement>();
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            // First tick — Created
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            _observer.FlushEvents(Allocator.Temp).Dispose();

            // Second tick — no changes
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();

            var events = _observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(0, events.Length);
            }
            finally
            {
                events.Dispose();
            }
        }

        [Test]
        public void Update_BufferDestroyed_FiresDestroyedEvent()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntityWithBuffer<TestBufferElement>();
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            // First tick — Created
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            _observer.FlushEvents(Allocator.Temp).Dispose();

            // Remove buffer component
            EntityManager.RemoveComponent<TestBufferElement>(entity);

            // Second tick — Destroyed
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();

            var events = _observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(1, events.Length);
                Assert.AreEqual(ChangeEventType.Destroyed, events[0].Type);
                Assert.AreEqual(entity, events[0].Entity);
            }
            finally
            {
                events.Dispose();
            }
        }

        [Test]
        public void Update_EntityDestroyed_FiresDestroyedEvent()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntityWithBuffer<TestBufferElement>();
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            // First tick — Created
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            _observer.FlushEvents(Allocator.Temp).Dispose();

            // Destroy entire entity
            EntityManager.DestroyEntity(entity);

            // Second tick — Destroyed
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();

            var events = _observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(1, events.Length);
                Assert.AreEqual(ChangeEventType.Destroyed, events[0].Type);
            }
            finally
            {
                events.Dispose();
            }
        }

        #endregion

        #region WatchedEntity Tests

        [Test]
        public void WatchedEntity_OnlyTracksSpecifiedEntity()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var watchedEntity = CreateEntityWithBuffer<TestBufferElement>();
            var otherEntity = CreateEntityWithBuffer<TestBufferElement>();

            _observer.OnCreate(ref TestSystem.GetSystemState(), config, watchedEntity);

            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();

            var events = _observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(1, events.Length);
                Assert.AreEqual(watchedEntity, events[0].Entity);
            }
            finally
            {
                events.Dispose();
            }
        }

        #endregion

        #region FlushToManagedEvents

        [Test]
        public void FlushToManagedEvents_DispatchesBufferEvents()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntityWithBuffer<TestBufferElement>();
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();

            BufferChangeEvent<TestBufferElement> captured = default;
            _observer.FlushToManagedEvents(evt => { captured = evt; });

            Assert.AreEqual(ChangeEventType.Created, captured.Type);
            Assert.AreEqual(entity, captured.Entity);
        }

        #endregion

        #region Metrics

        [Test]
        public void GetMetrics_ReturnsValidData()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            CreateEntityWithBuffer<TestBufferElement>();
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            _observer.FlushEvents(Allocator.Temp).Dispose();

            var metrics = _observer.GetMetrics();
            Assert.GreaterOrEqual(metrics.ProcessedThisFrame, 0);
            Assert.AreEqual(QueuePressureLevel.Normal, metrics.PressureLevel);
        }

        #endregion

        #region SystemBase API

        [Test]
        public void SystemBase_UpdateAndFlush_Works()
        {
            var system = World.CreateSystemManaged<TestSystemBase>();
            var observer = new BufferObserver<TestBufferElement>();
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            CreateEntityWithBuffer<TestBufferElement>();
            observer.OnCreate(system, config);

            var events = observer.UpdateAndFlush(system, Allocator.Temp);
            try
            {
                Assert.AreEqual(1, events.Length);
            }
            finally
            {
                events.Dispose();
                observer.Dispose();
            }
        }

        #endregion
        
        #region Enable/Disable Tests

        [Test]
        public void EnableDisable_TogglesState()
        {
            var config = ObserverConfig.Default.With(trackEntityLifecycle: true);
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            Assert.IsTrue(_observer.IsEnabled);
            
            _observer.SetEnabled(false);
            Assert.IsFalse(_observer.IsEnabled);
        }

        [Test]
        public void ScheduleUpdate_ExecutesJob()
        {
            var config = ObserverConfig.Default.With(trackEntityLifecycle: true);
            CreateEntityWithBuffer<TestBufferElement>();
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            var inputDep = TestSystem.GetSystemState().Dependency;
            var result = _observer.ScheduleUpdate(TestSystem, inputDep);
            
            // Должен вернуть новый JobHandle (не тот же)
            Assert.AreNotEqual(inputDep, result);
            
            result.Complete();
        }

        #endregion
    }
}
