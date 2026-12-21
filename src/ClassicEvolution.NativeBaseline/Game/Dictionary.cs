using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;

static class Dictionary
{
    static public void ThreadSafeRemove<T, T2>(this Dictionary<T, T2> dictionary, T Key)
    {
        Monitor.Enter(dictionary);
        try
        {
            if (dictionary.ContainsKey(Key)) { dictionary.Remove(Key); }
            Monitor.PulseAll(dictionary);
        }
        finally { Monitor.Exit(dictionary); }
    }
    static public void ThreadSafeAdd<T, T2>(this Dictionary<T, T2> dictionary, T Key, T2 Value)
    {
        try
        {
            Monitor.Enter(dictionary);
            try
            {
                if (dictionary.ContainsKey(Key))
                    dictionary[Key] = Value;
                else
                    dictionary.Add(Key, Value);
                Monitor.PulseAll(dictionary);
            }
            finally { Monitor.Exit(dictionary); }
        }
        catch (Exception X) { Console.WriteLine(X); }
    }
    static public List<T> ThreadSafeDictionary<T>(this List<T> dictionary)
    {
        List<T> copy;
        Monitor.Enter(dictionary);
        try
        {
            copy = new List<T>(dictionary); Monitor.PulseAll(dictionary);
        }
        finally { Monitor.Exit(dictionary); }
        return copy;
    }
    static public ICollection<T> ThreadSafeDictionary<T>(this ICollection<T> dictionary)
    {
        ICollection<T> copy;
        Monitor.Enter(dictionary);
        try
        {
            copy = dictionary.ToList();
            Monitor.PulseAll(dictionary);
        }
        finally { Monitor.Exit(dictionary); }
        return copy;
    }
    static public Dictionary<T, T2> ThreadSafeDictionary<T, T2>(this Dictionary<T, T2> dictionary)
    {
        Dictionary<T, T2> copy;
        Monitor.Enter(dictionary);
        try
        {
            copy = new Dictionary<T, T2>(dictionary); Monitor.PulseAll(dictionary);
        }
        finally { Monitor.Exit(dictionary); }
        return copy;
    }
}
