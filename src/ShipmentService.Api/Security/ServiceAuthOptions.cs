namespace ShipmentService.Security;

public sealed class ServiceAuthOptions
{
    public const string SectionName = "ServiceAuth";

    public string ApiKey { get; set; } = "";
}
