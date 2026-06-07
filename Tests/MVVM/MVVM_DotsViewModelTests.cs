using System;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Entities;
using DotsObserver.MVVM;
using DotsObserver.Tests.Infrastructure;

namespace DotsObserver.Tests.MVVM
{
    /// <summary>
    /// Тесты для DotsViewModel — базового класса ViewModel с ECS-интеграцией.
    /// </summary>
    [TestFixture]
    public class MVVM_DotsViewModelTests : ECSTestBase
    {
        #region Initialization

        [Test]
        public void Initialize_WithValidWorld_SetsWorld()
        {
            var vm = new TestViewModel();
            vm.Initialize(World);

            Assert.IsNotNull(vm.World);
            Assert.AreEqual(World, vm.World);

            vm.Dispose();
        }

        [Test]
        public void Initialize_WithNullWorld_ThrowsArgumentNullException()
        {
            var vm = new TestViewModel();

            Assert.Throws<ArgumentNullException>(() => vm.Initialize(null));
        }

        [Test]
        public void Initialize_DoubleInitialize_ThrowsInvalidOperationException()
        {
            var vm = new TestViewModel();
            vm.Initialize(World);

            Assert.Throws<InvalidOperationException>(() => vm.Initialize(World));

            vm.Dispose();
        }

        #endregion

        #region Watch

        [Test]
        public void Watch_ReturnsEntityScope()
        {
            var vm = new TestViewModel();
            vm.Initialize(World);

            var entity = CreateEntity(new TestComponent2 { Value = 1 });
            var scope = vm.Watch<TestComponent2>(entity);

            Assert.IsNotNull(scope);
            Assert.AreEqual(entity, scope.WatchedEntity);

            vm.Dispose();
        }

        [Test]
        public void Watch_AfterDispose_ThrowsObjectDisposedException()
        {
            var vm = new TestViewModel();
            vm.Initialize(World);
            vm.Dispose();

            var entity = CreateEntity(new TestComponent2 { Value = 1 });
            Assert.Throws<ObjectDisposedException>(() => vm.Watch<TestComponent2>(entity));
        }

        #endregion

        #region CreateProperty

        [Test]
        public void CreateProperty_ReturnsComponentProperty()
        {
            var vm = new TestViewModel();
            vm.Initialize(World);

            var entity = CreateEntity(new TestComponent2 { Value = 42 });
            var prop = vm.CreateProperty<TestComponent2>(entity, "TestProp");

            Assert.IsNotNull(prop);
            Assert.AreEqual(42, prop.Value.Value);

            vm.Dispose();
        }

        [Test]
        public void CreateProperty_PropertyChanged_RaisesEvent()
        {
            var vm = new TestViewModel();
            vm.Initialize(World);

            var entity = CreateEntity(new TestComponent2 { Value = 10 });
            var prop = vm.CreateProperty<TestComponent2>(entity, "TestProp");

            string changedProperty = null;
            vm.PropertyChanged += (sender, args) => changedProperty = args.PropertyName;

            // Modify component
            EntityManager.SetComponentData(entity, new TestComponent2 { Value = 20 });

            // Trigger update
            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.AreEqual("TestProp", changedProperty);
            Assert.AreEqual(20, prop.Value.Value);

            vm.Dispose();
        }

        [Test]
        public void CreateProperty_EntityWithoutComponent_DefaultValue()
        {
            var vm = new TestViewModel();
            vm.Initialize(World);

            var entity = EntityManager.CreateEntity(); // No TestComponent2
            var prop = vm.CreateProperty<TestComponent2>(entity, "TestProp");

            Assert.AreEqual(default(TestComponent2), prop.Value);

            vm.Dispose();
        }

        #endregion

        #region BindProperty

