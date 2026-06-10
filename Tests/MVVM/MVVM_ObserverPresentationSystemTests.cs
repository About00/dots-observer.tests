using System;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Unity.Entities;
using DotsObserver.MVVM;
using DotsObserver.Tests.Infrastructure;
using UnityEngine;
using UnityEngine.TestTools;

namespace DotsObserver.Tests.MVVM
{
    /// <summary>
    /// Тесты для ObserverPresentationSystem — единственной managed SystemBase в PresentationSystemGroup.
    /// </summary>
    [TestFixture]
    public class MVVM_ObserverPresentationSystemTests : ECSTestBase
    {
        #region GetOrCreate

        [Test]
        public void GetOrCreate_NullWorld_ReturnsNull()
        {
            var sys = ObserverPresentationSystem.GetOrCreate(null);
            Assert.IsNull(sys);
        }

        [Test]
        public void GetOrCreate_NotCreatedWorld_ReturnsNull()
        {
            var world = new World("Temp");
            world.Dispose();

            var sys = ObserverPresentationSystem.GetOrCreate(world);
            Assert.IsNull(sys);
        }

        [Test]
        public void GetOrCreate_ValidWorld_ReturnsSystem()
        {
            var sys = ObserverPresentationSystem.GetOrCreate(World);

            Assert.IsNotNull(sys);
            Assert.IsInstanceOf<ObserverPresentationSystem>(sys);
        }

        [Test]
        public void GetOrCreate_DoubleCall_ReturnsSameInstance()
        {
            var sys1 = ObserverPresentationSystem.GetOrCreate(World);
            var sys2 = ObserverPresentationSystem.GetOrCreate(World);

            Assert.AreSame(sys1, sys2);
        }

        #endregion

        #region Register / Unregister

        [Test]
        public void Register_Scope_AddsToList()
        {
            var sys = ObserverPresentationSystem.GetOrCreate(World);
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, ObserverConfig.Default.With(trackEntityLifecycle: true));

            // Register вызывается автоматически в Create
            // Проверяем, что система обновляет scope
            bool createdCalled = false;
            scope.OnCreated += (in Entity e, in TestComponent v) => createdCalled = true;

            sys.Update();

            Assert.IsTrue(createdCalled);
            scope.Dispose();
        }

        [Test]
        public void Unregister_Scope_RemovesFromList()
        {
            var sys = ObserverPresentationSystem.GetOrCreate(World);
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, ObserverConfig.Default);

            scope.Dispose(); // Unregister вызывается в Dispose

            // Scope больше не должен обновляться системой
            bool createdCalled = false;
            scope.OnCreated += (in Entity e, in TestComponent v) => createdCalled = true;

