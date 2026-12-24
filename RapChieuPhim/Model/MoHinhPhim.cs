namespace Model;
public sealed record Movie(Guid Id,string Title,string Description,int DurationMinutes,string Rating,Guid[] GenreIds,string Status);
public sealed record MovieInput(string? Title,string? Description,int DurationMinutes,string? Rating,Guid[]? GenreIds);
public sealed record Genre(Guid Id,string Name);
public sealed record GenreInput(string? Name);
public sealed record MovieSearchQuery(string Keyword,Guid? GenreId,int Page,int PageSize);
public sealed record MoviePage(long TotalItems,int Page,int PageSize,IReadOnlyList<Movie> Data);