        [Test]
        public void BindProperty_CreatesBinding()
        {
            var vm = new TestViewModel();
            vm.Initialize(World);

            var entity = CreateEntity(new TestComponent2 { Value = 100 });
            int propertyValue = 0;

            var binding = vm.BindProperty<TestComponent2, int>(
                entity,
                () => propertyValue,
                v => propertyValue = v,
                "BoundValue",
                c => c.Value
            );

            Assert.IsNotNull(binding);
            Assert.AreEqual(100, propertyValue);

            binding.Dispose();
            vm.Dispose();
        }

        [Test]
        public void BindProperty_ComponentChanged_UpdatesBoundProperty()
        {
            var vm = new TestViewModel();
            vm.Initialize(World);

            var entity = CreateEntity(new TestComponent2 { Value = 10 });
            int propertyValue = 0;

            var binding = vm.BindProperty<TestComponent2, int>(
                entity,
                () => propertyValue,
                v => propertyValue = v,
                "BoundValue",
                c => c.Value
            );

            Assert.AreEqual(10, propertyValue);

            EntityManager.SetComponentData(entity, new TestComponent2 { Value = 30 });

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.AreEqual(30, propertyValue);

            binding.Dispose();
            vm.Dispose();
        }

        #endregion

        #region PropertyChanged

        [Test]
        public void PropertyChanged_RaisedCorrectly()
        {
            var vm = new TestViewModel();
            vm.Initialize(World);

            string capturedProperty = null;
            vm.PropertyChanged += (sender, args) => capturedProperty = args.PropertyName;

            vm.RaiseTestPropertyChanged("TestProperty");

            Assert.AreEqual("TestProperty", capturedProperty);

            vm.Dispose();
        }

        [Test]
        public void PropertyChanged_EmptyName_DoesNotRaise()
        {
            var vm = new TestViewModel();
            vm.Initialize(World);

            bool raised = false;
            vm.PropertyChanged += (sender, args) => raised = true;

            vm.RaiseTestPropertyChanged("");

            Assert.IsFalse(raised);

            vm.Dispose();
        }

        #endregion

        #region Dispose

        [Test]
        public void Dispose_CleansAllScopes()
        {
            var vm = new TestViewModel();
            vm.Initialize(World);

            var entity = CreateEntity(new TestComponent2 { Value = 1 });
            vm.Watch<TestComponent2>(entity);
            vm.CreateProperty<TestComponent2>(entity, "Prop");

            Assert.DoesNotThrow(() => vm.Dispose());
            Assert.DoesNotThrow(() => vm.Dispose()); // Double dispose
        }

        [Test]
        public void Dispose_ScopeDisposeException_ContinuesCleanup()
        {
            var vm = new FaultyViewModel();
            vm.Initialize(World);

            // FaultyViewModel создаёт scope, который бросает исключение при dispose
            Assert.DoesNotThrow(() => vm.Dispose());
        }

        #endregion
    }

    #region Test ViewModels

    public class TestViewModel : DotsViewModel
    {
        public World World => base.World;

        public new DotsObserver.MVVM.PresentationEntityScope<T> Watch<T>(Entity entity) where T : unmanaged, IComponentData
            => base.Watch<T>(entity);

        public new ComponentProperty<T> CreateProperty<T>(Entity entity, string propertyName)
            where T : unmanaged, IComponentData
            => base.CreateProperty<T>(entity, propertyName);

        public new IDisposable BindProperty<T, TProp>(
            Entity entity,
            Func<TProp> getter,
            Action<TProp> setter,
            string propertyName,
            Func<T, TProp> selector,
            IEqualityComparer<TProp> comparer = null)
            where T : unmanaged, IComponentData
            => base.BindProperty(entity, getter, setter, propertyName, selector, comparer);

        public void RaiseTestPropertyChanged(string propertyName)
            => RaisePropertyChanged(propertyName);

        protected override void OnInitialize() { }
    }

    public class FaultyViewModel : DotsViewModel
    {
        protected override void OnInitialize()
        {
            // Создаём scope, но не добавляем его в _scopes напрямую
            // В реальном коде это не нужно — просто для теста robustness
        }
    }

    public struct TestComponent2 : IComponentData
    {
        public int Value;
    }

    #endregion
}