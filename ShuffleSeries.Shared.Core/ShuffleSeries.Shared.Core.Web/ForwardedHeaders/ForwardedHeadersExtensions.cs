using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ShuffleSeries.Shared.Core.Web.ForwardedHeaders;

public static class ForwardedHeadersExtensions
{
    /// <summary>
    /// Ters proxy (Reverse Proxy / Ingress / Load Balancer) arkasındaki gerçek istemci IP ve protokolünü
    /// güvenli bir şekilde çözen merkezi ForwardedHeaders yapılandırması.
    /// Spoofing'e karşı ForwardLimit = 1 sabitlemesi ve özel ağ CIDR tanımlarını içerir.
    /// </summary>
    public static IServiceCollection AddSharedForwardedHeaders(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
                                     | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;

            // İstemcinin rastgele X-Forwarded-For dizisi enjekte etmesini önle
            options.ForwardLimit = 1;

            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();

            // Varsayılan yalnız loopback: özel ağlardaki her eş X-Forwarded-For ile IP taklidi yapabileceğinden
            // güvenilen vekil ağları ortam konfigürasyonundan (ForwardedHeaders:KnownNetworks, CIDR) gelir.
            options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Loopback, 8));
            options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.IPv6Loopback, 128));

            foreach (var cidr in ReadList(configuration, "ForwardedHeaders:KnownNetworks"))
            {
                if (System.Net.IPNetwork.TryParse(cidr, out var network))
                {
                    options.KnownIPNetworks.Add(network);
                }
            }

            // Konfigürasyondan ek vekil sunucu / ağ IP'si varsa ekle (Dizi veya virgülle ayrılmış string desteği)
            foreach (var proxy in ReadList(configuration, "ForwardedHeaders:KnownProxies"))
            {
                if (IPAddress.TryParse(proxy, out var ip))
                {
                    options.KnownProxies.Add(ip);
                }
            }
        });

        return services;
    }

    private static string[] ReadList(IConfiguration configuration, string key) =>
        configuration.GetSection(key).Get<string[]>()
        ?? configuration[key]?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        ?? [];
}
