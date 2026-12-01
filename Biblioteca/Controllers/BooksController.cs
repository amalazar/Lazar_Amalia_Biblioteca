
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Biblioteca.Models;
using Biblioteca.Data;

public class BooksController : Controller
{
    private readonly LibraryContext _context;
    private readonly ILogger<BooksController> _logger;

    public BooksController(LibraryContext context, ILogger<BooksController> logger)
    {
        _context = context;
        _logger = logger;
    }

    // GET: Books?v=A / B / C / D
    public async Task<IActionResult> Index(string v = "D")
    {
        var sw = Stopwatch.StartNew();
        List<BookRow> rows;

        if (v == "A") // fără Include
        {
            var books = await _context.Book.ToListAsync();
            rows = books.Select(b => new BookRow(b.Title,
                b.Author?.LastName ?? "(gol)", b.Orders.Count)).ToList();
        }
        else if (v == "B") // eager loading
        {
            var books = await _context.Book
                .Include(b => b.Author).Include(b => b.Orders)
                .ToListAsync();
            rows = books.Select(b => new BookRow(b.Title,
                b.Author?.LastName ?? "(gol)", b.Orders.Count)).ToList();
        }
        else if (v == "C") // încărcare explicită în buclă
        {
            var books = await _context.Book.ToListAsync();
            foreach (var b in books)
            {
                var e = _context.Entry(b);
                await e.Reference(x => x.Author).LoadAsync();
                await e.Collection(x => x.Orders).LoadAsync();
            }
            rows = books.Select(b => new BookRow(b.Title,
                b.Author?.LastName ?? "(gol)", b.Orders.Count)).ToList();
        }
        else // D: proiecție
        {
            rows = await _context.Book
                .Select(b => new BookRow(b.Title,
                    b.Author!.FirstName + " " + b.Author.LastName,
                    b.Orders.Count))
                .ToListAsync();
        }

        _logger.LogInformation("Index {V}: {Ms} ms", v, sw.ElapsedMilliseconds);
        return View(rows);
    }

    // GET: BOOKS/Details/5
    public async Task<IActionResult> Details(int? id)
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
            return RedirectToAction(nameof(Index));
        }
        return View(book);
    }

    // GET: BOOKS/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var book = await _context.Book.FindAsync(id);
        if (book == null)
        {
            return NotFound();
        }
        return View(book);
    }

    // POST: BOOKS/Edit/5
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int? id, [Bind("ID,Title,Year,Price,Description,AuthorID,Author,GenreID,Genre,Orders,Publishers")] Book book)
    {
        if (id != book.ID)
        {
            return NotFound();
        }

        if (ModelState.IsValid)
        {
            try
            {
                _context.Update(book);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!BookExists(book.ID))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }
            return RedirectToAction(nameof(Index));
        }
        return View(book);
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
        return RedirectToAction(nameof(Index));
    }

    private bool BookExists(int? id)
    {
        return _context.Book.Any(e => e.ID == id);
    }
}
