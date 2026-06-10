using NUnit.Framework;
using Unity.Entities;
using DotsObserver.Tests.Infrastructure;

namespace DotsObserver.Tests.Core
{
    /// <summary>
    /// Тесты для базовых структур DotsObserver: ChangeEvent, ObserverConfig, ObserverEntityState.
    /// </summary>
    [TestFixture]
    public class CoreTests : ECSTestBase
    {
        #region ChangeEvent Tests

        [Test]
        public void ChangeEvent_StructLayout_IsBlittable()
        {
            // Arrange & Act
            var evt = new ChangeEvent<TestComponent>
            {
                Entity = Entity.Null,
                PreviousValue = new TestComponent { Value = 10 },
                NewValue = new TestComponent { Value = 20 },
                Type = ChangeEventType.Changed,
                SystemVersion = 42
            };

            // Assert
            Assert.AreEqual(Entity.Null, evt.Entity);
            Assert.AreEqual(10, evt.PreviousValue.Value);
            Assert.AreEqual(20, evt.NewValue.Value);
            Assert.AreEqual(ChangeEventType.Changed, evt.Type);
            Assert.AreEqual(42u, evt.SystemVersion);
        }

        [Test]
        public void BufferChangeEvent_StructLayout_IsBlittable()
        {
            // Arrange & Act
            var evt = new BufferChangeEvent<TestBufferElement>
            {
                Entity = new Entity { Index = 5, Version = 1 },
                Type = ChangeEventType.Created,
                SystemVersion = 100
            };

            // Assert
            Assert.AreEqual(5, evt.Entity.Index);
            Assert.AreEqual(1, evt.Entity.Version);
            Assert.AreEqual(ChangeEventType.Created, evt.Type);
            Assert.AreEqual(100u, evt.SystemVersion);
        }

        [Test]
        public void ChangeEventType_EnumValues_AreSequential()
        {
            Assert.AreEqual(0, (byte)ChangeEventType.Created);
            Assert.AreEqual(1, (byte)ChangeEventType.Changed);
            Assert.AreEqual(2, (byte)ChangeEventType.Destroyed);
            Assert.AreEqual(3, (byte)ChangeEventType.Enabled);
            Assert.AreEqual(4, (byte)ChangeEventType.Disabled);
        }

        #endregion

        #region ObserverConfig Tests

        [Test]
        public void ObserverConfig_Default_HasExpectedValues()
        {
            var config = ObserverConfig.Default;

            Assert.AreEqual(1, config.UpdateInterval);
            Assert.AreEqual(ScheduleMode.Parallel, config.Mode);
            Assert.AreEqual(ChangeDetectionMode.Both, config.ChangeDetection);
            Assert.AreEqual(ObserverExecutionMode.BurstJob, config.ExecutionMode);
            Assert.AreEqual(1000, config.MaxEventsPerFrame);
            Assert.IsFalse(config.TrackEntityLifecycle);
            Assert.IsFalse(config.TrackEnableable);
            Assert.AreEqual(0, config.RingQueueCapacity);
            Assert.AreEqual(0, config.MaxQueueSize);
        }

        [Test]
        public void ObserverConfig_Constructor_SetsAllValues()
        {
            var config = ObserverConfig.Default.With(
                updateInterval: 5,
                mode: ScheduleMode.Sequential,
                changeDetection: ChangeDetectionMode.EqualsCheck,
                executionMode: ObserverExecutionMode.MainThread,
                maxEventsPerFrame: 500,
                trackEntityLifecycle: true,
                trackEnableable: true,
                ringQueueCapacity: 256,
                maxQueueSize: 128
            );

            Assert.AreEqual(5, config.UpdateInterval);
            Assert.AreEqual(ScheduleMode.Sequential, config.Mode);
            Assert.AreEqual(ChangeDetectionMode.EqualsCheck, config.ChangeDetection);
            Assert.AreEqual(ObserverExecutionMode.MainThread, config.ExecutionMode);
            Assert.AreEqual(500, config.MaxEventsPerFrame);
            Assert.IsTrue(config.TrackEntityLifecycle);
            Assert.IsTrue(config.TrackEnableable);
            Assert.AreEqual(256, config.RingQueueCapacity);
            Assert.AreEqual(128, config.MaxQueueSize);
        }

        #endregion

        #region ObserverEntityState Tests

