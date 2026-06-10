using System;
using NUnit.Framework;
using Unity.Entities;
using DotsObserver.Tests.Infrastructure;

namespace DotsObserver.Tests.Core
{
    /// <summary>
    /// Тесты для Core PresentationEntityScopeGroup — bulk-управление через ref SystemState.
    /// </summary>
    [TestFixture]
    public class Core_EntityScopeGroupTests : ECSTestBase
    {
        private EntityScopeGroup _group;

        public override void SetUp()
        {
            base.SetUp();
            _group = new EntityScopeGroup();
        }

        public override void TearDown()
        {
            _group?.DisposeAll(ref TestSystem.GetSystemState());
            _group?.Dispose();
            base.TearDown();
        }

        #region Add

        [Test]
        public void Add_NullScope_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => _group.Add(null));
        }

        [Test]
        public void Add_ValidScope_AddsToGroup()
        {
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = EntityScope<TestComponent>.Create(ref TestSystem.GetSystemState(), entity, ObserverConfig.Default);

            _group.Add(scope);
            // Не должно быть исключений
        }

        #endregion

        #region UpdateAll

        [Test]
        public void UpdateAll_ProcessesAllScopes()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity1 = CreateEntity(new TestComponent { Value = 1 });
            var entity2 = CreateEntity(new TestComponent { Value = 2 });

            var scope1 = EntityScope<TestComponent>.Create(ref TestSystem.GetSystemState(), entity1, config);
            var scope2 = EntityScope<TestComponent>.Create(ref TestSystem.GetSystemState(), entity2, config);

            _group.Add(scope1);
            _group.Add(scope2);

            Assert.DoesNotThrow(() => _group.UpdateAll(ref TestSystem.GetSystemState()));
        }

        #endregion

        #region FlushAll

        [Test]
        public void FlushAll_FlushesAllScopes()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity1 = CreateEntity(new TestComponent { Value = 1 });
            var entity2 = CreateEntity(new TestComponent { Value = 2 });

            var scope1 = EntityScope<TestComponent>.Create(ref TestSystem.GetSystemState(), entity1, config);
            var scope2 = EntityScope<TestComponent>.Create(ref TestSystem.GetSystemState(), entity2, config);

            _group.Add(scope1);
            _group.Add(scope2);

            _group.UpdateAll(ref TestSystem.GetSystemState());
            CompleteAllJobs();

            int createdCount = 0;
            scope1.OnCreated += (in Entity e, in TestComponent v) => createdCount++;
            scope2.OnCreated += (in Entity e, in TestComponent v) => createdCount++;

            _group.FlushAll(ref TestSystem.GetSystemState());

            Assert.AreEqual(2, createdCount);
        }

        #endregion

        #region UpdateAndFlushAll

        [Test]
        public void UpdateAndFlushAll_UpdatesAndFlushes()
        {
            var config = ObserverConfig.Default;
            config.TrackEntityLifecycle = true;

            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = EntityScope<TestComponent>.Create(ref TestSystem.GetSystemState(), entity, config);

            _group.Add(scope);

            bool createdCalled = false;
            scope.OnCreated += (in Entity e, in TestComponent v) => createdCalled = true;

            _group.UpdateAndFlushAll(ref TestSystem.GetSystemState());

            Assert.IsTrue(createdCalled);
        }

        #endregion

        #region DisposeAll

        [Test]
        public void DisposeAll_CleansAllScopes()
        {
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = EntityScope<TestComponent>.Create(ref TestSystem.GetSystemState(), entity, ObserverConfig.Default);

            _group.Add(scope);
            _group.DisposeAll(ref TestSystem.GetSystemState());

            // Scope должен быть disposed
            Assert.Throws<ObjectDisposedException>(() => scope.Update(ref TestSystem.GetSystemState()));
        }

        [Test]
        public void DisposeAll_ScopeException_ContinuesCleanup()
        {
            var entity1 = CreateEntity(new TestComponent { Value = 1 });
            var entity2 = CreateEntity(new TestComponent { Value = 2 });

            var scope1 = EntityScope<TestComponent>.Create(ref TestSystem.GetSystemState(), entity1, ObserverConfig.Default);
            var scope2 = EntityScope<TestComponent>.Create(ref TestSystem.GetSystemState(), entity2, ObserverConfig.Default);

            // Предварительно диспозим scope1
            scope1.Dispose();

            _group.Add(scope1);
            _group.Add(scope2);

            // Не должно бросать
            Assert.DoesNotThrow(() => _group.DisposeAll(ref TestSystem.GetSystemState()));
        }

        #endregion

        #region Dispose (parameterless)

        [Test]
        public void Dispose_Parameterless_CleansAllScopes()
        {
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = EntityScope<TestComponent>.Create(ref TestSystem.GetSystemState(), entity, ObserverConfig.Default);

            _group.Add(scope);
            _group.Dispose();

            // Scope должен быть disposed
            Assert.Throws<ObjectDisposedException>(() => scope.Update(ref TestSystem.GetSystemState()));
        }

        #endregion
        
        #region EnableAll / DisableAll

        [Test]
        public void EnableAll_EnablesAllScopes()
        {
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = EntityScope<TestComponent>.Create(ref TestSystem.GetSystemState(), entity, ObserverConfig.Default);
            scope.Disable();

            _group.Add(scope);
            _group.EnableAll();

            Assert.IsTrue(scope.IsEnabled);
        }

        [Test]
        public void DisableAll_DisablesAllScopes()
        {
            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = EntityScope<TestComponent>.Create(ref TestSystem.GetSystemState(), entity, ObserverConfig.Default);

            _group.Add(scope);
            _group.DisableAll();

            Assert.IsFalse(scope.IsEnabled);
        }

        #endregion
    }
}