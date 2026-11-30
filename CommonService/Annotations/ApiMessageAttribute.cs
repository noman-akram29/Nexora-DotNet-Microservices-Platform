namespace CommonService.Annotations;

/// <summary>
/// Used to set a custom message for a successful Response from an endpoint.
/// Example: [ApiMessage("Successfully retrieved the order list")]
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public class ApiMessageAttribute : Attribute
{
    public string Message { get; }

    public ApiMessageAttribute(string message)
    {
        Message = message;
    }
}
