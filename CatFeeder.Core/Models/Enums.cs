namespace CatFeeder.Core.Models;

public enum UserRole
{
    Owner = 1,
    Administrator = 2
}

public enum FeederType
{
    Portioner = 1,
    Auger = 2
}

public enum FeedingSource
{
    Manual = 1,
    Schedule = 2
}

public enum FeedingState
{
    Idle = 1,
    Dispensing = 2
}