            // Не должно бросать — scope уже отрегистрирован
            sys.Update();
            // createdCalled не будет true, так как scope disposed
        }

        [Test]
        public void Register_NullScope_DoesNotThrow()
        {
            var sys = ObserverPresentationSystem.GetOrCreate(World);
            Assert.DoesNotThrow(() => sys.Register(null));
        }

        [Test]
        public void Register_DuplicateScope_DoesNotDuplicate()
        {
            var sys = ObserverPresentationSystem.GetOrCreate(World);
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, ObserverConfig.Default.With(trackEntityLifecycle: true));

            // Register вызывается в Create, повторный Register не должен дублировать
            sys.Register(scope);
            sys.Register(scope);

            int callCount = 0;
            scope.OnCreated += (in Entity e, in TestComponent v) => callCount++;

            sys.Update();

            Assert.AreEqual(1, callCount); // Должен быть вызван 1 раз, не 2
            scope.Dispose();
        }

        #endregion

        #region OnUpdate

        [Test]
        public void OnUpdate_ProcessesAllScopes()
        {
            var sys = ObserverPresentationSystem.GetOrCreate(World);

            var entity1 = CreateEntity(new TestComponent { Value = 1 });
            var entity2 = CreateEntity(new TestComponent { Value = 2 });

            var scope1 = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity1, ObserverConfig.Default.With(trackEntityLifecycle: true));
            var scope2 = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity2, ObserverConfig.Default.With(trackEntityLifecycle: true));

            int callCount = 0;
            scope1.OnCreated += (in Entity e, in TestComponent v) => callCount++;
            scope2.OnCreated += (in Entity e, in TestComponent v) => callCount++;

            sys.Update();

            Assert.AreEqual(2, callCount);

            scope1.Dispose();
            scope2.Dispose();
        }

        [Test]
        public void OnUpdate_ScopeException_ContinuesProcessing()
        {
            var sys = ObserverPresentationSystem.GetOrCreate(World);

            var entity1 = CreateEntity(new TestComponent { Value = 1 });
            var entity2 = CreateEntity(new TestComponent { Value = 2 });

            var scope1 = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity1, ObserverConfig.Default.With(trackEntityLifecycle: true));
            var scope2 = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity2, ObserverConfig.Default.With(trackEntityLifecycle: true));

            // Scope1 бросает исключение в OnCreated
            scope1.OnCreated += (in Entity e, in TestComponent v) => throw new Exception("Test exception");

            bool scope2Called = false;
            scope2.OnCreated += (in Entity e, in TestComponent v) => scope2Called = true;
            
            // Объявляем ожидаемый error-лог
            LogAssert.Expect(LogType.Error, new Regex(@"\[DotsObserver\] MVVM tick error:.*Test exception"));

            // Не должно бросать — исключения логируются
            Assert.DoesNotThrow(() => sys.Update());

            // Scope2 всё равно должен быть обработан
            Assert.IsTrue(scope2Called);

            scope1.Dispose();
            scope2.Dispose();
        }

        [Test]
        public void OnUpdate_ShuttingDown_SkipsProcessing()
        {
            var sys = ObserverPresentationSystem.GetOrCreate(World);
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, ObserverConfig.Default);

            bool createdCalled = false;
            scope.OnCreated += (in Entity e, in TestComponent v) => createdCalled = true;

            // Вызываем OnDestroy напрямую (устанавливает _isShuttingDown)
            InvokeOnDestroy(sys);

            sys.Update(); // Должен пропустить обработку

            Assert.IsFalse(createdCalled);
            scope.Dispose();
        }

        #endregion

        #region OnDestroy

        [Test]
        public void OnDestroy_DisposesAllScopes()
        {
            var sys = ObserverPresentationSystem.GetOrCreate(World);

            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, ObserverConfig.Default);

            // Scope зарегистрирован в системе
            Assert.DoesNotThrow(() => InvokeOnDestroy(sys));

            // Scope должен быть disposed
            // Повторный Dispose не должен бросать
            Assert.DoesNotThrow(() => scope.Dispose());
        }

        [Test]
        public void OnDestroy_ScopeDisposeException_ContinuesCleanup()
        {
            var sys = ObserverPresentationSystem.GetOrCreate(World);

            var entity1 = CreateEntity(new TestComponent { Value = 1 });
            var entity2 = CreateEntity(new TestComponent { Value = 2 });

            var scope1 = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity1, ObserverConfig.Default);
            var scope2 = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity2, ObserverConfig.Default);

            // Предварительно диспозим scope1 — при OnDestroy будет исключение
            scope1.Dispose();

            // Не должно бросать — исключения логируются
            Assert.DoesNotThrow(() => InvokeOnDestroy(sys));

            scope2.Dispose();
        }

        #endregion
        
        #region Batch Processing Tests

        [Test]
        public void OnUpdate_BatchMode_ProcessesBatchedScopes()
        {
            var sys = ObserverPresentationSystem.GetOrCreate(World);
            var config = ObserverConfig.Default.With(
                trackEntityLifecycle: true,
                executionMode: ObserverExecutionMode.BurstJob
            );

            var entity1 = CreateEntity(new TestComponent { Value = 1 });
            var entity2 = CreateEntity(new TestComponent { Value = 2 });

            var scope1 = PresentationEntityScope<TestComponent>.Create(World, entity1, config);
            var scope2 = PresentationEntityScope<TestComponent>.Create(World, entity2, config);

            int callCount = 0;
            scope1.OnCreated += (in Entity e, in TestComponent v) => callCount++;
            scope2.OnCreated += (in Entity e, in TestComponent v) => callCount++;

            sys.Update();

            Assert.AreEqual(2, callCount);

            scope1.Dispose();
            scope2.Dispose();
        }

        [Test]
        public void OnUpdate_MixedModes_ProcessesAll()
        {
            var sys = ObserverPresentationSystem.GetOrCreate(World);

            // Batch mode
            var batchConfig = ObserverConfig.Default.With(
                trackEntityLifecycle: true,
                executionMode: ObserverExecutionMode.BurstJob
            );
            var entity1 = CreateEntity(new TestComponent { Value = 1 });
            var scope1 = PresentationEntityScope<TestComponent>.Create(World, entity1, batchConfig);

            // Fallback mode
            var fallbackConfig = ObserverConfig.Default.With(
                trackEntityLifecycle: true,
                executionMode: ObserverExecutionMode.MainThread
            );
            var entity2 = CreateEntity(new TestComponent { Value = 2 });
            var scope2 = PresentationEntityScope<TestComponent>.Create(World, entity2, fallbackConfig);

            int batchCalled = 0;
            int fallbackCalled = 0;
            scope1.OnCreated += (in Entity e, in TestComponent v) => batchCalled++;
            scope2.OnCreated += (in Entity e, in TestComponent v) => fallbackCalled++;

            sys.Update();

            Assert.AreEqual(1, batchCalled);
            Assert.AreEqual(1, fallbackCalled);

            scope1.Dispose();
            scope2.Dispose();
        }

        [Test]
        public void OnUpdate_DisabledScopes_SkipsProcessing()
        {
            var sys = ObserverPresentationSystem.GetOrCreate(World);
            var config = ObserverConfig.Default.With(
                trackEntityLifecycle: true,
                executionMode: ObserverExecutionMode.BurstJob
            );

            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = PresentationEntityScope<TestComponent>.Create(World, entity, config);
            scope.Disable();

            bool createdCalled = false;
            scope.OnCreated += (in Entity e, in TestComponent v) => createdCalled = true;

            sys.Update();

            Assert.IsFalse(createdCalled);

            scope.Dispose();
        }

        #endregion
        
        private static void InvokeOnDestroy(ObserverPresentationSystem system)
        {
            var method = typeof(ObserverPresentationSystem).GetMethod("OnDestroy", 
                BindingFlags.NonPublic | BindingFlags.Instance);
            method?.Invoke(system, null);
        }
    }
}