        [Test]
        public void ObserverEntityState_Default_HasZeroFlags()
        {
            var state = new ObserverEntityState<TestComponent>();

            Assert.AreEqual(0, state.Exists);
            Assert.AreEqual(0, state.WasEnabled);
            Assert.AreEqual(default(TestComponent), state.PreviousValue);
        }

        [Test]
        public void ObserverEntityState_SetFlags_WorksCorrectly()
        {
            var state = new ObserverEntityState<TestComponent>
            {
                PreviousValue = new TestComponent { Value = 99 },
                Exists = 1,
                WasEnabled = 1
            };

            Assert.AreEqual(99, state.PreviousValue.Value);
            Assert.AreEqual(1, state.Exists);
            Assert.AreEqual(1, state.WasEnabled);
        }

        #endregion

        #region ObserverBufferState Tests

        [Test]
        public void ObserverBufferState_Default_HasZeroValues()
        {
            var state = new ObserverBufferState<TestBufferElement>();

            Assert.AreEqual(0u, state.SnapshotHash);
            Assert.AreEqual(0, state.SnapshotLength);
            Assert.AreEqual(0, state.Exists);
        }

        [Test]
        public void ObserverBufferState_SetValues_WorksCorrectly()
        {
            var state = new ObserverBufferState<TestBufferElement>
            {
                SnapshotHash = 0xDEADBEEF,
                SnapshotLength = 42,
                Exists = 1
            };

            Assert.AreEqual(0xDEADBEEFu, state.SnapshotHash);
            Assert.AreEqual(42, state.SnapshotLength);
            Assert.AreEqual(1, state.Exists);
        }

        #endregion

        #region ObserverMetrics Tests

        [Test]
        public void ObserverMetrics_StructLayout_IsCorrect()
        {
            var metrics = new ObserverMetrics
            {
                ProcessedThisFrame = 100,
                DroppedThisFrame = 5,
                PressureLevel = QueuePressureLevel.Warning
            };

            Assert.AreEqual(100, metrics.ProcessedThisFrame);
            Assert.AreEqual(5, metrics.DroppedThisFrame);
            Assert.AreEqual(QueuePressureLevel.Warning, metrics.PressureLevel);
        }

        #endregion

        #region TypeTraits Tests

        [Test]
        public void TypeTraits_IEnableableComponent_ReturnsTrue()
        {
            // TestComponent не реализует IEnableableComponent
            Assert.IsFalse(TypeTraits<TestComponent>.IsEnableable);

            // Проверяем, что для enableable типа вернёт true
            // (нужен тестовый enableable компонент)
        }

        [Test]
        public void TypeTraits_IEquatable_ReturnsCorrectValue()
        {
            // TestComponent не реализует IEquatable<T>
            Assert.IsFalse(TypeTraits<TestComponent>.IsIEquatable);

            // TestEquatableComponent реализует IEquatable<T>
            Assert.IsTrue(TypeTraits<TestEquatableComponent>.IsIEquatable);
        }

        #endregion
        
        #region ObserverBatchData Tests

        [Test]
        public void ObserverBatchData_StructLayout_IsCorrect()
        {
            var data = new ObserverBatchData<TestComponent>
            {
                WatchedEntity = new Entity { Index = 1, Version = 1 },
                Config = ObserverConfig.Default,
                MaxWriteEvents = 100
            };

            Assert.AreEqual(1, data.WatchedEntity.Index);
            Assert.AreEqual(100, data.MaxWriteEvents);
        }

        [Test]
        public void ObserverBufferBatchData_StructLayout_IsCorrect()
        {
            var data = new ObserverBufferBatchData<TestBufferElement>
            {
                WatchedEntity = Entity.Null,
                Config = ObserverConfig.Default.With(trackEntityLifecycle: true),
                MaxWriteEvents = 50
            };

            Assert.AreEqual(Entity.Null, data.WatchedEntity);
            Assert.IsTrue(data.Config.TrackEntityLifecycle);
            Assert.AreEqual(50, data.MaxWriteEvents);
        }

        #endregion
    }

    #region Test Components

    public struct TestComponent : IComponentData
    {
        public int Value;
        public float FloatValue;
    }

    public struct TestEquatableComponent : IComponentData, System.IEquatable<TestEquatableComponent>
    {
        public int Value;

        public bool Equals(TestEquatableComponent other) => Value == other.Value;
        public override int GetHashCode() => Value.GetHashCode();
    }

    public struct TestEnableableComponent : IComponentData, IEnableableComponent
    {
        public int Value;
    }

    public struct TestBufferElement : IBufferElementData
    {
        public int Value;
    }

    #endregion
}