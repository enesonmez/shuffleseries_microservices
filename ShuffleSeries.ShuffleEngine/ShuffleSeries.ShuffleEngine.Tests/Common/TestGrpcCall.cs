using Grpc.Core;

namespace ShuffleSeries.ShuffleEngine.Tests.Common;

internal static class TestGrpcCall
{
    public static AsyncUnaryCall<T> Answer<T>(T response) => Create(Task.FromResult(response));

    public static AsyncUnaryCall<T> Failure<T>(StatusCode code) =>
        Create(Task.FromException<T>(new RpcException(new Status(code, "test"))));

    private static AsyncUnaryCall<T> Create<T>(Task<T> response) =>
        new(response, Task.FromResult(new Metadata()), () => Status.DefaultSuccess, () => [], () => { });
}
