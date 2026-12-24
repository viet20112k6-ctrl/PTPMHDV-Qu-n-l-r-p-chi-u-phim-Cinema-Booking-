using DAL;
using Model;
namespace BLL;

// Tầng nghiệp vụ độc lập với HTTP: kiểm tra dữ liệu, sau đó gọi kho dữ liệu.
public interface IMovieBusiness
{
    Task<IReadOnlyList<Movie>> List();
    Task<Movie> Find(Guid id);
    Task<Movie> Save(Guid? id, MovieInput input);
    Task Retire(Guid id);
    Task<MoviePage> Search(string? keyword, Guid? genreId, int? page, int? pageSize);
    Task<IReadOnlyList<Genre>> Genres();
    Task<Genre> AddGenre(GenreInput input);
}
public sealed class MovieBusiness(IMovieRepository repository) : IMovieBusiness
{
    static BusinessException Missing() => new(404, "MOVIE_NOT_FOUND", "Không tìm thấy phim.");
    public Task<IReadOnlyList<Movie>> List() => repository.List();
    public async Task<Movie> Find(Guid id) => await repository.Find(id) ?? throw Missing();
    public Task<Movie> Save(Guid? id, MovieInput input)
    {
        var title = (input.Title ?? "").Trim();
        var desc = (input.Description ?? "").Trim();
        var rating = (input.Rating ?? "").Trim().ToUpperInvariant();
        var ids = input.GenreIds ?? [];
        if (title.Length is < 1 or > 200 || desc.Length > 5000 ||
            input.DurationMinutes is < 30 or > 400 || rating.Length is < 1 or > 12 ||
            ids.Length is < 1 or > 20 || ids.Contains(Guid.Empty) || ids.Distinct().Count() != ids.Length)
            throw new BusinessException(400, "INVALID_MOVIE", "Tên phim, thời lượng 30–400 phút, phân loại và thể loại hợp lệ là bắt buộc.");
        return repository.Save(id, new(title, desc, input.DurationMinutes, rating, ids));
    }
    public async Task Retire(Guid id)
    {
        if (!await repository.Retire(id)) throw Missing();
    }
    public Task<MoviePage> Search(string? keyword, Guid? genreId, int? page, int? pageSize)
    {
        var term = (keyword ?? "").Trim();
        var index = page ?? 1;
        var size = pageSize ?? 10;
        if (term.Length > 200 || genreId == Guid.Empty || index is < 1 or > 1_000_000 || size is < 1 or > 100)
            throw new BusinessException(400, "INVALID_MOVIE_SEARCH", "Từ khóa tối đa 200 ký tự, trang 1–1000000 và kích thước 1–100.");
        return repository.Search(new(term, genreId, index, size));
    }
    public Task<IReadOnlyList<Genre>> Genres() => repository.Genres();
    public Task<Genre> AddGenre(GenreInput input)
    {
        var name = (input.Name ?? "").Trim();
        if (name.Length is < 1 or > 80) throw new BusinessException(400, "INVALID_GENRE", "Tên thể loại từ 1–80 ký tự.");
        return repository.AddGenre(name);
    }
}
