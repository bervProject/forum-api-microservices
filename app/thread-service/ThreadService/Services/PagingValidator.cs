namespace ThreadService.Services;

using ThreadService.Model;

public static class PagingValidator
{
    public static bool IsValid(Paginated paginated)
    {
        return paginated.Limit >= 1 && paginated.Page >= 0;
    }

    /// <summary>
    /// Returns HTTP 400 when paging is invalid (limit &lt; 1 or page &lt; 0), otherwise null.
    /// </summary>
    public static IResult? Validate(Paginated paginated)
    {
        return IsValid(paginated) ? null : Results.BadRequest();
    }
}
