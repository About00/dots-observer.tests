using System;
using DotsObserver.MVVM;
using NUnit.Framework;
using DotsObserver.Tests.Infrastructure;
using Unity.Entities;

namespace DotsObserver.Tests.MVVM
{
    /// <summary>
    /// Тесты для DotsObserver.MVVM.PresentationEntityScopeGroup — bulk-управление множеством scope'ов.
    /// </summary>
    [TestFixture]
    public class MVVM_EntityScopeGroupTests : ECSTestBase
    {
        #region Add

        [Test]
        public void Add_NullScope_ThrowsArgumentNullException()
        {
            var group = new DotsObserver.MVVM.PresentationEntityScopeGroup();

            Assert.Throws<ArgumentNullException>(() => group.Add(null));

            group.Dispose();
        }

        [Test]
        public void Add_AfterDispose_ThrowsObjectDisposedException()
        {
            var group = new DotsObserver.MVVM.PresentationEntityScopeGroup();
            group.Dispose();

            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, ObserverConfig.Default);

            Assert.Throws<ObjectDisposedException>(() => group.Add(scope));

            scope.Dispose();
        }

        #endregion

        #region Capacity

        [Test]
        public void Constructor_DefaultCapacity_Works()
        {
            var group = new DotsObserver.MVVM.PresentationEntityScopeGroup();
            Assert.AreEqual(0, group.Count);
            group.Dispose();
        }

        [Test]
        public void Constructor_CustomCapacity_Works()
        {
            var group = new DotsObserver.MVVM.PresentationEntityScopeGroup(10);
            Assert.AreEqual(0, group.Count);
            group.Dispose();
        }

        [Test]
        public void Add_ManyScopes_AutoExpands()
        {
            var group = new DotsObserver.MVVM.PresentationEntityScopeGroup(2);

            for (int i = 0; i < 10; i++)
            {
                var entity = CreateEntity(new TestComponent { Value = i });
                var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, ObserverConfig.Default);
                group.Add(scope);
            }

            Assert.AreEqual(10, group.Count);
            group.Dispose();
        }

        #endregion

        #region Dispose

        [Test]
        public void Dispose_CleansAllScopes()
        {
            var group = new DotsObserver.MVVM.PresentationEntityScopeGroup();

            for (int i = 0; i < 5; i++)
            {
                var entity = CreateEntity(new TestComponent { Value = i });
                var scope = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity, ObserverConfig.Default);
                group.Add(scope);
            }

            Assert.DoesNotThrow(() => group.Dispose());
            Assert.AreEqual(0, group.Count); // Count сброшен
        }

        [Test]
        public void Dispose_DoubleDispose_DoesNotThrow()
        {
            var group = new DotsObserver.MVVM.PresentationEntityScopeGroup();
            group.Dispose();
            Assert.DoesNotThrow(() => group.Dispose());
        }

        [Test]
        public void Dispose_ScopeDisposeException_ContinuesCleanup()
        {
            var group = new DotsObserver.MVVM.PresentationEntityScopeGroup();

            // Нормальный scope
            var entity1 = CreateEntity(new TestComponent { Value = 1 });
            var scope1 = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity1, ObserverConfig.Default);
            group.Add(scope1);

            // Добавляем scope, который уже disposed (вызовет исключение при Dispose)
            var entity2 = CreateEntity(new TestComponent { Value = 2 });
            var scope2 = DotsObserver.MVVM.PresentationEntityScope<TestComponent>.Create(World, entity2, ObserverConfig.Default);
            scope2.Dispose(); // Предварительно диспозим
            group.Add(scope2); // Теперь при group.Dispose() будет исключение

            // Не должно бросать — исключения логируются
            Assert.DoesNotThrow(() => group.Dispose());
        }

        #endregion
        
        #region EnableAll / DisableAll

        [Test]
        public void EnableAll_EnablesAllScopes()
        {
            var group = new PresentationEntityScopeGroup();

            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = PresentationEntityScope<TestComponent>.Create(World, entity, ObserverConfig.Default);
            scope.Disable();

            group.Add(scope);
            group.EnableAll();

            Assert.IsTrue(scope.IsEnabled);

            group.Dispose();
            scope.Dispose();
        }

        [Test]
        public void DisableAll_DisablesAllScopes()
        {
            var group = new PresentationEntityScopeGroup();

            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = PresentationEntityScope<TestComponent>.Create(World, entity, ObserverConfig.Default);

            group.Add(scope);
            group.DisableAll();

            Assert.IsFalse(scope.IsEnabled);

            group.Dispose();
            scope.Dispose();
        }

        [Test]
        public void DisableAll_PreventsUpdates()
        {
            var group = new PresentationEntityScopeGroup();
            var config = ObserverConfig.Default.With(trackEntityLifecycle: true);

            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = PresentationEntityScope<TestComponent>.Create(World, entity, config);

            bool createdCalled = false;
            scope.OnCreated += (in Entity e, in TestComponent v) => createdCalled = true;

            group.Add(scope);
            group.DisableAll();

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.IsFalse(createdCalled);

            group.Dispose();
        }

        #endregion
    }
}