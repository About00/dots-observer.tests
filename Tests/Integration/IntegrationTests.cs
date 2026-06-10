using System;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Collections;
using Unity.Entities;
using DotsObserver;
using DotsObserver.MVVM;
using DotsObserver.Tests.Infrastructure;

namespace DotsObserver.Tests.Integration
{
    /// <summary>
    /// Интеграционные тесты — end-to-end сценарии использования DotsObserver.
    /// </summary>
    [TestFixture]
    public class IntegrationTests : ECSTestBase
    {
        #region End-to-End: Entity Lifecycle

        [Test]
        public void FullLifecycle_Create_Change_Destroy()
        {
            var config = ObserverConfig.Default.With(
                trackEntityLifecycle: true,
                changeDetection: ChangeDetectionMode.Both
            );

            var observer = new EntityObserver<TestComponent>();
            observer.OnCreate(ref TestSystem.GetSystemState(), config);

            var events = new List<ChangeEvent<TestComponent>>();

            // 1. Create
            var entity = CreateEntity(new TestComponent { Value = 10 });
            observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            CollectEvents(observer, events);

            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(ChangeEventType.Created, events[0].Type);
            Assert.AreEqual(10, events[0].NewValue.Value);

            // 2. Change
            events.Clear();
            EntityManager.SetComponentData(entity, new TestComponent { Value = 20 });
            observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            CollectEvents(observer, events);

            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(ChangeEventType.Changed, events[0].Type);
            Assert.AreEqual(10, events[0].PreviousValue.Value);
            Assert.AreEqual(20, events[0].NewValue.Value);

            // 3. Destroy
            events.Clear();
            EntityManager.DestroyEntity(entity);
            observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            CollectEvents(observer, events);

            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(ChangeEventType.Destroyed, events[0].Type);
            Assert.AreEqual(20, events[0].PreviousValue.Value);

            observer.Dispose();
        }

        [Test]
        public void FullLifecycle_MultipleEntities()
        {
            var config = ObserverConfig.Default.With(
                trackEntityLifecycle: true,
                maxEventsPerFrame: 100
            );

            var observer = new EntityObserver<TestComponent>();
            observer.OnCreate(ref TestSystem.GetSystemState(), config);

            var events = new List<ChangeEvent<TestComponent>>();

            // Create 5 entities
            var entities = new List<Entity>();
            for (int i = 0; i < 5; i++)
            {
                entities.Add(CreateEntity(new TestComponent { Value = i }));
            }

            observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            CollectEvents(observer, events);

            Assert.AreEqual(5, events.Count);
            for (int i = 0; i < 5; i++)
            {
                Assert.AreEqual(ChangeEventType.Created, events[i].Type);
            }

            // Change all
            events.Clear();
            for (int i = 0; i < 5; i++)
            {
                EntityManager.SetComponentData(entities[i], new TestComponent { Value = i + 100 });
            }

            observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            CollectEvents(observer, events);

            Assert.AreEqual(5, events.Count);
            for (int i = 0; i < 5; i++)
            {
                Assert.AreEqual(ChangeEventType.Changed, events[i].Type);
                Assert.AreEqual(i + 100, events[i].NewValue.Value);
            }

            // Destroy 2
            events.Clear();
            EntityManager.DestroyEntity(entities[0]);
            EntityManager.DestroyEntity(entities[1]);

            observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            CollectEvents(observer, events);

            Assert.AreEqual(2, events.Count);
            Assert.AreEqual(ChangeEventType.Destroyed, events[0].Type);
            Assert.AreEqual(ChangeEventType.Destroyed, events[1].Type);

            observer.Dispose();
        }

        #endregion

        #region End-to-End: Buffer Lifecycle

        [Test]
        public void FullBufferLifecycle_Create_Modify_Destroy()
        {
            var config = ObserverConfig.Default.With(trackEntityLifecycle: true);
            var observer = new BufferObserver<TestBufferElement>();
            observer.OnCreate(ref TestSystem.GetSystemState(), config);

            var events = new List<BufferChangeEvent<TestBufferElement>>();

            // 1. Create
            var entity = CreateEntityWithBuffer<TestBufferElement>();
            observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            CollectBufferEvents(observer, events);

            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(ChangeEventType.Created, events[0].Type);

            // 2. Modify (add elements)
            events.Clear();
            var buffer = EntityManager.GetBuffer<TestBufferElement>(entity);
            buffer.Add(new TestBufferElement { Value = 1 });
            buffer.Add(new TestBufferElement { Value = 2 });

            observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            CollectBufferEvents(observer, events);

            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(ChangeEventType.Changed, events[0].Type);

            // 3. Destroy
            events.Clear();
            EntityManager.RemoveComponent<TestBufferElement>(entity);

            observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            CollectBufferEvents(observer, events);

            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(ChangeEventType.Destroyed, events[0].Type);

            observer.Dispose();
        }

