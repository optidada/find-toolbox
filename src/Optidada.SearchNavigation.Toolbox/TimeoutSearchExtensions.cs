#if NETFRAMEWORK
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using EPiServer.Find;
using EPiServer.Find.Api;
using EPiServer.Find.Api.Querying;

namespace Optidada.SearchNavigation.Toolbox
{
    /// <summary>
    /// SetTimeout for Find 13 (CMS 11). Find 17 (CMS 12) has its own SetTimeout extensions, also for multi searches; a second
    /// one here would make every call ambiguous, so on CMS 12 Find's built-in methods are used.
    /// </summary>
    public static class TimeoutSearchExtensions
    {
        /// <summary>
        /// Fails the multi search after <paramref name="milliseconds"/> instead of waiting for the default timeout. All
        /// searches are sent in one request, so there is one timeout: Find ignores SetTimeout() on the individual searches.
        /// Use the returned multi search.
        /// </summary>
        public static IMultiSearch<TResult> SetTimeout<TResult>(this IMultiSearch<TResult> multiSearch, int milliseconds)
        {
            if (multiSearch == null)
            {
                throw new ArgumentNullException(nameof(multiSearch));
            }

            return new TimeoutMultiSearch<TResult>(multiSearch, milliseconds);
        }

        /// <summary>Fails the request after <paramref name="milliseconds"/> instead of waiting for the default timeout.</summary>
        public static ITypeSearch<TResult> SetTimeout<TResult>(this ITypeSearch<TResult> search, int milliseconds)
            => new Search<TResult, IQuery>(search, context => AddTimeout(context, milliseconds));

        /// <summary>Fails the request after <paramref name="milliseconds"/> instead of waiting for the default timeout.</summary>
        public static ISearch<TResult> SetTimeout<TResult>(this ISearch<TResult> search, int milliseconds)
            => new Search<TResult, IQuery>(search, context => AddTimeout(context, milliseconds));

        private static void AddTimeout(ISearchContext context, int milliseconds)
        {
            var existingAction = context.CommandAction;
            context.CommandAction = command =>
            {
                existingAction?.Invoke(command);
                command.ExplicitRequestTimeout = milliseconds;
            };
        }

        /// <summary>
        /// Find 13 has no way to reach the multi search command: GetResult() always calls IClient.MultiSearch() without a
        /// command action. This multi search has a client that adds one.
        /// </summary>
        private sealed class TimeoutMultiSearch<TResult> : IMultiSearch<TResult>
        {
            private readonly IMultiSearch<TResult> _inner;

            public TimeoutMultiSearch(IMultiSearch<TResult> inner, int milliseconds)
            {
                _inner = inner;
                Client = (IClient)new TimeoutClientProxy(inner.Client, milliseconds).GetTransparentProxy();
            }

            public IClient Client { get; }

            public IList<ISearch<TResult>> Searches => _inner.Searches;

            public bool UsingPreference { get => _inner.UsingPreference; set => _inner.UsingPreference = value; }

            public bool PrimaryFirst { get => _inner.PrimaryFirst; set => _inner.PrimaryFirst = value; }
        }

        /// <summary>Forwards every call to the real client; IClient.MultiSearch(requests, commandAction) also gets the timeout.</summary>
        private sealed class TimeoutClientProxy : RealProxy
        {
            private readonly IClient _client;
            private readonly int _milliseconds;

            public TimeoutClientProxy(IClient client, int milliseconds) : base(typeof(IClient))
            {
                _client = client;
                _milliseconds = milliseconds;
            }

            public override IMessage Invoke(IMessage message)
            {
                var call = (IMethodCallMessage)message;
                var arguments = call.Args;
                if (call.MethodName == nameof(IClient.MultiSearch) && arguments.Length == 2)
                {
                    var existingAction = (Action<MultiSearchCommand>?)arguments[1];
                    arguments[1] = (Action<MultiSearchCommand>)(command =>
                    {
                        existingAction?.Invoke(command);
                        command.ExplicitRequestTimeout = _milliseconds;
                    });
                }

                try
                {
                    var result = call.MethodBase.Invoke(_client, arguments);
                    return new ReturnMessage(result, arguments, arguments.Length, call.LogicalCallContext, call);
                }
                catch (TargetInvocationException exception) when (exception.InnerException != null)
                {
                    return new ReturnMessage(exception.InnerException, call);
                }
            }
        }
    }
}
#endif
