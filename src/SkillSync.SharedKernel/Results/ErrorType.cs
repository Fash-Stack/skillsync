namespace SkillSync.SharedKernel.Results;

public enum ErrorType
{
    Failure = 0,
    Validation = 1,
    Unauthorized = 2,
    NotFound = 3,
    Conflict = 4,
    Problem = 5,
    Forbidden = 6,
    BadGateway = 7
}
