namespace ShuffleSeries.Shared.Core.Application.Common.Interfaces;

/// <summary>Lets a service call another service in the name of the user it is working for.</summary>
public interface IAccessTokenContext
{
    /// <summary>The "Authorization" header of the current request. Empty outside of a request. Never log it.</summary>
    string AuthorizationHeader { get; }
}
