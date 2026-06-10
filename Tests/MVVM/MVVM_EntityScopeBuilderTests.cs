using System;
using NUnit.Framework;
using Unity.Entities;
using DotsObserver.MVVM;
using DotsObserver.Tests.Infrastructure;

namespace DotsObserver.Tests.MVVM
{
    /// <summary>
    /// Тесты для DotsObserver.MVVM.PresentationEntityScopeBuilder — fluent API для батчевой регистрации scope'ов.
    /// </summary>
    [TestFixture]
    public class MVVM_EntityScopeBuilderTests : ECSTestBase
    {
        #region Constructor

        [Test]
        public void Constructor_WithNullWorld_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() =>
            {
                new DotsObserver.MVVM.PresentationEntityScopeBuilder(null);
            });
        }

        [Test]
        public void Constructor_WithDefaultConfig_UsesDefaults()
        {
            var builder = new DotsObserver.MVVM.PresentationEntityScopeBuilder(World);
            Assert.IsNotNull(builder);
            builder.Dispose();
        }

        [Test]
        public void Constructor_WithCustomConfig_UsesCustom()
        {
            var config = ObserverConfig.Default.With(updateInterval: 5);
            var builder = new DotsObserver.MVVM.PresentationEntityScopeBuilder(World, config);
            Assert.IsNotNull(builder);
            builder.Dispose();
        }

        #endregion

        #region Watch

        [Test]
        public void Watch_ReturnsScopeWithHandlers()
        {
            using var builder = new DotsObserver.MVVM.PresentationEntityScopeBuilder(World, ObserverConfig.Default.With(trackEntityLifecycle: true));

            var entity = CreateEntity(new TestComponent { Value = 1 });
            bool createdCalled = false;
            bool changedCalled = false;

            var scope = builder.Watch<TestComponent>(
                entity,
                onCreated: (in Entity e, in TestComponent v) => createdCalled = true,
                onChange: (in Entity e, in TestComponent p, in TestComponent c) => changedCalled = true
            );

            Assert.IsNotNull(scope);

            // Trigger through presentation system
            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.IsTrue(createdCalled);
            Assert.IsFalse(changedCalled); // No change yet
        }

        [Test]
        public void Watch_WithoutHandlers_ReturnsScope()
        {
            using var builder = new DotsObserver.MVVM.PresentationEntityScopeBuilder(World);

            var entity = CreateEntity(new TestComponent { Value = 1 });
            var scope = builder.Watch<TestComponent>(entity);

            Assert.IsNotNull(scope);
            Assert.AreEqual(entity, scope.WatchedEntity);
        }

        #endregion

        #region WatchAll

        [Test]
        public void WatchAll_ReturnsWildcardScope()
        {
            using var builder = new DotsObserver.MVVM.PresentationEntityScopeBuilder(World, ObserverConfig.Default.With(trackEntityLifecycle: true));

            CreateEntity(new TestComponent { Value = 1 });
            CreateEntity(new TestComponent { Value = 2 });

            int createdCount = 0;
            var scope = builder.WatchAll<TestComponent>(
                onCreated: (in Entity e, in TestComponent v) => createdCount++
            );

            Assert.IsNotNull(scope);
            Assert.AreEqual(Entity.Null, scope.WatchedEntity);

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.AreEqual(2, createdCount);
        }

        #endregion

        #region WatchBuffer

        [Test]
        public void WatchBuffer_ReturnsBufferScope()
        {
            using var builder = new DotsObserver.MVVM.PresentationEntityScopeBuilder(World, ObserverConfig.Default.With(trackEntityLifecycle: true));

            var entity = CreateEntityWithBuffer<TestBufferElement>();
            bool createdCalled = false;

            var scope = builder.WatchBuffer<TestBufferElement>(
                entity,
                onCreated: (in Entity e) => createdCalled = true
            );

            Assert.IsNotNull(scope);

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.IsTrue(createdCalled);
        }

        #endregion

        #region Build

        [Test]
        public void Build_ReturnsGroup()
        {
            using var builder = new DotsObserver.MVVM.PresentationEntityScopeBuilder(World);

            var entity = CreateEntity(new TestComponent { Value = 1 });
            builder.Watch<TestComponent>(entity);

            var group = builder.Build();

            Assert.IsNotNull(group);
            Assert.AreEqual(1, group.Count);

            group.Dispose();
        }

        [Test]
        public void Build_ClearsBuilder()
        {
            using var builder = new DotsObserver.MVVM.PresentationEntityScopeBuilder(World);

            var entity = CreateEntity(new TestComponent { Value = 1 });
            builder.Watch<TestComponent>(entity);

            var group1 = builder.Build();
            var group2 = builder.Build();

            Assert.AreEqual(1, group1.Count);
            Assert.AreEqual(0, group2.Count);

            group1.Dispose();
            group2.Dispose();
        }

        [Test]
        public void Build_MultipleScopes_AllInGroup()
        {
            using var builder = new DotsObserver.MVVM.PresentationEntityScopeBuilder(World);

            var entity1 = CreateEntity(new TestComponent { Value = 1 });
            var entity2 = CreateEntityWithBuffer<TestBufferElement>();

            builder.Watch<TestComponent>(entity1);
            builder.WatchBuffer<TestBufferElement>(entity2);

            var group = builder.Build();

            Assert.AreEqual(2, group.Count);

            group.Dispose();
        }

        #endregion

        #region Dispose

        [Test]
        public void Dispose_CleansUnbuiltScopes()
        {
            var builder = new DotsObserver.MVVM.PresentationEntityScopeBuilder(World);

            var entity = CreateEntity(new TestComponent { Value = 1 });
            builder.Watch<TestComponent>(entity);

            Assert.DoesNotThrow(() => builder.Dispose());
        }

        [Test]
        public void Dispose_AfterBuild_DoesNotAffectGroup()
        {
            using var builder = new DotsObserver.MVVM.PresentationEntityScopeBuilder(World);

            var entity = CreateEntity(new TestComponent { Value = 1 });
            builder.Watch<TestComponent>(entity);

            var group = builder.Build();
            builder.Dispose(); // Should not dispose group

            // Group should still be valid
            Assert.AreEqual(1, group.Count);
            Assert.DoesNotThrow(() => group.Dispose());
        }

        #endregion
        
        #region Custom Query Watch

        [Test]
        public void Watch_WithCustomQuery_UsesQueryFilter()
        {
            using var builder = new PresentationEntityScopeBuilder(World, ObserverConfig.Default.With(trackEntityLifecycle: true));

            // Entity с обоими компонентами
            var entity = CreateEntity(new TestComponent { Value = 55 });
            EntityManager.AddComponentData(entity, new TestEquatableComponent { Value = 1 });

            // Entity только с TestComponent — не должен попасть
            CreateEntity(new TestComponent { Value = 99 });

            var query = World.EntityManager.CreateEntityQuery(
                typeof(TestComponent), typeof(TestEquatableComponent));

            bool createdCalled = false;
            TestComponent captured = default;
            var scope = builder.Watch<TestComponent>(query, 
                onCreated: (in Entity e, in TestComponent v) => 
                { 
                    createdCalled = true; 
                    captured = v; 
                });

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.IsTrue(createdCalled);
            Assert.AreEqual(55, captured.Value);

            scope.Dispose();
            query.Dispose();
        }

        #endregion
    }

    public struct TestComponent : IComponentData
    {
        public int Value;
    }

    public struct TestBufferElement : IBufferElementData
    {
        public int Value;
    }
}
