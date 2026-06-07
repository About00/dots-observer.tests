using System;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Entities;
using DotsObserver.MVVM;
using DotsObserver.Tests.Infrastructure;

namespace DotsObserver.Tests.MVVM
{
    /// <summary>
    /// Тесты для DotsBinding — двусторонняя привязка ECS компонентов к C# свойствам.
    /// </summary>
    [TestFixture]
    public class MVVM_DotsBindingTests : ECSTestBase
    {
        #region Bind Validation

        [Test]
        public void Bind_NullWorld_ThrowsArgumentException()
        {
            var entity = EntityManager.CreateEntity();
            EntityManager.AddComponentData(entity, new TestComponent1 { Value = 1 });

            Assert.Throws<ArgumentException>(() =>
            {
                DotsBinding.Bind<TestComponent1, int>(
                    entity,
                    null, // null world
                    () => 0,
                    v => { },
                    "Value",
                    c => c.Value,
                    n => { }
                );
            });
        }

        [Test]
        public void Bind_NullGetter_ThrowsArgumentNullException()
        {
            var entity = CreateEntity(new TestComponent1 { Value = 1 });

            Assert.Throws<ArgumentNullException>(() =>
            {
                DotsBinding.Bind<TestComponent1, int>(
                    entity,
                    World,
                    null, // null getter
                    v => { },
                    "Value",
                    c => c.Value,
                    n => { }
                );
            });
        }

        [Test]
        public void Bind_NullSetter_ThrowsArgumentNullException()
        {
            var entity = CreateEntity(new TestComponent1 { Value = 1 });

            Assert.Throws<ArgumentNullException>(() =>
            {
                DotsBinding.Bind<TestComponent1, int>(
                    entity,
                    World,
                    () => 0,
                    null, // null setter
                    "Value",
                    c => c.Value,
                    n => { }
                );
            });
        }

        [Test]
        public void Bind_NullSelector_ThrowsArgumentNullException()
        {
            var entity = CreateEntity(new TestComponent1 { Value = 1 });

            Assert.Throws<ArgumentNullException>(() =>
            {
                DotsBinding.Bind<TestComponent1, int>(
                    entity,
                    World,
                    () => 0,
                    v => { },
                    "Value",
                    null, // null selector
                    n => { }
                );
            });
        }

        [Test]
        public void Bind_NullPropertyName_ThrowsArgumentNullException()
        {
            var entity = CreateEntity(new TestComponent1 { Value = 1 });

            Assert.Throws<ArgumentNullException>(() =>
            {
                DotsBinding.Bind<TestComponent1, int>(
                    entity,
                    World,
                    () => 0,
                    v => { },
                    null, // null propertyName
                    c => c.Value,
                    n => { }
                );
            });
        }

        [Test]
        public void Bind_NullOnPropertyChanged_ThrowsArgumentNullException()
        {
            var entity = CreateEntity(new TestComponent1 { Value = 1 });

            Assert.Throws<ArgumentNullException>(() =>
            {
                DotsBinding.Bind<TestComponent1, int>(
                    entity,
                    World,
                    () => 0,
                    v => { },
                    "Value",
                    c => c.Value,
                    null // null onPropertyChanged
                );
            });
        }

        #endregion

        #region Bind Functionality

        [Test]
        public void Bind_InitialValue_SetsProperty()
        {
            var entity = CreateEntity(new TestComponent1 { Value = 42 });

            int propertyValue = 0;
            var binding = DotsBinding.Bind<TestComponent1, int>(
                entity,
                World,
                () => propertyValue,
                v => propertyValue = v,
                "Value",
                c => c.Value,
                n => { }
            );

            Assert.AreEqual(42, propertyValue);

            binding.Dispose();
        }

        [Test]
        public void Bind_ComponentChanged_UpdatesProperty()
        {
            var entity = CreateEntity(new TestComponent1 { Value = 10 });

            int propertyValue = 0;
            string changedProperty = null;

            var binding = DotsBinding.Bind<TestComponent1, int>(
                entity,
                World,
                () => propertyValue,
                v => propertyValue = v,
                "Value",
                c => c.Value,
                n => changedProperty = n
            );

            // Initial value
            Assert.AreEqual(10, propertyValue);

            // Modify component
            EntityManager.SetComponentData(entity, new TestComponent1 { Value = 20 });

            // Trigger update through presentation system
            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            Assert.AreEqual(20, propertyValue);
            Assert.AreEqual("Value", changedProperty);

            binding.Dispose();
        }

