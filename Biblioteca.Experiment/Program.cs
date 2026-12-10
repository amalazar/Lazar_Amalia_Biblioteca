// Proiect · Intrebarea 2
// De la cate evaluari recomandarile personale (MatrixFactorization) bat regula
// "cele mai populare" (R1)?  Masura: precizie@5.
//
// Metoda (simulare cold start):
//  - 20% dintre cititori devin "cititori de test"; restul (80%) raman cu toate evaluarile.
//  - Pentru fiecare cititor de test ascundem 8 evaluari (setul de test, mereu acelasi).
//  - Din evaluarile ramase ii dam modelului doar primele k (k = 1, 2, 3, 5, 8, 10).
//  - Pentru fiecare k reantrenam MatrixFactorization (aceleasi optiuni ca in aplicatie)
//    si comparam top 5 MF cu top 5 R1 (cartile cu cele mai multe evaluari).
//  - O carte recomandata e "corecta" daca e printre cele 8 ascunse si are nota >= 4.
//  - precizie@5 = carti corecte / 5, mediata pe cititorii de test.
using System.Diagnostics;
using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Trainers;

const int Seed = 1;
const int TopN = 5;            // precizie@5
const int Hidden = 8;          // evaluari ascunse per cititor de test
const double TestFraction = 0.2;
const float RelevantFrom = 4;  // nota minima pentru "carte potrivita"
int[] ks = [1, 2, 3, 5, 8, 10];

// Configuratiile comparate (difera doar prin pragul de la care folosim MF)
var configs = new (string Name, int Threshold)[]
{
    ("C1: regula R1 pentru toti (referinta)", int.MaxValue),
    ("C2: MF daca cititorul are >= 5 evaluari, altfel R1", 5),
    ("C3: MF daca cititorul are >= 2 evaluari, altfel R1", 2),
};

// ---------- 1. Datele ----------
var all = File.ReadLines("book-ratings.csv").Skip(1)
    .Select(l => l.Split(','))
    .Where(p => p.Length >= 3)
    .Select(p => new Row(int.Parse(p[0]), int.Parse(p[1]), float.Parse(p[2])))
    .ToList();
var books = all.Select(r => r.Book).Distinct().OrderBy(b => b).ToList();
var byUser = all.GroupBy(r => r.User).ToDictionary(g => g.Key, g => g.ToList());

var rnd = new Random(Seed);
var users = byUser.Keys.OrderBy(_ => rnd.Next()).ToList();
int nTest = (int)(users.Count * TestFraction);
var testUsers = users.Take(nTest).ToList();
var trainUsers = users.Skip(nTest).ToList();

// pentru fiecare cititor de test: amestecam evaluarile o singura data
var hidden = new Dictionary<int, List<Row>>();
var pool = new Dictionary<int, List<Row>>();
foreach (var u in testUsers)
{
    var r = new Random(Seed + u);
    var shuffled = byUser[u].OrderBy(_ => r.Next()).ToList();
    hidden[u] = shuffled.Take(Hidden).ToList();
    pool[u] = shuffled.Skip(Hidden).ToList();
}

Console.WriteLine($"Evaluari: {all.Count} · cititori: {byUser.Count} · carti: {books.Count}");
Console.WriteLine($"Cititori de test: {testUsers.Count} · evaluari ascunse / cititor: {Hidden} · precizie@{TopN}");
Console.WriteLine();
Console.WriteLine($"{"k (evaluari cunoscute)",-24}{"R1 (populare)",15}{"MF",10}{"castiga",10}{"timp MF",12}");

var ml = new MLContext(seed: Seed);
var precR1 = new Dictionary<int, double>();
var precMf = new Dictionary<int, double>();

