using Bubox.Application.Interfaces;
using Bubox.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Bubox.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAddressService, AddressService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<IMenuService, MenuService>();
        services.AddScoped<IMenuCategoryService, MenuCategoryService>();
        services.AddScoped<IGeneralService, GeneralService>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddScoped<OrderStatusEngine>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IOrderAdminService, OrderAdminService>();
        services.AddScoped<IAdminOrderBoardService, AdminOrderBoardService>();
        services.AddScoped<IKitchenService, KitchenService>();
        services.AddScoped<SalesReportCalculator>();
        services.AddScoped<ISalesReportService, SalesReportService>();
        services.AddScoped<IBookClosingService, BookClosingService>();
        services.AddScoped<IMenuCostService, MenuCostService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IVoucherService, VoucherService>();
        services.AddScoped<WilayahCodeResolver>();
        services.AddScoped<DeliveryCoverageService>();
        services.AddScoped<IDeliveryAdminService, DeliveryAdminService>();
        services.AddScoped<IOutletService, OutletService>();
        services.AddScoped<IHomeContentService, HomeContentService>();
        services.AddScoped<IKnowledgeService, KnowledgeService>();
        return services;
    }
}
