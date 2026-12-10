
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc.Rendering;
using Biblioteca.Models;
using Biblioteca.Data;
using Microsoft.Extensions.ML;

public class BooksController : Controller
{
    private readonly LibraryContext _context;
    private readonly DocumentIndex _index;
    private readonly ILogger<BooksController> _logger;

    public BooksController(LibraryContext context, DocumentIndex index, ILogger<BooksController> logger)
    {
        _context = context;
        _index = index;
        _logger = logger;
    }

    // GET: Books (sortare + căutare + filtru editură + paginare)
    public async Task<IActionResult> Index(string? sortOrder, string? currentFilter,
        string? searchString, int? publisherId, int? pageNumber)
    {
        ViewData["CurrentSort"] = sortOrder;
        ViewData["TitleSortParm"] = sortOrder == "title" ? "title_desc" : "title";
        ViewData["PriceSortParm"] = sortOrder == "price" ? "price_desc" : "price";
        ViewData["AuthorSortParm"] = sortOrder == "author" ? "author_desc" : "author";

        if (searchString != null) pageNumber = 1;
        else searchString = currentFilter;
        ViewData["CurrentFilter"] = searchString;

        // [V3] A1: filtru după editură (listă cu opțiunea „Toate”)
        ViewData["CurrentPublisher"] = publisherId;
        ViewData["PublisherFilter"] = new SelectList(
            _context.Publisher.OrderBy(p => p.Name).ToList(), "ID", "Name", publisherId);

        var books = _context.Book.AsQueryable();
        if (!string.IsNullOrEmpty(searchString))
            books = books.Where(b => b.Title.Contains(searchString));
        if (publisherId != null)
            books = books.Where(b => b.Publishers.Any(p => p.ID == publisherId));

        books = sortOrder switch
        {
            "title" => books.OrderBy(b => b.Title),
            "title_desc" => books.OrderByDescending(b => b.Title),
            "price" => books.OrderBy(b => b.Price),
            "price_desc" => books.OrderByDescending(b => b.Price),
            "author" => books.OrderBy(b => b.Author!.LastName),
            "author_desc" => books.OrderByDescending(b => b.Author!.LastName),
            _ => books.OrderByDescending(b => b.Year) // [V2] B0: an, descrescător
        };

        var rows = books.Select(b => new BookListItem(b.ID, b.Title,
            b.Author != null ? b.Author.FirstName + " " + b.Author.LastName : "",
            b.Genre != null ? b.Genre.Name : "",
            b.Price, b.Orders.Count));

        const int pageSize = 6; // [V1] A1: 6 cărți pe pagină
        return View(await PaginatedList<BookListItem>.CreateAsync(rows, pageNumber ?? 1, pageSize));
    }

    // GET: BOOKS/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var book = await _context.Book
            .Include(b => b.Author)
            .Include(b => b.Genre)
            .Include(b => b.Orders).ThenInclude(o => o.Customer)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.ID == id);
        if (book == null) return NotFound();
        return View(book);
    }

    // GET: BOOKS/Create
    public IActionResult Create()
    {
        return View();
    }

    // POST: BOOKS/Create
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("ID,Title,Year,Price,Description,AuthorID,Author,GenreID,Genre,Orders,Publishers")] Book book)
    {
        if (ModelState.IsValid)
        {
            _context.Add(book);
            await _context.SaveChangesAsync();
            await _index.IndexBookAsync(_context, book.ID);
            return RedirectToAction(nameof(Index));
        }
        return View(book);
    }

    // GET: BOOKS/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var book = await _context.Book.FindAsync(id);
        if (book == null) return NotFound();
        var vm = new BookEditViewModel
        {
            ID = book.ID,
            Title = book.Title,
            Year = book.Year,
            Price = book.Price,
            Description = book.Description,
            AuthorID = book.AuthorID,
            GenreID = book.GenreID
        };
        PopulateDropdowns(vm);
        return View(vm);
    }

    // APĂRAREA 2: ViewModel
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, BookEditViewModel vm)
    {
        if (id != vm.ID) return NotFound();
        if (!ModelState.IsValid)
        {
            PopulateDropdowns(vm);
            return View(vm);
        }
        var book = await _context.Book.FindAsync(id);
        if (book is null) return NotFound();
        book.Title = vm.Title; book.Year = vm.Year; book.Price = vm.Price;
        book.Description = vm.Description;
        book.AuthorID = vm.AuthorID; book.GenreID = vm.GenreID;
        await _context.SaveChangesAsync();
        await _index.IndexBookAsync(_context, book.ID);
        return RedirectToAction(nameof(Index));
    }

    private void PopulateDropdowns(BookEditViewModel vm)
    {
        ViewData["AuthorID"] = new SelectList(
            _context.Author.OrderBy(a => a.LastName).ToList(), "ID", "FullName", vm.AuthorID);
        ViewData["GenreID"] = new SelectList(
            _context.Genre.OrderBy(g => g.Name).ToList(), "ID", "Name", vm.GenreID);
    }

    // GET: BOOKS/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var book = await _context.Book
            .FirstOrDefaultAsync(m => m.ID == id);
        if (book == null)
        {
            return NotFound();
        }

        return View(book);
    }

    // POST: BOOKS/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        var book = await _context.Book.FindAsync(id);
        if (book != null)
        {
            _context.Book.Remove(book);
        }

        await _context.SaveChangesAsync();
        if (id is not null) await _index.RemoveBookAsync(id.Value);
        return RedirectToAction(nameof(Index));
    }

    private bool BookExists(int? id)
    {
        return _context.Book.Any(e => e.ID == id);
    }


    public record SuggestGenreRequest(string Description);

    [HttpPost]
    public IActionResult SuggestGenre([FromBody] SuggestGenreRequest req,
        [FromServices] PredictionEnginePool<BookText, GenrePrediction> pool)
    {
        if (string.IsNullOrWhiteSpace(req.Description))
            return BadRequest("Descrierea este goală.");
        var p = pool.Predict("GenreClassifier", new BookText { Description = req.Description });
        return Json(new { genre = p.Genre, confidence = p.Score.Max() });
    }
}
