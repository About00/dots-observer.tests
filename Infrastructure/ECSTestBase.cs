using NUnit.Framework;
using Unity.Entities;
using Unity.Jobs;

namespace DotsObserver.Tests.Infrastructure
{
    /// <summary>
    /// Базовый класс для всех ECS/DOTS тестов DotsObserver.
    /// Создаёт изолированный World и чистит ресурсы после каждого теста.
    /// </summary>
    public abstract class ECSTestBase
    {
        protected World World { get; private set; }
        protected EntityManager EntityManager => World.EntityManager;
        protected TestSystemBase TestSystem { get; private set; }

        protected JobHandle Dependency
        {
            get => TestSystem.GetSystemState().Dependency;
            set => TestSystem.GetSystemState().Dependency = value;
        }

        protected uint GlobalSystemVersion => TestSystem.GetSystemState().GlobalSystemVersion;
        protected uint LastSystemVersion => TestSystem.GetSystemState().LastSystemVersion;

        [SetUp]
        public virtual void SetUp()
        {
            World = new World("TestWorld_" + TestContext.CurrentContext.Test.Name);
            TestSystem = World.CreateSystemManaged<TestSystemBase>();
        }

        [TearDown]
        public virtual void TearDown()
        {
            if (World != null && World.IsCreated)
            {
                var systems = World.Systems;
                foreach (var sys in systems)
                {
                    if (sys is SystemBase sb)
                        sb.Enabled = false;
                }
                World.Dispose();
            }
        }

        /// <summary>
        /// Создаёт entity с компонентом T и возвращает его.
        /// </summary>
        protected Entity CreateEntity<T>(T componentData = default) where T : unmanaged, IComponentData
        {
            var entity = EntityManager.CreateEntity();
            EntityManager.AddComponentData(entity, componentData);
            return entity;
        }
        
        /// <summary>
        /// Создаёт entity с несколькими компонентами.
        /// </summary>
        protected Entity CreateEntityWithComponents<T1, T2>(T1 c1, T2 c2) 
            where T1 : unmanaged, IComponentData
            where T2 : unmanaged, IComponentData
        {
            var entity = EntityManager.CreateEntity();
            EntityManager.AddComponentData(entity, c1);
            EntityManager.AddComponentData(entity, c2);
            return entity;
        }

        /// <summary>
        /// Создаёт entity с DynamicBuffer&lt;T&gt;.
        /// </summary>
        protected Entity CreateEntityWithBuffer<T>() where T : unmanaged, IBufferElementData
        {
            var entity = EntityManager.CreateEntity();
            EntityManager.AddBuffer<T>(entity);
            return entity;
        }

        /// <summary>
        /// Принудительно завершает все job-зависимости.
        /// </summary>
        protected void CompleteAllJobs()
        {
            Dependency.Complete();
        }

        /// <summary>
        /// Выполняет Update на системе и завершает job'ы.
        /// </summary>
        protected void TickSystem<T>(T system) where T : SystemBase
        {
            system.Update();
            CompleteAllJobs();
        }
    }

    /// <summary>
    /// Dummy SystemBase для получения SystemState в тестах.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial class TestSystemBase : SystemBase
    {
        public ref SystemState GetSystemState() => ref CheckedStateRef;
        protected override void OnUpdate() { }
    }
}