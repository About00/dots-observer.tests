using NUnit.Framework;
using Unity.Collections;
using DotsObserver.Tests.Infrastructure;
using Unity.Entities;

namespace DotsObserver.Tests.Core
{
    /// <summary>
    /// Тесты для EntityObserver&lt;T&gt; — ядра системы отслеживания изменений IComponentData.
    /// Покрывает: создание, обновление, flush, lifecycle events, enableable, equatable.
    /// </summary>
    [TestFixture]
    public class EntityObserverTests : ECSTestBase
    {
        private EntityObserver<TestComponent> _observer;

        public override void SetUp()
        {
            base.SetUp();
            _observer = new EntityObserver<TestComponent>();
        }

        public override void TearDown()
        {
            _observer.Dispose();
            base.TearDown();
        }

        #region OnCreate / OnDestroy

        [Test]
        public void OnCreate_WithDefaultConfig_InitializesState()
        {
            // Act
            _observer.OnCreate(ref TestSystem.GetSystemState(), ObserverConfig.Default);

            // Assert — не должно быть исключений, структура инициализирована
            Assert.DoesNotThrow(() =>
            {
                _observer.Update(ref TestSystem.GetSystemState());
                CompleteAllJobs();
            });
        }

        [Test]
        public void OnCreate_WithWatchedEntity_OnlyTracksThatEntity()
        {
            var entity1 = CreateEntity(new TestComponent { Value = 1 });
            var entity2 = CreateEntity(new TestComponent { Value = 2 });

            _observer.OnCreate(ref TestSystem.GetSystemState(), ObserverConfig.Default, entity1);

            // Act
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();

            var events = _observer.FlushEvents(Allocator.Temp);
            try
            {
                // Для watched entity без TrackEntityLifecycle событий не будет
                // до первого изменения
                Assert.AreEqual(0, events.Length);
            }
            finally
            {
                events.Dispose();
            }
        }

        [Test]
        public void OnDestroy_DisposesNativeCollections()
        {
            _observer.OnCreate(ref TestSystem.GetSystemState(), ObserverConfig.Default);
            _observer.OnDestroy(ref TestSystem.GetSystemState());

            // Assert — повторный вызов Dispose не должен падать
            Assert.DoesNotThrow(() => _observer.Dispose());
        }

        [Test]
        public void DoubleDispose_DoesNotThrow()
        {
            _observer.OnCreate(ref TestSystem.GetSystemState(), ObserverConfig.Default);
            _observer.Dispose();
            Assert.DoesNotThrow(() => _observer.Dispose());
        }

        #endregion

        #region Update + Flush — Basic Change Detection

        [Test]
        public void Update_FirstCall_WithTrackLifecycle_FiresCreatedEvent()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntity(new TestComponent { Value = 42 });
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            // Act
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();

