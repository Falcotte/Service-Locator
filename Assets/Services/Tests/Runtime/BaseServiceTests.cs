using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace AngryKoala.Services.Tests
{
    public sealed class BaseServiceTests
    {
        private readonly List<GameObject> _gameObjects = new();

        private const string _reloadSceneName = "ServiceSceneReloadTest";

        [SetUp]
        public void SetUp()
        {
            ServiceLocator.ResetStatics();
            ServiceLocator.Verbose = false;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (GameObject gameObject in _gameObjects)
            {
                if (gameObject != null)
                {
                    Object.Destroy(gameObject);
                }
            }

            _gameObjects.Clear();

            yield return null;

            ServiceLocator.ResetStatics();
        }

        [UnityTest]
        public IEnumerator Awake_RegistersService()
        {
            PlayModeTestService service = Create<PlayModeTestService>();

            yield return null;

            Assert.That(ServiceLocator.Get<IPlayModeTestService>(), Is.SameAs(service));
        }

        [UnityTest]
        public IEnumerator Destroy_DeregistersService()
        {
            PlayModeTestService service = Create<PlayModeTestService>();
            IService deregisteredService = null;
            ServiceLocator.OnServiceDeregistered += (_, instance) => deregisteredService = instance;

            Object.Destroy(service.gameObject);
            yield return null;

            Assert.That(ReferenceEquals(deregisteredService, service), Is.True);
            Assert.That(ServiceLocator.IsRegistered<IPlayModeTestService>(), Is.False);
        }

        [UnityTest]
        public IEnumerator Destroy_LeavesOriginal_WhenDuplicateIsDestroyed()
        {
            PlayModeTestService original = Create<PlayModeTestService>();

            LogAssert.Expect(LogType.Warning, new Regex("already registered"));
            PlayModeTestService duplicate = Create<PlayModeTestService>();

            Object.Destroy(duplicate.gameObject);
            yield return null;

            Assert.That(ServiceLocator.Get<IPlayModeTestService>(), Is.SameAs(original));
        }

        [UnityTest]
        public IEnumerator Get_LogsErrorAndReturnsNull_WhenRegisteredServiceIsDestroyed()
        {
            UnmanagedPlayModeTestService service = Create<UnmanagedPlayModeTestService>();
            service.Register();

            Object.Destroy(service.gameObject);
            yield return null;

            LogAssert.Expect(LogType.Error, new Regex(nameof(IPlayModeTestService)));
            Assert.That(ServiceLocator.Get<IPlayModeTestService>(), Is.Null);
        }

        [UnityTest]
        public IEnumerator Register_ReplacesDestroyedService()
        {
            UnmanagedPlayModeTestService destroyedService = Create<UnmanagedPlayModeTestService>();
            destroyedService.Register();

            Object.Destroy(destroyedService.gameObject);
            yield return null;

            System.Type deregisteredType = null;
            IService deregisteredService = null;
            ServiceLocator.OnServiceDeregistered += (type, instance) =>
            {
                deregisteredType = type;
                deregisteredService = instance;
            };

            PlayModeTestService service = Create<PlayModeTestService>();

            Assert.That(ServiceLocator.Get<IPlayModeTestService>(), Is.SameAs(service));
            Assert.That(deregisteredType, Is.EqualTo(typeof(IPlayModeTestService)));
            Assert.That(ReferenceEquals(deregisteredService, destroyedService), Is.True);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator WhenRegistered_FindsReplacementInstalledWhileRemovingDestroyedService()
        {
            UnmanagedPlayModeTestService original = Create<UnmanagedPlayModeTestService>();
            original.Register();
            Object.Destroy(original.gameObject);
            yield return null;

            UnmanagedPlayModeTestService replacement = Create<UnmanagedPlayModeTestService>();
            ServiceLocator.OnServiceDeregistered += (_, instance) =>
            {
                if (ReferenceEquals(instance, original))
                {
                    replacement.Register();
                }
            };

            int calls = 0;
            IPlayModeTestService received = null;
            ServiceLocator.WhenRegistered<IPlayModeTestService>(service =>
            {
                calls++;
                received = service;
            });

            Assert.That(received, Is.SameAs(replacement));
            replacement.Deregister();
            replacement.Register();
            Assert.That(calls, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator WhenRegistered_SkipsDestroyedSubscriber()
        {
            PlayModeTestSubscriber destroyedSubscriber = Create<PlayModeTestSubscriber>();
            PlayModeTestSubscriber subscriber = Create<PlayModeTestSubscriber>();
            destroyedSubscriber.WaitForService();
            subscriber.WaitForService();

            Object.Destroy(destroyedSubscriber.gameObject);
            yield return null;

            Create<PlayModeTestService>();

            Assert.That(destroyedSubscriber.CallCount, Is.Zero);
            Assert.That(subscriber.CallCount, Is.EqualTo(1));
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator SceneReload_RegistersServiceOfNewScene()
        {
            string[] sceneGuids = AssetDatabase.FindAssets($"{_reloadSceneName} t:Scene");
            string scenePath = AssetDatabase.GUIDToAssetPath(sceneGuids[0]);
            var parameters = new LoadSceneParameters(LoadSceneMode.Single);

            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scenePath, parameters);
            ServiceLocator.TryGet(out IPlayModeTestService firstService);

            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scenePath, parameters);
            yield return null;

            bool found = ServiceLocator.TryGet(out IPlayModeTestService secondService);

            Assert.That(firstService, Is.Not.Null);
            Assert.That(found, Is.True);
            Assert.That(ReferenceEquals(secondService, firstService), Is.False);
            LogAssert.NoUnexpectedReceived();
        }
#endif

        private T Create<T>() where T : Component
        {
            var gameObject = new GameObject(typeof(T).Name);
            _gameObjects.Add(gameObject);

            return gameObject.AddComponent<T>();
        }
    }
}
