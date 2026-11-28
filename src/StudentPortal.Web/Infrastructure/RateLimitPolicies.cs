namespace StudentPortal.Web.Infrastructure;

public static class RateLimitPolicies
{
    /// <summary>Tối đa 10 lần POST đăng nhập/đăng ký mỗi phút cho mỗi IP.</summary>
    public const string Auth = "auth";
}
