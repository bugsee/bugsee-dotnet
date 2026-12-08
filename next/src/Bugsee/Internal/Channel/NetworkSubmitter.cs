using System;
using System.Threading;

namespace BugseePlugin.Internal.Channel
{
    /// <summary>
    /// Hands managed network events to the channel (workbook 5.3.1 to 5.3.3).
    ///
    /// - ALWAYS <c>requiresFiltering = true</c> (5.3.2). On Android <c>false</c> skips the customer's network
    ///   filter AND the built-in sanitizer, shipping headers, query parameters and bodies unredacted. There is no
    ///   way to ask this class for <c>false</c>.
    /// - iOS drops network events while Launching; <see cref="ChannelHolder"/> holds them until Launched using
    ///   <see cref="ChannelPlatformFacts.HoldsNetworkUntilLaunched"/> (5.3.3).
    /// - Building the native event is the adapter's job. On iOS 7.2.0 the native factory returns nil, recorded as
    ///   <see cref="ChannelPlatformFacts.NativeNetworkFactoryReturnsNull"/>; the adapter must use the public
    ///   initializer and still submit through here.
    /// </summary>
    internal sealed class NetworkSubmitter
    {
        private readonly ChannelHolder _holder;
        private readonly FilterPipeline<NetworkEventRecord> _pipeline;
        private ManagedFilter<NetworkEventRecord>? _filter;

        public NetworkSubmitter(ChannelHolder holder, FilterPipeline<NetworkEventRecord> pipeline)
        {
            _holder = holder ?? throw new ArgumentNullException(nameof(holder));
            _pipeline = pipeline ?? throw new ArgumentNullException(nameof(pipeline));
        }

        public void SetFilter(ManagedFilter<NetworkEventRecord>? filter) => Volatile.Write(ref _filter, filter);

        public void Add(NetworkEventRecord networkEvent)
        {
            if (networkEvent == null) throw new ArgumentNullException(nameof(networkEvent));
            var filter = Volatile.Read(ref _filter);
            if (filter == null)
            {
                Deliver(networkEvent);
                return;
            }
            _pipeline.Run(networkEvent, filter, Deliver, FilterDeadlinePolicy.For(FilterKind.Network, _holder.Current?.Platform.Platform));
        }

        private void Deliver(NetworkEventRecord networkEvent)
            => _holder.Submit(SubmissionKind.Network, channel => channel.AddNetworkEvent(networkEvent, true));
    }
}