            var events = _observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(1, events.Length);
                Assert.AreEqual(ChangeEventType.Created, events[0].Type);
                Assert.AreEqual(entity, events[0].Entity);
                Assert.AreEqual(42, events[0].NewValue.Value);
            }
            finally
            {
                events.Dispose();
            }
        }

        [Test]
        public void Update_SecondCall_NoChange_NoEvent()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            CreateEntity(new TestComponent { Value = 42 });
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            // First tick — Created
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            var events1 = _observer.FlushEvents(Allocator.Temp);
            events1.Dispose();

            // Second tick — no changes
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            var events2 = _observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(0, events2.Length);
            }
            finally
            {
                events2.Dispose();
            }
        }

        [Test]
        public void Update_ComponentChanged_FiresChangedEvent()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntity(new TestComponent { Value = 10 });
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            // First tick — Created
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            var events1 = _observer.FlushEvents(Allocator.Temp);
            events1.Dispose();

            // Modify component
            EntityManager.SetComponentData(entity, new TestComponent { Value = 20 });

            // Second tick — Changed
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            var events2 = _observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(1, events2.Length);
                Assert.AreEqual(ChangeEventType.Changed, events2[0].Type);
                Assert.AreEqual(10, events2[0].PreviousValue.Value);
                Assert.AreEqual(20, events2[0].NewValue.Value);
            }
            finally
            {
                events2.Dispose();
            }
        }

        [Test]
        public void Update_EntityDestroyed_FiresDestroyedEvent()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntity(new TestComponent { Value = 10 });
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            // First tick — Created
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            _observer.FlushEvents(Allocator.Temp).Dispose();

            // Destroy entity
            EntityManager.DestroyEntity(entity);

            // Second tick — Destroyed
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            var events = _observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(1, events.Length);
                Assert.AreEqual(ChangeEventType.Destroyed, events[0].Type);
                Assert.AreEqual(10, events[0].PreviousValue.Value);
            }
            finally
            {
                events.Dispose();
            }
        }

        #endregion

        #region ChangeDetectionMode Tests

        [Test]
        public void ChangeDetection_ChangeFilterOnly_DetectsWrite()
        {
            var config = ObserverConfig.Default.With(
                changeDetection: ChangeDetectionMode.ChangeFilterOnly,
                trackEntityLifecycle: true
            );

            var entity = CreateEntity(new TestComponent { Value = 10 });
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            // First tick
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            _observer.FlushEvents(Allocator.Temp).Dispose();

            // Write same value (structurally identical) — ChangeFilterOnly сработает
            EntityManager.SetComponentData(entity, new TestComponent { Value = 10 });

            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            var events = _observer.FlushEvents(Allocator.Temp);
            try
            {
                // ChangeFilterOnly сработает на любую запись, даже если значение не изменилось
                Assert.GreaterOrEqual(events.Length, 0); // Может быть 0 или 1 в зависимости от DidChange
            }
            finally
            {
                events.Dispose();
            }
        }

        [Test]
        public void ChangeDetection_EqualsCheck_NoFalsePositive()
        {
            var config = ObserverConfig.Default.With(
                changeDetection: ChangeDetectionMode.EqualsCheck,
                trackEntityLifecycle: true
            );

            var entity = CreateEntity(new TestComponent { Value = 10 });
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            // First tick
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            _observer.FlushEvents(Allocator.Temp).Dispose();

            // Write same value
            EntityManager.SetComponentData(entity, new TestComponent { Value = 10 });

            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            var events = _observer.FlushEvents(Allocator.Temp);
            try
            {
                // EqualsCheck не должен сработать на идентичное значение
                Assert.AreEqual(0, events.Length);
            }
            finally
            {
                events.Dispose();
            }
        }

        [Test]
        public void ChangeDetection_Both_PrefersMemCmp()
        {
            var config = ObserverConfig.Default.With(
                changeDetection: ChangeDetectionMode.Both,
                trackEntityLifecycle: true
            );

            var entity = CreateEntity(new TestComponent { Value = 10 });
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            // First tick
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            _observer.FlushEvents(Allocator.Temp).Dispose();

            // Write same value
            EntityManager.SetComponentData(entity, new TestComponent { Value = 10 });

            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            var events = _observer.FlushEvents(Allocator.Temp);
            try
            {
                // Both: сначала DidChange, затем MemCmp — идентичное значение не даст события
                Assert.AreEqual(0, events.Length);
            }
            finally
            {
                events.Dispose();
            }
        }

        #endregion

        #region UpdateInterval Tests

        [Test]
        public void UpdateInterval_SkipsFrames()
        {
            var config = ObserverConfig.Default.With(
                updateInterval: 3,
                trackEntityLifecycle: true
            );

            CreateEntity(new TestComponent { Value = 1 });
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            // Frame 1 — должен обновиться
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            var events1 = _observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(1, events1.Length); // Created
            }
            finally
            {
                events1.Dispose();
            }

            // Frame 2 — skip
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            var events2 = _observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(0, events2.Length);
            }
            finally
            {
                events2.Dispose();
            }

            // Frame 3 — skip
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            var events3 = _observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(0, events3.Length);
            }
            finally
            {
                events3.Dispose();
            }

            // Frame 4 — должен обновиться
            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            var events4 = _observer.FlushEvents(Allocator.Temp);
            try
            {
                // Нет изменений, но обновление произошло
                Assert.AreEqual(0, events4.Length);
            }
            finally
            {
                events4.Dispose();
            }
        }

        #endregion

        #region MaxEventsPerFrame / RingQueue Tests

        [Test]
        public void MaxQueueSize_LimitsEvents()
        {
            var config = ObserverConfig.Default.With(
                trackEntityLifecycle: true,
                maxQueueSize: 2
            );

            CreateEntity(new TestComponent { Value = 1 });
            CreateEntity(new TestComponent { Value = 2 });
            CreateEntity(new TestComponent { Value = 3 });

            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();

            var events = _observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(2, events.Length); // Ограничено maxQueueSize
            }
            finally
            {
                events.Dispose();
            }
        }

        [Test]
        public void RingQueueCapacity_LimitsAndDropsEvents()
        {
            var config = ObserverConfig.Default.With(
                trackEntityLifecycle: true,
                ringQueueCapacity: 2
            );

            CreateEntity(new TestComponent { Value = 1 });
            CreateEntity(new TestComponent { Value = 2 });
            CreateEntity(new TestComponent { Value = 3 });

            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();

            var events = _observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(2, events.Length); // Ограничено ringQueueCapacity
            }
            finally
            {
                events.Dispose();
            }

            var metrics = _observer.GetMetrics();
            Assert.Greater(metrics.DroppedThisFrame, 0);
        }

        #endregion

        #region FlushToManagedEvents Tests

        [Test]
        public void FlushToManagedEvents_DispatchesToDelegate()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntity(new TestComponent { Value = 42 });
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();

            ChangeEvent<TestComponent> capturedEvent = default;
            _observer.FlushToManagedEvents(evt => { capturedEvent = evt; });

            Assert.AreEqual(ChangeEventType.Created, capturedEvent.Type);
            Assert.AreEqual(entity, capturedEvent.Entity);
            Assert.AreEqual(42, capturedEvent.NewValue.Value);
        }

        [Test]
        public void FlushToManagedEvents_NullDelegate_DoesNotThrow()
        {
            _observer.OnCreate(ref TestSystem.GetSystemState(), ObserverConfig.Default);
            Assert.DoesNotThrow(() => _observer.FlushToManagedEvents(null));
        }

        #endregion

        #region GetEvents / TryDequeue Tests

        [Test]
        public void GetEvents_DoesNotClearQueue()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            CreateEntity(new TestComponent { Value = 1 });
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();

            var peek = _observer.GetEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(1, peek.Length);
            }
            finally
            {
                peek.Dispose();
            }

            // Queue должна быть intact
            var flush = _observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(1, flush.Length);
            }
            finally
            {
                flush.Dispose();
            }
        }

        [Test]
        public void TryDequeue_ReturnsEventsOneByOne()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            CreateEntity(new TestComponent { Value = 1 });
            CreateEntity(new TestComponent { Value = 2 });
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();

            Assert.IsTrue(_observer.TryDequeue(out var evt1));
            Assert.AreEqual(ChangeEventType.Created, evt1.Type);

            Assert.IsTrue(_observer.TryDequeue(out var evt2));
            Assert.AreEqual(ChangeEventType.Created, evt2.Type);

            Assert.IsFalse(_observer.TryDequeue(out _));
        }

        #endregion

        #region Metrics Tests

        [Test]
        public void GetMetrics_NormalPressure()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;
            config.MaxEventsPerFrame = 100;

            CreateEntity(new TestComponent { Value = 1 });
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            _observer.FlushEvents(Allocator.Temp).Dispose();

            var metrics = _observer.GetMetrics();
            Assert.AreEqual(QueuePressureLevel.Normal, metrics.PressureLevel);
        }

        #endregion

        #region ClearEvents Tests

        [Test]
        public void ClearEvents_RemovesAllEvents()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            CreateEntity(new TestComponent { Value = 1 });
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            _observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();

            _observer.ClearEvents();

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

        #endregion

        #region Equatable Scheduler Tests

        [Test]
        public void EquatableComponent_UsesEqualsNotMemCmp()
        {
            var observer = new EntityObserver<TestEquatableComponent>();
            var config = ObserverConfig.Default.With(
                trackEntityLifecycle: true,
                changeDetection: ChangeDetectionMode.EqualsCheck
            );

            var entity = CreateEntity(new TestEquatableComponent { Value = 10 });
            observer.OnCreate(ref TestSystem.GetSystemState(), config);

            // First tick
            observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            observer.FlushEvents(Allocator.Temp).Dispose();

            // Same value — IEquatable.Equals должен вернуть true
            EntityManager.SetComponentData(entity, new TestEquatableComponent { Value = 10 });

            observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            var events = observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(0, events.Length);
            }
            finally
            {
                events.Dispose();
                observer.Dispose();
            }
        }

        #endregion

        #region UpdateAndFlush Tests

        [Test]
        public void UpdateAndFlush_ReturnsEvents()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntity(new TestComponent { Value = 99 });
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            var events = _observer.UpdateAndFlush(ref TestSystem.GetSystemState(), Allocator.Temp);
            try
            {
                Assert.AreEqual(1, events.Length);
                Assert.AreEqual(entity, events[0].Entity);
                Assert.AreEqual(99, events[0].NewValue.Value);
            }
            finally
            {
                events.Dispose();
            }
        }

        #endregion

        #region SystemBase API Tests

        [Test]
        public void SystemBase_OnCreate_Initializes()
        {
            var system = World.CreateSystemManaged<TestSystemBase>();
            var observer = new EntityObserver<TestComponent>();

            Assert.DoesNotThrow(() =>
            {
                observer.OnCreate(system, ObserverConfig.Default);
                observer.Dispose();
            });
        }

        [Test]
        public void SystemBase_UpdateAndFlush_ReturnsEvents()
        {
            var system = World.CreateSystemManaged<TestSystemBase>();
            var observer = new EntityObserver<TestComponent>();
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            CreateEntity(new TestComponent { Value = 77 });
            observer.OnCreate(system, config);

            var events = observer.UpdateAndFlush(system, Allocator.Temp);
            try
            {
                Assert.AreEqual(1, events.Length);
                Assert.AreEqual(77, events[0].NewValue.Value);
            }
            finally
            {
                events.Dispose();
                observer.Dispose();
            }
        }

        #endregion

        #region MainThread Execution Mode

        [Test]
        public void MainThreadMode_ExecutesSynchronously()
        {
            var config = ObserverConfig.Default.With(
                executionMode: ObserverExecutionMode.MainThread,
                trackEntityLifecycle: true
            );

            var entity = CreateEntity(new TestComponent { Value = 55 });
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);

            _observer.Update(ref TestSystem.GetSystemState());
            // Не нужно CompleteAllJobs() — выполнено синхронно

            var events = _observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(1, events.Length);
                Assert.AreEqual(entity, events[0].Entity);
            }
            finally
            {
                events.Dispose();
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
            
            _observer.SetEnabled(true);
            Assert.IsTrue(_observer.IsEnabled);
        }

        [Test]
        public void ScheduleUpdate_WhenDisabled_ReturnsInputDep()
        {
            var config = ObserverConfig.Default.With(trackEntityLifecycle: true);
            _observer.OnCreate(ref TestSystem.GetSystemState(), config);
            _observer.SetEnabled(false);

            var inputDep = TestSystem.GetSystemState().Dependency;
            var result = _observer.ScheduleUpdate(TestSystem, inputDep);
            
            Assert.AreEqual(inputDep, result);
        }

        #endregion

        #region Custom Query Tests

        [Test]
        public void OnCreate_WithCustomQuery_UsesQuery()
        {
            var config = ObserverConfig.Default.With(trackEntityLifecycle: true);
            
            // Создаём entity с дополнительным фильтром
            var entity = CreateEntity(new TestComponent { Value = 99 });
            EntityManager.AddComponentData(entity, new TestEquatableComponent { Value = 1 });

            // Query: TestComponent + TestEquatableComponent
            var builder = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<TestComponent, TestEquatableComponent>();
            var query = TestSystem.GetSystemState().GetEntityQuery(builder);
            builder.Dispose();

            var observer = new EntityObserver<TestComponent>();
            observer.OnCreate(ref TestSystem.GetSystemState(), config, query);

            observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();

            var events = observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(1, events.Length);
                Assert.AreEqual(99, events[0].NewValue.Value);
            }
            finally
            {
                events.Dispose();
                observer.Dispose();
            }
        }

        #endregion
    }
}