        #endregion

        #region End-to-End: MVVM ViewModel

        [Test]
        public void MVVM_ViewModel_BindsAndUpdates()
        {
            var vm = new TestViewModel();
            vm.Initialize(World);

            var entity = CreateEntity(new TestComponent { Value = 10 });
            int propertyValue = 0;

            var binding = vm.BindProperty<TestComponent, int>(
                entity,
                () => propertyValue,
                v => propertyValue = v,
                "Value",
                c => c.Value
            );

            Assert.AreEqual(10, propertyValue);

            EntityManager.SetComponentData(entity, new TestComponent { Value = 25 });
            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.AreEqual(25, propertyValue);

            binding.Dispose();
            vm.Dispose();
        }

        [Test]
        public void MVVM_ViewModel_PropertyChanged_RaisesINotify()
        {
            var vm = new TestViewModel();
            vm.Initialize(World);

            var entity = CreateEntity(new TestComponent { Value = 10 });
            var prop = vm.CreateProperty<TestComponent>(entity, "TestValue");

            string changedProperty = null;
            vm.PropertyChanged += (sender, args) => changedProperty = args.PropertyName;

            EntityManager.SetComponentData(entity, new TestComponent { Value = 20 });
            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.AreEqual("TestValue", changedProperty);
            Assert.AreEqual(20, prop.Value.Value);

            vm.Dispose();
        }

        #endregion

        #region End-to-End: Builder + Group

        [Test]
        public void Builder_CreatesGroup_WithMultipleTypes()
        {
            using var builder = new DotsObserver.MVVM.PresentationEntityScopeBuilder(World, ObserverConfig.Default.With(trackEntityLifecycle: true));

            var entity1 = CreateEntity(new TestComponent { Value = 1 });
            var entity2 = CreateEntityWithBuffer<TestBufferElement>();

            int componentCreated = 0;
            int bufferCreated = 0;
            
            void OnTestComponentCreated(in Entity e, in TestComponent v) => componentCreated++;
            void OnTestBufferCreated(in Entity e) => bufferCreated++;
            
            builder.Watch<TestComponent>(entity1, onCreated: OnTestComponentCreated);
            builder.WatchBuffer<TestBufferElement>(entity2, onCreated: OnTestBufferCreated);

            var group = builder.Build();

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.AreEqual(1, componentCreated);
            Assert.AreEqual(1, bufferCreated);
            Assert.AreEqual(2, group.Count);

            group.Dispose();
        }

        #endregion

        #region End-to-End: Stress Test

        [Test]
        public void Stress_100Entities_ManyChanges()
        {
            var config = ObserverConfig.Default.With(
                trackEntityLifecycle: true,
                maxEventsPerFrame: 1000
            );

            var observer = new EntityObserver<TestComponent>();
            observer.OnCreate(ref TestSystem.GetSystemState(), config);

            var entities = new List<Entity>();
            for (int i = 0; i < 100; i++)
            {
                entities.Add(CreateEntity(new TestComponent { Value = i }));
            }

            // First tick — 100 Created events
            observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            var events1 = observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(100, events1.Length);
            }
            finally
            {
                events1.Dispose();
            }

            // Modify all
            for (int i = 0; i < 100; i++)
            {
                EntityManager.SetComponentData(entities[i], new TestComponent { Value = i + 1000 });
            }

            observer.Update(ref TestSystem.GetSystemState());
            CompleteAllJobs();
            var events2 = observer.FlushEvents(Allocator.Temp);
            try
            {
                Assert.AreEqual(100, events2.Length);
                for (int i = 0; i < 100; i++)
                {
                    Assert.AreEqual(ChangeEventType.Changed, events2[i].Type);
                }
            }
            finally
            {
                events2.Dispose();
            }

            observer.Dispose();
        }