        [Test]
        public void Bind_SameValue_NoDuplicateUpdate()
        {
            var entity = CreateEntity(new TestComponent1 { Value = 10 });

            int propertyValue = 0;
            int changeCount = 0;

            var binding = DotsBinding.Bind<TestComponent1, int>(
                entity,
                World,
                () => propertyValue,
                v => { propertyValue = v; changeCount++; },
                "Value",
                c => c.Value,
                n => { }
            );

            // Initial set
            Assert.AreEqual(1, changeCount); // Initial value set
            Assert.AreEqual(10, propertyValue);

            // Modify to same value
            EntityManager.SetComponentData(entity, new TestComponent1 { Value = 10 });

            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            // Setter не должен вызваться, так как значение не изменилось
            Assert.AreEqual(1, changeCount);

            binding.Dispose();
        }

        [Test]
        public void Bind_CustomComparer_UsesComparer()
        {
            var entity = CreateEntity(new TestComponent1 { Value = 10 });

            int propertyValue = 0;
            int changeCount = 0;

            // Custom comparer: считает значения равными, если отличаются менее чем на 5
            var comparer = new ThresholdComparer(5);

            var binding = DotsBinding.Bind<TestComponent1, int>(
                entity,
                World,
                () => propertyValue,
                v => { propertyValue = v; changeCount++; },
                "Value",
                c => c.Value,
                n => { },
                comparer
            );

            Assert.AreEqual(1, changeCount); // Initial

            // Change by 3 (within threshold)
            EntityManager.SetComponentData(entity, new TestComponent1 { Value = 13 });
            var sys = ObserverPresentationSystem.GetOrCreate(World);
            sys.Update();

            // С threshold comparer: 13-10=3 < 5, setter НЕ должен вызваться
            // НО! В реализации BindingHandler сравнивает getter() и newValue через comparer
            // Если comparer вернёт true (Equals), setter не вызовется
            // ThresholdComparer: Equals если |a-b| < threshold
            Assert.AreEqual(1, changeCount); // Не должно увеличиться

            // Change by 10 (above threshold)
            EntityManager.SetComponentData(entity, new TestComponent1 { Value = 23 });
            sys.Update();

            Assert.AreEqual(2, changeCount); // Должно увеличиться

            binding.Dispose();
        }

        [Test]
        public void Bind_Dispose_CleansResources()
        {
            var entity = CreateEntity(new TestComponent1 { Value = 1 });

            var binding = DotsBinding.Bind<TestComponent1, int>(
                entity,
                World,
                () => 0,
                v => { },
                "Value",
                c => c.Value,
                n => { }
            );

            Assert.DoesNotThrow(() => binding.Dispose());
            Assert.DoesNotThrow(() => binding.Dispose()); // Double dispose
        }

        #endregion

        #region Complex Types

        [Test]
        public void Bind_FloatProperty_Works()
        {
            var entity = CreateEntity(new TestComponent1 { FloatValue = 3.14f });

            float propertyValue = 0f;
            var binding = DotsBinding.Bind<TestComponent1, float>(
                entity,
                World,
                () => propertyValue,
                v => propertyValue = v,
                "FloatValue",
                c => c.FloatValue,
                n => { }
            );

            Assert.AreEqual(3.14f, propertyValue, 0.001f);

            binding.Dispose();
        }

        [Test]
        public void Bind_StructProperty_Works()
        {
            var entity = CreateEntity(new TestComponent1 { Value = 1 });

            // Привязываем к struct-обёртке
            var binding = DotsBinding.Bind<TestComponent1, TestWrapper>(
                entity,
                World,
                () => new TestWrapper { IntValue = 0 },
                v => { },
                "Wrapped",
                c => new TestWrapper { IntValue = c.Value },
                n => { }
            );

            Assert.IsNotNull(binding);
            binding.Dispose();
        }

        #endregion
    }

    #region Test Types

    public struct TestComponent1 : IComponentData
    {
        public int Value;
        public float FloatValue;
    }

    public struct TestWrapper : IEquatable<TestWrapper>
    {
        public int IntValue;

        public bool Equals(TestWrapper other) => IntValue == other.IntValue;
        public override int GetHashCode() => IntValue.GetHashCode();
    }

    /// <summary>
    /// Comparer с порогом: значения считаются равными, если |a-b| &lt; threshold.
    /// </summary>
    public class ThresholdComparer : IEqualityComparer<int>
    {
        private readonly int _threshold;

        public ThresholdComparer(int threshold)
        {
            _threshold = threshold;
        }

        public bool Equals(int x, int y) => Math.Abs(x - y) < _threshold;

        public int GetHashCode(int obj) => obj.GetHashCode();
    }

    #endregion
}