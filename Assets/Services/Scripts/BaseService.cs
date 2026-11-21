using UnityEngine;

namespace AngryKoala.Services
{
    public abstract class BaseService<T> : MonoBehaviour, IService where T : class, IService
    {
        [SerializeField] protected bool _autoRegister = true;

        protected virtual void Awake()
        {
            if (_autoRegister)
            {
                Register();
            }
        }

        public void Register()
        {
            if (this is not T service)
            {
                Debug.LogError($"{GetType().Name} cannot register as {typeof(T).Name}: it does not implement it", this);
                return;
            }

            ServiceLocator.Register(service);
        }

        public void Deregister()
        {
            if (this is T service)
            {
                ServiceLocator.Deregister(service);
            }
        }

        protected virtual void OnDestroy()
        {
            Deregister();
        }
    }
}
