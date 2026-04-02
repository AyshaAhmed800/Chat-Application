using Proto;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ChatApplication.Common
{

    public class ProtoActorService
    {
        private ActorSystem _system = null!;
        private PID _actor = null!;

        public event Action<string>? MessageReceived;

        public void Start()
        {
            _system = new ActorSystem();
            var props = Props.FromFunc(ctx =>
            {
                if (ctx.Message is string msg)
                {
                  
                }

                return Task.CompletedTask;
            });

            _actor = _system.Root.Spawn(props);
        }

        public void Send(string message)
        {
            _system.Root.Send(_actor, message);
        }

        public void Stop()
        {
            _system?.ShutdownAsync();
        }
    }
}
