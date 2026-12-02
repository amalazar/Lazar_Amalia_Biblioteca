using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Biblioteca.Models;
using Biblioteca.Data;

public class OrdersController : Controller
{
    private readonly LibraryContext _context;
    public OrdersController(LibraryContext context) { _context = context; }

    // GET: Orders?customerId=3
    public async Task<IActionResult> Index(int? customerId)
    {
        ViewData["CustomerFilter"] = new SelectList(
            _context.Customer.OrderBy(c => c.Name).ToList(), "CustomerID", "Name", customerId);

        var orders = _context.Order.Include(o => o.Customer).Include(o => o.Book).AsQueryable();
        if (customerId != null)
            orders = orders.Where(o => o.CustomerID == customerId);

        return View(await orders.OrderByDescending(o => o.OrderDate).AsNoTracking().ToListAsync());
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var order = await _context.Order.Include(o => o.Customer).Include(o => o.Book)
            .FirstOrDefaultAsync(m => m.OrderID == id);
        if (order == null) return NotFound();
        return View(order);
    }

    public IActionResult Create()
    {
        PopulateLists();
        return View(new Order { OrderDate = DateTime.Today });
    }

    // protecție la overposting: [Bind]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("CustomerID,BookID,OrderDate")] Order order)
    {
        ModelState.Remove("Customer");
        ModelState.Remove("Book");
        if (ModelState.IsValid)
        {
            _context.Add(order);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        PopulateLists(order.CustomerID, order.BookID);
        return View(order);
    }

    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var order = await _context.Order.FindAsync(id);
        if (order == null) return NotFound();
        PopulateLists(order.CustomerID, order.BookID);
        return View(order);
    }

    // protecție la overposting: [Bind]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("OrderID,CustomerID,BookID,OrderDate")] Order order)
    {
        if (id != order.OrderID) return NotFound();
        ModelState.Remove("Customer");
        ModelState.Remove("Book");
        if (ModelState.IsValid)
        {
            _context.Update(order);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        PopulateLists(order.CustomerID, order.BookID);
        return View(order);
    }

    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var order = await _context.Order.Include(o => o.Customer).Include(o => o.Book)
            .FirstOrDefaultAsync(m => m.OrderID == id);
        if (order == null) return NotFound();
        return View(order);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var order = await _context.Order.FindAsync(id);
        if (order != null) _context.Order.Remove(order);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private void PopulateLists(int? customerId = null, int? bookId = null)
    {
        ViewData["CustomerID"] = new SelectList(
            _context.Customer.OrderBy(c => c.Name).ToList(), "CustomerID", "Name", customerId);
        ViewData["BookID"] = new SelectList(
            _context.Book.OrderBy(b => b.Title).ToList(), "ID", "Title", bookId);
    }
}
