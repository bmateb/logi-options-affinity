namespace Loupedeck.DialcraftPlugin
{
    using System;

    /// <summary>A failure whose message is written for the user and can be shown in Options+.</summary>
    public sealed class AffinityException : Exception
    {
        public AffinityException(String message, Boolean isConnectionProblem = false, Exception inner = null)
            : base(message, inner) => this.IsConnectionProblem = isConnectionProblem;

        public Boolean IsConnectionProblem { get; }
    }
}
