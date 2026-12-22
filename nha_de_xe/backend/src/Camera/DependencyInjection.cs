using Microsoft.Extensions.DependencyInjection;

namespace NhaXe.Camera;

public static class DependencyInjection
{
    public static IServiceCollection AddNhaXeCamera(this IServiceCollection services, CameraGatewayOptions options)
    {
        services.AddSingleton(options);
        services.AddHttpClient(Go2RtcGatewayClient.HttpClientGateway, c =>
        {
            c.Timeout = Timeout.InfiniteTimeSpan; // từng lời gọi tự đặt CancellationToken timeout để stream MJPEG không bị ngắt
        });
        services.AddHttpClient(Go2RtcGatewayClient.HttpClientTrucTiep, c =>
        {
            c.Timeout = Timeout.InfiniteTimeSpan;
        });
        services.AddSingleton<ICameraGatewayClient, Go2RtcGatewayClient>();
        services.AddSingleton<ICameraTrangThaiStore, CameraTrangThaiStore>();
        services.AddScoped<CameraDongBoTrangThaiService>();
        services.AddSingleton<CameraAiCoordinator>();
        services.AddHostedService<CameraAiWorker>();
        return services;
    }
}
