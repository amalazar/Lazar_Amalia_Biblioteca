// Services/RecommendationService.cs
// Logica de recomandare, scoasă din endpoint-ul Minimal API din Fișa 5 (Misiunea 3),
// ca să poată fi folosită de ACELAȘI cod și prin REST, și prin gRPC.
using Biblioteca.Data;
using Biblioteca.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.ML;

public record RecommendationResult(int BookId, string Title, float Score, bool Fallback);

// Proiect (intrebarea 2): raspunsul spune si ce metoda s-a folosit
public record ReaderRecommendations(
    int ReaderId, int Ratings, int Threshold, string Method, string Reason,
    List<RecommendationResult> Books);

public class RecommendationService(
    LibraryContext db,
    PredictionEnginePool<BookRating, BookRatingPrediction> pool)
{
    // Pragul de cold start (Fisa 5, regula R3)
    public const int MinRatings = 20;

    // Proiect: pragul castigator din experiment (vezi RAPORT.md).
    // De la acest numar de evaluari folosim MatrixFactorization; sub el, regula R1.
    public const int MfThreshold = 2;

    public async Task<List<RecommendationResult>> RecommendAsync(
        int readerId, int top, CancellationToken ct = default)
    {
        var n = Math.Clamp(top <= 0 ? 5 : top, 1, 20);

        var rated = await db.Rating
            .Where(r => r.ReaderId == readerId)
            .Select(r => r.BookID)
            .ToListAsync(ct);

        var candidates = await db.Book.AsNoTracking()
            .Where(b => !rated.Contains(b.ID))
            .Select(b => new { b.ID, b.Title })
            .ToListAsync(ct);

        var recs = candidates
            .Select(b => new RecommendationResult(b.ID, b.Title,
                pool.Predict("BookRecommender",
                    new BookRating { UserId = readerId, BookId = b.ID }).Score,
                false))
            .Where(r => !float.IsNaN(r.Score))
            .OrderByDescending(r => r.Score)
            .Take(n)
            .ToList();

        if (recs.Count > 0) return recs;

        // cold start: cele mai bine evaluate cărți, cu cel puțin MinRatings evaluări
        var popular = await db.Rating
            .GroupBy(r => r.BookID)
            .Where(g => g.Count() >= MinRatings)
            .Select(g => new { BookID = g.Key, Avg = g.Average(r => r.Stars) })
            .OrderByDescending(x => x.Avg)
            .Take(n)
            .ToListAsync(ct);

        var ids = popular.Select(p => p.BookID).ToList();
        var titles = await db.Book
            .Where(b => ids.Contains(b.ID))
            .ToDictionaryAsync(b => b.ID, b => b.Title, ct);

        return popular
            .Select(p => new RecommendationResult(p.BookID, titles[p.BookID], (float)p.Avg, true))
            .ToList();
    }

    // ---------- Proiect · intrebarea 2 ----------
    // Cititor cu >= MfThreshold evaluari  -> MatrixFactorization (recomandari personale)
    // Cititor cu mai putine evaluari     -> R1: cartile cu cele mai multe evaluari
    public async Task<ReaderRecommendations> RecommendWithThresholdAsync(
        int readerId, int top, CancellationToken ct = default)
    {
        var n = Math.Clamp(top <= 0 ? 5 : top, 1, 20);

        var rated = await db.Rating
            .Where(r => r.ReaderId == readerId)
            .Select(r => r.BookID)
            .ToListAsync(ct);
        var count = rated.Count;

        if (count >= MfThreshold)
        {
            var candidates = await db.Book.AsNoTracking()
                .Where(b => !rated.Contains(b.ID))
                .Select(b => new { b.ID, b.Title })
                .ToListAsync(ct);

            var mf = candidates
                .Select(b => new RecommendationResult(b.ID, b.Title,
                    pool.Predict("BookRecommender",
                        new BookRating { UserId = readerId, BookId = b.ID }).Score,
                    false))
                .Where(r => !float.IsNaN(r.Score))
                .OrderByDescending(r => r.Score)
                .Take(n)
                .ToList();

            if (mf.Count > 0)
                return new(readerId, count, MfThreshold, "MatrixFactorization",
                    $"Cititorul are {count} evaluari (>= pragul de {MfThreshold}): recomandari personale.", mf);
        }

        // R1: cele mai multe evaluari, fara cartile deja evaluate de cititor
        var popular = await db.Rating
            .Where(r => !rated.Contains(r.BookID))
            .GroupBy(r => r.BookID)
            .Select(g => new { BookID = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .Take(n)
            .ToListAsync(ct);

        var ids = popular.Select(p => p.BookID).ToList();
        var titles = await db.Book
            .Where(b => ids.Contains(b.ID))
            .ToDictionaryAsync(b => b.ID, b => b.Title, ct);

        var reason = count < MfThreshold
            ? $"Cititorul are {count} evaluari (sub pragul de {MfThreshold}): cele mai populare carti."
            : $"Cititorul are {count} evaluari, dar modelul nu il cunoaste inca (reantrenati din pagina Admin): cele mai populare carti.";

        return new(readerId, count, MfThreshold, "R1 (cele mai populare)", reason,
            popular.Select(p => new RecommendationResult(p.BookID, titles[p.BookID], p.Count, true)).ToList());
    }
}
