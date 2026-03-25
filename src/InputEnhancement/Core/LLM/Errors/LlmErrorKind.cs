namespace InputEnhancement.Core.LLM;

public enum LlmErrorKind
{
    Config = 0,
    Authentication = 1,
    Permission = 2,
    InvalidRequest = 3,
    EndpointNotFound = 4,
    RateLimited = 5,
    Timeout = 6,
    Network = 7,
    Server = 8,
    Unknown = 9
}