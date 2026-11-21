using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AngryKoala.Services.Tests
{
    public sealed class ServiceLocatorTests
    {
        private interface ITestService : IService
        {
        }

        private interface IOtherTestService : IService
        {
        }

        private sealed class TestService : ITestService, IOtherTestService
        {
            public void Register()
            {
                ServiceLocator.Register<ITestService>(this);
            }

            public void Deregister()
            {
                ServiceLocator.Deregister<ITestService>(this);
            }
        }

        [SetUp]
        public void SetUp()
        {
            ServiceLocator.ResetStatics();
            ServiceLocator.Verbose = false;
        }

        [TearDown]
        public void TearDown()
        {
            ServiceLocator.ResetStatics();
        }

        [Test]
        public void Get_ReturnsRegisteredService()
        {
            var service = new TestService();
            ServiceLocator.Register<ITestService>(service);

            Assert.That(ServiceLocator.Get<ITestService>(), Is.SameAs(service));
        }

        [Test]
        public void Get_LogsErrorAndReturnsNull_WhenServiceIsMissing()
        {
            LogAssert.Expect(LogType.Error, new Regex(nameof(ITestService)));

            Assert.That(ServiceLocator.Get<ITestService>(), Is.Null);
        }

        [Test]
        public void TryGet_ReturnsFalseWithoutLogging_WhenServiceIsMissing()
        {
            bool found = ServiceLocator.TryGet(out ITestService service);

            Assert.That(found, Is.False);
            Assert.That(service, Is.Null);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void TryGet_ReturnsRegisteredService()
        {
            var service = new TestService();
            ServiceLocator.Register<ITestService>(service);

            bool found = ServiceLocator.TryGet(out ITestService foundService);

            Assert.That(found, Is.True);
            Assert.That(foundService, Is.SameAs(service));
        }

        [Test]
        public void IsRegistered_FollowsRegistration()
        {
            var service = new TestService();

            Assert.That(ServiceLocator.IsRegistered<ITestService>(), Is.False);

            ServiceLocator.Register<ITestService>(service);
            Assert.That(ServiceLocator.IsRegistered<ITestService>(), Is.True);

            ServiceLocator.Deregister<ITestService>(service);
            Assert.That(ServiceLocator.IsRegistered<ITestService>(), Is.False);
        }

        [Test]
        public void Register_Throws_WhenServiceIsNull()
        {
            Assert.Throws<ArgumentNullException>(() => ServiceLocator.Register<ITestService>(null));
        }

        [Test]
        public void Register_RefusesDuplicateWithWarning()
        {
            var original = new TestService();
            var duplicate = new TestService();
            ServiceLocator.Register<ITestService>(original);

            LogAssert.Expect(LogType.Warning, new Regex("already registered"));
            ServiceLocator.Register<ITestService>(duplicate);

            Assert.That(ServiceLocator.Get<ITestService>(), Is.SameAs(original));
        }

        [Test]
        public void Register_IsSilent_WhenSameInstanceRegistersAgain()
        {
            var service = new TestService();
            int registeredCount = 0;
            ServiceLocator.Register<ITestService>(service);
            ServiceLocator.OnServiceRegistered += (_, _) => registeredCount++;

            ServiceLocator.Register<ITestService>(service);

            Assert.That(registeredCount, Is.Zero);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Register_KeepsTypesApart()
        {
            var service = new TestService();
            ServiceLocator.Register<ITestService>(service);

            Assert.That(ServiceLocator.IsRegistered<IOtherTestService>(), Is.False);
        }

        [Test]
        public void Deregister_LeavesOriginal_WhenCalledWithDuplicate()
        {
            var original = new TestService();
            var duplicate = new TestService();
            ServiceLocator.Register<ITestService>(original);

            ServiceLocator.Deregister<ITestService>(duplicate);

            Assert.That(ServiceLocator.Get<ITestService>(), Is.SameAs(original));
        }

        [Test]
        public void Deregister_IsSilent_WhenNothingIsRegistered()
        {
            ServiceLocator.Deregister<ITestService>(new TestService());

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Events_CarryTypeAndInstance()
        {
            var service = new TestService();
            Type registeredType = null;
            IService registeredService = null;
            Type deregisteredType = null;
            IService deregisteredService = null;

            ServiceLocator.OnServiceRegistered += (type, instance) =>
            {
                registeredType = type;
                registeredService = instance;
            };
            ServiceLocator.OnServiceDeregistered += (type, instance) =>
            {
                deregisteredType = type;
                deregisteredService = instance;
            };

            ServiceLocator.Register<IOtherTestService>(service);
            ServiceLocator.Deregister<IOtherTestService>(service);

            Assert.That(registeredType, Is.EqualTo(typeof(IOtherTestService)));
            Assert.That(registeredService, Is.SameAs(service));
            Assert.That(deregisteredType, Is.EqualTo(typeof(IOtherTestService)));
            Assert.That(deregisteredService, Is.SameAs(service));
        }

        [Test]
        public void Events_KeepCallingOthers_WhenOneHandlerThrows()
        {
            int callCount = 0;
            ServiceLocator.OnServiceRegistered += (_, _) => throw new InvalidOperationException("Test");
            ServiceLocator.OnServiceRegistered += (_, _) => callCount++;

            LogAssert.Expect(LogType.Error, new Regex(nameof(ITestService)));
            LogAssert.Expect(LogType.Exception, new Regex("InvalidOperationException"));
            ServiceLocator.Register<ITestService>(new TestService());

            Assert.That(callCount, Is.EqualTo(1));
            Assert.That(ServiceLocator.IsRegistered<ITestService>(), Is.True);
        }

        [Test]
        public void Events_ArriveInOrder_WhenWaitingCallbackDeregisters()
        {
            var service = new TestService();
            var events = new List<string>();
            ServiceLocator.OnServiceRegistered += (_, _) => events.Add("registered");
            ServiceLocator.OnServiceDeregistered += (_, _) => events.Add("deregistered");
            ServiceLocator.WhenRegistered<ITestService>(_ => ServiceLocator.Deregister<ITestService>(service));

            ServiceLocator.Register<ITestService>(service);

            Assert.That(events, Is.EqualTo(new[] { "registered", "deregistered" }));
        }

        [Test]
        public void WhenRegistered_CallsBackAtOnce_WhenServiceIsRegistered()
        {
            var service = new TestService();
            ITestService receivedService = null;
            ServiceLocator.Register<ITestService>(service);

            ServiceLocator.WhenRegistered<ITestService>(registered => receivedService = registered);

            Assert.That(receivedService, Is.SameAs(service));
        }

        [Test]
        public void WhenRegistered_CallsBackOnce_WhenServiceRegistersLater()
        {
            var service = new TestService();
            int callCount = 0;
            ITestService receivedService = null;

            ServiceLocator.WhenRegistered<ITestService>(registered =>
            {
                callCount++;
                receivedService = registered;
            });

            Assert.That(callCount, Is.Zero);

            ServiceLocator.Register<ITestService>(service);
            ServiceLocator.Deregister<ITestService>(service);
            ServiceLocator.Register<ITestService>(service);

            Assert.That(callCount, Is.EqualTo(1));
            Assert.That(receivedService, Is.SameAs(service));
        }

        [Test]
        public void WhenRegistered_KeepsCallingOthers_WhenOneCallbackThrows()
        {
            int callCount = 0;

            ServiceLocator.WhenRegistered<ITestService>(_ => throw new InvalidOperationException("Test"));
            ServiceLocator.WhenRegistered<ITestService>(_ => callCount++);

            LogAssert.Expect(LogType.Error, new Regex(nameof(ITestService)));
            LogAssert.Expect(LogType.Exception, new Regex("InvalidOperationException"));
            ServiceLocator.Register<ITestService>(new TestService());

            Assert.That(callCount, Is.EqualTo(1));
        }

        [Test]
        public void GetRegisteredServices_ListsTypeAndInstance()
        {
            var service = new TestService();
            var results = new List<KeyValuePair<Type, IService>> { default };
            ServiceLocator.Register<ITestService>(service);

            ServiceLocator.GetRegisteredServices(results);

            Assert.That(results, Has.Count.EqualTo(1));
            Assert.That(results[0].Key, Is.EqualTo(typeof(ITestService)));
            Assert.That(results[0].Value, Is.SameAs(service));
        }

        [Test]
        public void ResetStatics_ClearsServicesCallbacksAndEvents()
        {
            int callCount = 0;
            ServiceLocator.Register<ITestService>(new TestService());
            ServiceLocator.WhenRegistered<IOtherTestService>(_ => callCount++);
            ServiceLocator.OnServiceRegistered += (_, _) => callCount++;

            ServiceLocator.ResetStatics();
            ServiceLocator.Register<IOtherTestService>(new TestService());

            Assert.That(ServiceLocator.IsRegistered<ITestService>(), Is.False);
            Assert.That(callCount, Is.Zero);
        }
    }
}
