namespace LangLab.BuildingBlocks.Infrastructure.Persistence;

public static class SqlServerErrors
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public static bool IsUniqueViolation(int number) => number is UniqueIndexViolation or UniqueConstraintViolation;
}
