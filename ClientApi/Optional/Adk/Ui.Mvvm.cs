// ClientApi folder: Optional/Adk
// Lives beside Optional/Adk/Mvvm/, not in it: a mod that compiles ADK's own Adk.Mvvm deletes Mvvm/ and keeps this file, so
// observable items sources still follow their changes; a mod without MVVM deletes Optional/Adk/ as a whole.
using System;
using System.Collections;
using Adk.Mvvm;

namespace Acrux.Toolkit
{
    public static partial class Ui
    {
        static partial void SubscribeObservable(IEnumerable items, ref Func<Action<int, IList, IList, int, int>, Action> subscribe)
        {
            var observable = items as INotifyCollectionChanged;
            if (observable == null)
                return;
            subscribe = callback =>
            {
                NotifyCollectionChangedEventHandler handler = (sender, args) =>
                    callback((int)args.Action, UnwrapList(args.NewItems), UnwrapList(args.OldItems),
                        args.NewStartingIndex, args.OldStartingIndex);
                observable.CollectionChanged += handler;
                return () => observable.CollectionChanged -= handler;
            };
        }
    }
}