// ---------- 2. Pentru fiecare k ----------
foreach (var k in ks)
{
    var known = testUsers.ToDictionary(u => u, u => pool[u].Take(k).ToList());
    var train = trainUsers.SelectMany(u => byUser[u])
        .Concat(known.Values.SelectMany(x => x))
        .ToList();

    // R1: cartile cu cele mai multe evaluari in datele de antrenare
    var popular = train.GroupBy(r => r.Book)
        .OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
        .Select(g => g.Key).ToList();

    // MF: aceleasi optiuni ca in aplicatie (rank 16, 20 iteratii)
    var sw = Stopwatch.StartNew();
    var model = TrainMf(ml, train);
    sw.Stop();

    // scorurile MF pentru toate cartile necunoscute ale cititorilor de test
    var pairs = testUsers.SelectMany(u => books
            .Where(b => known[u].All(x => x.Book != b))
            .Select(b => new BookRating { UserId = u, BookId = b }))
        .ToList();
    var scores = ml.Data.CreateEnumerable<ScoredRating>(
            model.Transform(ml.Data.LoadFromEnumerable(pairs)), reuseRowObject: false)
        .ToList();

    double sumR1 = 0, sumMf = 0;
    foreach (var u in testUsers)
    {
        var seen = known[u].Select(x => x.Book).ToHashSet();
        var relevant = hidden[u].Where(x => x.Rating >= RelevantFrom).Select(x => x.Book).ToHashSet();

        var topR1 = popular.Where(b => !seen.Contains(b)).Take(TopN);
        var topMf = scores.Where(s => (int)s.UserId == u && !float.IsNaN(s.Score))
            .OrderByDescending(s => s.Score).Take(TopN).Select(s => (int)s.BookId);

        sumR1 += topR1.Count(relevant.Contains) / (double)TopN;
        sumMf += topMf.Count(relevant.Contains) / (double)TopN;
    }
    precR1[k] = sumR1 / testUsers.Count;
    precMf[k] = sumMf / testUsers.Count;
    var win = precMf[k] > precR1[k] ? "MF" : "R1";
    Console.WriteLine($"{k,-24}{precR1[k],15:0.000}{precMf[k],10:0.000}{win,10}{sw.ElapsedMilliseconds,9} ms");
}

// ---------- 3. Pragul de la care MF bate R1 ----------
var crossover = ks.FirstOrDefault(k => ks.Where(x => x >= k).All(x => precMf[x] > precR1[x]));
Console.WriteLine();
Console.WriteLine(crossover > 0
    ? $"MF bate R1 incepand de la k = {crossover} evaluari (si pentru toate valorile mai mari)."
    : "MF nu bate R1 constant pe valorile testate.");
Console.WriteLine("Pentru k = 0 (cititor fara evaluari) MF nu poate recomanda: modelul nu cunoaste cititorul.");

// ---------- 4. Cele 3 configuratii ----------
// fiecare configuratie e evaluata pe toate scenariile k (cititori cu 1..10 evaluari, ponderi egale)
Console.WriteLine();
Console.WriteLine($"{"Configuratia",-55}{"precizie@5",12}");
var results = new List<(string Name, double P)>();
foreach (var (name, threshold) in configs)
{
    var p = ks.Average(k => k >= threshold ? precMf[k] : precR1[k]);
    results.Add((name, p));
    Console.WriteLine($"{name,-55}{p,12:0.000}");
}
var best = results.MaxBy(r => r.P);
Console.WriteLine();
Console.WriteLine($"Castiga: {best.Name} (precizie@5 = {best.P:0.000})");

// ---------- functii si tipuri ----------
static ITransformer TrainMf(MLContext ml, List<Row> train)
{
    var data = ml.Data.LoadFromEnumerable(train.Select(r =>
        new BookRating { UserId = r.User, BookId = r.Book, Rating = r.Rating }));
    var options = new MatrixFactorizationTrainer.Options
    {
        MatrixColumnIndexColumnName = "UserKey",
        MatrixRowIndexColumnName = "BookKey",
        LabelColumnName = "Label",
        NumberOfIterations = 20,
        ApproximationRank = 16,
        NumberOfThreads = 1,   // rezultate reproductibile
        Quiet = true
    };
    var pipeline = ml.Transforms.Conversion.MapValueToKey("UserKey", "UserId")
        .Append(ml.Transforms.Conversion.MapValueToKey("BookKey", "BookId"))
        .Append(ml.Recommendation().Trainers.MatrixFactorization(options));
    return pipeline.Fit(data);
}

record Row(int User, int Book, float Rating);

public class BookRating
{
    public float UserId { get; set; }
    public float BookId { get; set; }
    [ColumnName("Label")] public float Rating { get; set; }
}

public class ScoredRating
{
    public float UserId { get; set; }
    public float BookId { get; set; }
    public float Score { get; set; }
}