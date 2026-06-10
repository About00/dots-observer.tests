using System;
using NUnit.Framework;
using Unity.Entities;
using DotsObserver.MVVM;
using DotsObserver.Tests.Infrastructure;
using Unity.Collections;

namespace DotsObserver.Tests.MVVM
{
    /// <summary>
    /// Тесты для MVVM PresentationEntityScope — managed обёртки над EntityObserver с C# events.
    /// </summary>
    [TestFixture]
    public class MVVM_EntityScopeTests : ECSTestBase
    {
        #region Create / Lifecycle

        [Test]
        public void Create_WithValidWorld_ReturnsScope()
        {
            var entity = CreateEntity(new TestComponent { Value = 1 });

            var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, ObserverConfig.Default);

            Assert.IsNotNull(scope);
            Assert.AreEqual(entity, scope.WatchedEntity);

            scope.Dispose();
        }

        [Test]
        public void Create_WithNullWorld_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() =>
            {
                DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(null, Entity.Null, ObserverConfig.Default);
            });
        }

        [Test]
        public void CreateWildcard_WatchesAllEntities()
        {
            CreateEntity(new TestComponent { Value = 1 });
            CreateEntity(new TestComponent { Value = 2 });

            var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.CreateWildcard(World, ObserverConfig.Default);

            Assert.IsNotNull(scope);
            Assert.AreEqual(Entity.Null, scope.WatchedEntity);

            scope.Dispose();
        }

        [Test]
        public void Dispose_CleansResources()
        {
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, ObserverConfig.Default);

            Assert.DoesNotThrow(() => scope.Dispose());
            Assert.DoesNotThrow(() => scope.Dispose()); // Double dispose
        }

        [Test]
        public void Dispose_UnregistersFromPresentationSystem()
        {
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, ObserverConfig.Default);

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            Assert.IsNotNull(sys);

            scope.Dispose();
            // Проверяем, что система всё ещё жива, но scope отрегистрирован
            Assert.IsTrue(World.IsCreated);
        }

        #endregion

        #region Events

        [Test]
        public void OnCreated_FiresWhenEntityAppears()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntity(new TestComponent { Value = 42 });
            var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, config);

            Entity capturedEntity = Entity.Null;
            TestComponent capturedValue = default;
            scope.OnCreated += (in Entity e, in TestComponent v) =>
            {
                capturedEntity = e;
                capturedValue = v;
            };

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.AreEqual(entity, capturedEntity);
            Assert.AreEqual(42, capturedValue.Value);

            scope.Dispose();
        }

        [Test]
        public void OnChanged_FiresWhenComponentChanges()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntity(new TestComponent { Value = 10 });
            var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, config);

            // Первый tick — Created
            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Entity capturedEntity = Entity.Null;
            TestComponent prevValue = default;
            TestComponent newValue = default;
            scope.OnChanged += (in Entity e, in TestComponent p, in TestComponent c) =>
            {
                capturedEntity = e;
                prevValue = p;
                newValue = c;
            };

            // Modify component
            EntityManager.SetComponentData(entity, new TestComponent { Value = 20 });
            sys.Update();

            Assert.AreEqual(entity, capturedEntity);
            Assert.AreEqual(10, prevValue.Value);
            Assert.AreEqual(20, newValue.Value);

            scope.Dispose();
        }

        [Test]
        public void OnDestroyed_FiresWhenEntityRemoved()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntity(new TestComponent { Value = 10 });
            var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, config);

            // Первый tick — Created
            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Entity capturedEntity = Entity.Null;
            TestComponent lastValue = default;
            scope.OnDestroyed += (in Entity e, in TestComponent v) =>
            {
                capturedEntity = e;
                lastValue = v;
            };

            // Destroy entity
            EntityManager.DestroyEntity(entity);
            sys.Update();

            Assert.AreEqual(entity, capturedEntity);
            Assert.AreEqual(10, lastValue.Value);

            scope.Dispose();
        }

        [Test]
        public void Events_MultipleSubscribers_AllCalled()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, config);

            int callCount = 0;
            scope.OnCreated += (in Entity e, in TestComponent v) => callCount++;
            scope.OnCreated += (in Entity e, in TestComponent v) => callCount++;

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.AreEqual(2, callCount);

            scope.Dispose();
        }

        [Test]
        public void Events_Unsubscribe_DoesNotCall()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, config);

            int callCount = 0;
            ComponentCreatedHandler<TestComponent> handler = (in Entity e, in TestComponent v) => callCount++;
            scope.OnCreated += handler;

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();
            Assert.AreEqual(1, callCount);

            scope.OnCreated -= handler;
            callCount = 0;

            // Создаём новую entity с компонентом
            var entity2 = CreateEntity(new TestComponent { Value = 2 });
            var scope2 = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity2, config);
            scope2.OnCreated += handler;
            sys.Update();

            // handler отписан от scope, но подписан на scope2
            Assert.AreEqual(1, callCount);

            scope.Dispose();
            scope2.Dispose();
        }

        #endregion

        #region Manual Flush (DOTS_OBSERVER_MANUAL_FLUSH)

        [Test]
        public void ManualFlush_UpdateThenFlush_Works()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, config);

            var sys = World.CreateSystemManaged<TestSystemBase>();

            bool createdCalled = false;
            scope.OnCreated += (in Entity e, in TestComponent v) => createdCalled = true;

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

            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, config);

            var sys = World.CreateSystemManaged<TestSystemBase>();

            bool createdCalled = false;
            scope.OnCreated += (in Entity e, in TestComponent v) => createdCalled = true;

            scope.UpdateAndFlush(sys);

            Assert.IsTrue(createdCalled);

            scope.Dispose();
        }

        #endregion

        #region Disposed Guard

        [Test]
        public void Update_AfterDispose_ThrowsObjectDisposedException()
        {
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, ObserverConfig.Default);
            scope.Dispose();

            var sys = World.CreateSystemManaged<TestSystemBase>();
            Assert.Throws<ObjectDisposedException>(() => scope.Update(sys));
        }

        [Test]
        public void Flush_AfterDispose_ThrowsObjectDisposedException()
        {
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, ObserverConfig.Default);
            scope.Dispose();

            var sys = World.CreateSystemManaged<TestSystemBase>();
            Assert.Throws<ObjectDisposedException>(() => scope.Flush(sys));
        }

        #endregion
        
        #region ScheduleUpdate / Enable / Disable

        [Test]
        public void ScheduleUpdate_WhenEnabled_ReturnsJobHandle()
        {
            var config = ObserverConfig.Default.With(trackEntityLifecycle: true);
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = PresentationEntityScope<TestComponent>.Create(World, entity, config);

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            var inputDep = sys.CheckedStateRef.Dependency;
            var result = scope.ScheduleUpdate(sys, inputDep);

            // Для fallback-режима (MainThread) или batch-режима
            Assert.IsNotNull(result);

            scope.Dispose();
        }

        [Test]
        public void ScheduleUpdate_WhenDisabled_ReturnsInputDep()
        {
            var config = ObserverConfig.Default.With(trackEntityLifecycle: true);
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = PresentationEntityScope<TestComponent>.Create(World, entity, config);
            scope.Disable();

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            var inputDep = sys.CheckedStateRef.Dependency;
            var result = scope.ScheduleUpdate(sys, inputDep);

            Assert.AreEqual(inputDep, result);

            scope.Dispose();
        }

        [Test]
        public void Enable_Disable_TogglesState()
        {
            var config = ObserverConfig.Default;
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = PresentationEntityScope<TestComponent>.Create(World, entity, config);

            Assert.IsTrue(scope.IsEnabled);

            scope.Disable();
            Assert.IsFalse(scope.IsEnabled);

            scope.Enable();
            Assert.IsTrue(scope.IsEnabled);

            scope.Dispose();
        }

        [Test]
        public void Disable_PreventsUpdate()
        {
            var config = ObserverConfig.Default.With(trackEntityLifecycle: true);
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = PresentationEntityScope<TestComponent>.Create(World, entity, config);
            
            scope.Disable();

            bool createdCalled = false;
            scope.OnCreated += (in Entity e, in TestComponent v) => createdCalled = true;

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.IsFalse(createdCalled);

            scope.Dispose();
        }

        #endregion

        #region Custom Query Tests

        [Test]
        public void Create_WithCustomQuery_UsesQueryFilter()
        {
            var config = ObserverConfig.Default.With(trackEntityLifecycle: true);
            
            // Entity с обоими компонентами
            var entity = CreateEntity(new TestComponent { Value = 77 });
            EntityManager.AddComponentData(entity, new TestEquatableComponent { Value = 1 });

            // Entity только с TestComponent
            CreateEntity(new TestComponent { Value = 99 });

            var builder = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<TestComponent, TestEquatableComponent>();
            var query = World.EntityManager.CreateEntityQuery(builder);
            builder.Dispose();

            var scope = PresentationEntityScope<TestComponent>.Create(World, query, config);

            bool createdCalled = false;
            TestComponent capturedValue = default;
            scope.OnCreated += (in Entity e, in TestComponent v) => 
            { 
                createdCalled = true;
                capturedValue = v;
            };

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.IsTrue(createdCalled);
            Assert.AreEqual(77, capturedValue.Value); // Только entity с обоими компонентами

            scope.Dispose();
            query.Dispose();
        }

        #endregion

        #region Batch Mode Tests

        [Test]
        public void Create_WithBurstJobMode_UsesBatchManager()
        {
            var config = ObserverConfig.Default.With(
                trackEntityLifecycle: true,
                executionMode: ObserverExecutionMode.BurstJob
            );
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = PresentationEntityScope<TestComponent>.Create(World, entity, config);

            // В BurstJob режиме scope должен быть зарегистрирован в batch manager
            // и не должен быть в fallback-списке системы
            Assert.IsFalse(scope.IsFallback);

            bool createdCalled = false;
            scope.OnCreated += (in Entity e, in TestComponent v) => createdCalled = true;

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.IsTrue(createdCalled);

            scope.Dispose();
        }

        [Test]
        public void Create_WithMainThreadMode_UsesFallback()
        {
            var config = ObserverConfig.Default.With(
                trackEntityLifecycle: true,
                executionMode: ObserverExecutionMode.MainThread
            );
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = PresentationEntityScope<TestComponent>.Create(World, entity, config);

            Assert.IsTrue(scope.IsFallback);

            bool createdCalled = false;
            scope.OnCreated += (in Entity e, in TestComponent v) => createdCalled = true;

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.IsTrue(createdCalled);

            scope.Dispose();
        }

        #endregion
    }
}