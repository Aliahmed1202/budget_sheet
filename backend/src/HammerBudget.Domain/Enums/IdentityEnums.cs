namespace HammerBudget.Domain.Enums;

public enum UserRole
{
    HIGH_BOARD = 1,
    COUNTRY_MANAGER = 2,
    COUNTRY_FINANCE = 3,
    COUNTRY_HR = 4,
    SYSTEM_ADMIN = 5
}

public enum UserStatus
{
    INVITED = 1,
    ACTIVE = 2,
    LOCKED = 3,
    DEACTIVATED = 4
}

public enum AuthProvider
{
    LOCAL = 1,
    ENTRA = 2
}

public enum ActionTokenPurpose
{
    INVITE = 1,
    PASSWORD_RESET = 2
}