        [Test]
        public void Stress_RapidCreateDestroy()
        {
            var config = ObserverConfig.Default.With(
                trackEntityLifecycle: true,
                maxEventsPerFrame: 1000
            );

            var observer = new EntityObserver<TestComponent>();
            observer.OnCreate(ref TestSystem.GetSystemState(), config);

            for (int round = 0; round < 10; round++)
            {
                var entity = CreateEntity(new TestComponent { Value = round });

                observer.Update(ref TestSystem.GetSystemState());
                CompleteAllJobs();
                var events1 = observer.FlushEvents(Allocator.Temp);
                try
                {
                    Assert.AreEqual(1, events1.Length);
                    Assert.AreEqual(ChangeEventType.Created, events1[0].Type);
                }
                finally
                {
                    events1.Dispose();
                }

                EntityManager.DestroyEntity(entity);

                observer.Update(ref TestSystem.GetSystemState());
                CompleteAllJobs();
                var events2 = observer.FlushEvents(Allocator.Temp);
                try
                {
                    Assert.AreEqual(1, events2.Length);
                    Assert.AreEqual(ChangeEventType.Destroyed, events2[0].Type);
                }
                finally
                {
                    events2.Dispose();
                }
            }

            observer.Dispose();
        }

        #endregion
        
        #region End-to-End: Enable/Disable

        [Test]
        public void EnableDisable_ScopeLifecycle()
        {
            var config = ObserverConfig.Default.With(
                trackEntityLifecycle: true,
                executionMode: ObserverExecutionMode.BurstJob
            );

            var entity = CreateEntity(new TestComponent { Value = 10 });
            var scope = PresentationEntityScope<TestComponent>.Create(World, entity, config);

            bool createdCalled = false;
            scope.OnCreated += (in Entity e, in TestComponent v) => createdCalled = true;

            // Disabled — не должно сработать
            scope.Disable();
            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();
            Assert.IsFalse(createdCalled);

            // Enabled — должно сработать
            scope.Enable();
            sys.Update();
            Assert.IsTrue(createdCalled);

            scope.Dispose();
        }

        [Test]
        public void BatchMode_MultipleSameType_Scopes()
        {
            var config = ObserverConfig.Default.With(
                trackEntityLifecycle: true,
                executionMode: ObserverExecutionMode.BurstJob
            );

            var entities = new List<Entity>();
            var scopes = new List<PresentationEntityScope<TestComponent>>();
            int totalCreated = 0;

            for (int i = 0; i < 5; i++)
            {
                var entity = CreateEntity(new TestComponent { Value = i });
                entities.Add(entity);
                var scope = PresentationEntityScope<TestComponent>.Create(World, entity, config);
                scope.OnCreated += (in Entity e, in TestComponent v) => totalCreated++;
                scopes.Add(scope);
            }

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.AreEqual(5, totalCreated);

            foreach (var s in scopes) s.Dispose();
        }

        #endregion

        #region Helpers

        private void CollectEvents(EntityObserver<TestComponent> observer, List<ChangeEvent<TestComponent>> list)
        {
            list.Clear();
            var events = observer.FlushEvents(Allocator.Temp);
            for (int i = 0; i < events.Length; i++)
                list.Add(events[i]);
            events.Dispose();
        }

        private void CollectBufferEvents(BufferObserver<TestBufferElement> observer, List<BufferChangeEvent<TestBufferElement>> list)
        {
            list.Clear();
            var events = observer.FlushEvents(Allocator.Temp);
            for (int i = 0; i < events.Length; i++)
                list.Add(events[i]);
            events.Dispose();
        }

        #endregion
    }

    #region Test Types

    public struct TestComponent : IComponentData
    {
        public int Value;
    }

    public struct TestBufferElement : IBufferElementData
    {
        public int Value;
    }

    public class TestViewModel : DotsViewModel
    {
        public new DotsObserver.MVVM.PresentationEntityScope<T> Watch<T>(Entity entity) where T : unmanaged, IComponentData
            => base.Watch<T>(entity);

        public new ComponentProperty<T> CreateProperty<T>(Entity entity, string propertyName)
            where T : unmanaged, IComponentData
            => base.CreateProperty<T>(entity, propertyName);

        public new System.IDisposable BindProperty<T, TProp>(
            Entity entity,
            Func<TProp> getter,
            Action<TProp> setter,
            string propertyName,
            Func<T, TProp> selector,
            IEqualityComparer<TProp> comparer = null)
            where T : unmanaged, IComponentData
            => base.BindProperty(entity, getter, setter, propertyName, selector, comparer);

        protected override void OnInitialize() { }
    }

    #endregion
}