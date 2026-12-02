using System;
using System.Collections.Generic;
namespace Albetros.Core
{
    public sealed class PersistenceFailures
    {
        public static readonly PersistenceFailures RepositoryWrites = new PersistenceFailures(); private readonly object gate=new object();
        private Exception first;
        public void Record(Exception error){if(error==null)throw new ArgumentNullException("error");lock(gate){if(first==null)first=error;}}
        public void Run(Action action){try{action();}catch(Exception e){Record(e);throw;}}
        public void RequireSuccess(){lock(gate){if(first!=null)throw new InvalidOperationException("Persistence failure recorded.",first);}}
    }
}
