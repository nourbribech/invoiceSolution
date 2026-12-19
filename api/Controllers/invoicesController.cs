using invoiceReminder.API.Data;
using invoiceReminder.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text;

namespace invoiceReminder.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class InvoicesController : ControllerBase
    {
        private readonly AppDbContext _context;

        public InvoicesController(AppDbContext context)
        {
            _context = context;
        }

        // GET: api/invoices
        [HttpGet]
        public async Task<IActionResult> Get()
        {
            try
            {
                var invoices = await _context.Invoices
                    .OrderByDescending(i => i.Id)
                    .ToListAsync();

                return Ok(new
                {
                    message = "API is working!",
                    status = "Success",
                    totalInvoices = invoices.Count,
                    invoices = invoices
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving invoices", error = ex.Message });
            }
        }

        // GET: api/invoices/5
        [HttpGet("{id}")]
        public async Task<IActionResult> Get(int id)
        {
            try
            {
                var invoice = await _context.Invoices.FindAsync(id);

                if (invoice == null)
                {
                    return NotFound(new { message = $"Invoice with ID {id} not found" });
                }

                return Ok(invoice);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving invoice", error = ex.Message });
            }
        }
        // GET: api/invoices/unpaid
        [HttpGet("unpaid")]
        public async Task<ActionResult<IEnumerable<Invoice>>> GetUnpaidInvoices()
        {
            var invoices = await _context.Invoices
                .Where(i => i.Status == invoiceStatus.Unpaid) // All unpaid invoices, regardless of email status
                .OrderByDescending(i => i.DueDate)
                .ToListAsync();

            return Ok(invoices);
        }
        // GET: api/invoices/unpaid-all
        [HttpGet("unpaid-all")]
        public async Task<ActionResult<IEnumerable<Invoice>>> GetAllUnpaidInvoices()
        {
            var invoices = await _context.Invoices
                .Where(i => i.Status == invoiceStatus.Unpaid || i.Status == invoiceStatus.MissingInfo)
                .OrderByDescending(i => i.DueDate)
                .ToListAsync();

            return Ok(invoices);
        }

        // GET: api/invoices/by-number/{invoiceNumber}
        [HttpGet("by-number/{invoiceNumber}")]
        public async Task<IActionResult> GetByInvoiceNumber(string invoiceNumber)
        {
            try
            {
                var invoices = await _context.Invoices
                    .Where(i => i.InvoiceNumber == invoiceNumber)
                    .ToListAsync();

                if (!invoices.Any())
                {
                    return NotFound(new { message = $"No invoices found with number {invoiceNumber}" });
                }

                return Ok(invoices);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving invoices", error = ex.Message });
            }
        }

        // GET: api/invoices/pending-reminders (for n8n)
        [HttpGet("pending-reminders")]
        public async Task<IActionResult> GetPendingReminders()
        {
            try
            {
                var overdueInvoices = await _context.Invoices
                 .Where(i => i.DueDate < DateTime.Now)  // Filter first
                 .OrderBy(i => i.DueDate)               // Then order the results
                 .ToListAsync();

                return Ok(overdueInvoices);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving pending reminders", error = ex.Message });
            }
        }
        // GET: api/invoices/requires-manual-review
        [HttpGet("requires-manual-review")]
        public async Task<ActionResult<IEnumerable<Invoice>>> GetInvoicesRequiringManualReview()
        {
            var invoices = await _context.Invoices
                .Where(i => i.Status != invoiceStatus.Paid &&
                           (string.IsNullOrEmpty(i.ClientEmail) || i.ClientEmail == "NULL"))
                .OrderByDescending(i => i.DueDate)
                .ToListAsync();

            return Ok(invoices);
        }
        // PATCH: api/invoices/{id}/mark-paid
        [HttpPatch("{id}/mark-paid")]
        public async Task<IActionResult> MarkInvoiceAsPaid(int id)
        {
            var invoice = await _context.Invoices.FindAsync(id);
            if (invoice == null)
            {
                return NotFound();
            }

            invoice.Status = invoiceStatus.Paid;
            await _context.SaveChangesAsync();

            return NoContent();
        }
        public class UpdateEmailDto
        {
            public string ClientEmail { get; set; } = string.Empty;
        }

        [HttpPatch("{id}/update-email")]
        public async Task<IActionResult> UpdateEmail(int id, [FromBody] UpdateEmailDto dto)
        {
            var invoice = await _context.Invoices.FindAsync(id);
            if (invoice == null)
                return NotFound();

            invoice.ClientEmail = dto.ClientEmail;

            // if previously MissingInfo, bump to Unpaid now that email exists
            if (!string.IsNullOrWhiteSpace(invoice.ClientEmail) && invoice.Status == invoiceStatus.MissingInfo)
            {
                invoice.Status = invoiceStatus.Unpaid;
            }

            await _context.SaveChangesAsync();

            return Ok(invoice);
        }

        // POST: api/invoices
        [HttpPost]
        public async Task<IActionResult> Post([FromBody] InvoiceDto invoiceDto)
        {
            Console.WriteLine($"[DEBUG] Received IssueDate: '{invoiceDto.IssueDate}' (Length: {invoiceDto.IssueDate?.Length ?? 0})");
            Console.WriteLine($"[DEBUG] Received DueDate: '{invoiceDto.DueDate}' (Length: {invoiceDto.DueDate?.Length ?? 0})");

            // Print byte representation to catch hidden characters
            if (!string.IsNullOrEmpty(invoiceDto.IssueDate))
            {
                Console.WriteLine($"[DEBUG] IssueDate bytes: {string.Join(",", Encoding.UTF8.GetBytes(invoiceDto.IssueDate))}");
            }
            if (!string.IsNullOrEmpty(invoiceDto.DueDate))
            {
                Console.WriteLine($"[DEBUG] DueDate bytes: {string.Join(",", Encoding.UTF8.GetBytes(invoiceDto.DueDate))}");
            }

            try
            {
                // Check if invoice number already exists
                var existingInvoice = await _context.Invoices
                    .FirstOrDefaultAsync(i => i.InvoiceNumber == invoiceDto.InvoiceNumber &&
                                             i.PageNumber == invoiceDto.PageNumber);

                if (existingInvoice != null)
                {
                    return Conflict(new
                    {
                        message = $"Invoice {invoiceDto.InvoiceNumber} (Page {invoiceDto.PageNumber}) already exists",
                        existingInvoiceId = existingInvoice.Id
                    });
                }

                // Parse dates and log the results
                var issueDate = ParseDate(invoiceDto.IssueDate, "IssueDate");
                var dueDate = ParseDate(invoiceDto.DueDate, "DueDate");

                // Map DTO to Entity
                var invoice = new Invoice
                {
                    InvoiceNumber = invoiceDto.InvoiceNumber ?? string.Empty,
                    PageNumber = invoiceDto.PageNumber,
                    ClientName = invoiceDto.ClientName ?? string.Empty,
                    Company = invoiceDto.Company ?? string.Empty,
                    VAT = invoiceDto.VAT ?? string.Empty,
                    Address = invoiceDto.Address ?? string.Empty,
                    PostalCode = invoiceDto.PostalCode ?? string.Empty,
                    ClientEmail = string.IsNullOrWhiteSpace(invoiceDto.ClientEmail) ? null : invoiceDto.ClientEmail,
                    IssueDate = issueDate,
                    DueDate = dueDate,
                    Total = invoiceDto.Total,
                    Status = ParseStatus(invoiceDto.Status),
                    ProblemDescription = string.IsNullOrWhiteSpace(invoiceDto.ProblemDescription) ? null : invoiceDto.ProblemDescription,
                    ReminderCount = 0,
                    LastReminderSent = null
                };

                // Add to database
                _context.Invoices.Add(invoice);
                await _context.SaveChangesAsync();

                var response = new
                {
                    success = true,
                    message = "Invoice saved successfully to database",
                    invoiceId = invoice.Id,
                    invoiceNumber = invoice.InvoiceNumber,
                    clientName = invoice.ClientName,
                    status = invoice.Status.ToString(),
                    isValidForReminders = invoice.IsValidForReminders
                };

                return CreatedAtAction(nameof(Get), new { id = invoice.Id }, response);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    message = "Error saving invoice to database",
                    error = ex.Message,
                    innerError = ex.InnerException?.Message
                });
            }
        }

        // Updated ParseDate method with logging
        private DateTime ParseDate(string dateString, string fieldName)
        {
            if (string.IsNullOrWhiteSpace(dateString))
            {
                return DateTime.MinValue;
            }

            // Try the main expected format first (DD/MM/YYYY)
            if (DateTime.TryParseExact(dateString, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime result))
            {
                return result;
            }

            // Fallback to regular parsing
            if (DateTime.TryParse(dateString, out DateTime fallbackDate))
            {

                return fallbackDate;
            }

        
            return DateTime.MinValue;
        }
        // PUT: api/invoices/5/mark-paid
        [HttpPut("{id}/mark-paid")]
        public async Task<IActionResult> MarkAsPaid(int id)
        {
            try
            {
                var invoice = await _context.Invoices.FindAsync(id);

                if (invoice == null)
                {
                    return NotFound(new { message = $"Invoice with ID {id} not found" });
                }

                invoice.Status = invoiceStatus.Paid;
                await _context.SaveChangesAsync();

                return Ok(new
                {
                    message = $"Invoice {invoice.InvoiceNumber} marked as paid",
                    invoiceId = invoice.Id,
                    status = invoice.Status.ToString()
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error updating invoice", error = ex.Message });
            }
        }

        // DELETE: api/invoices/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var invoice = await _context.Invoices.FindAsync(id);

                if (invoice == null)
                {
                    return NotFound(new { message = $"Invoice with ID {id} not found" });
                }

                _context.Invoices.Remove(invoice);
                await _context.SaveChangesAsync();

                return Ok(new
                {
                    message = $"Invoice {invoice.InvoiceNumber} (ID: {id}) deleted successfully",
                    deletedInvoice = new
                    {
                        id = invoice.Id,
                        invoiceNumber = invoice.InvoiceNumber,
                        clientName = invoice.ClientName
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error deleting invoice", error = ex.Message });
            }
        }

        // DELETE: api/invoices/by-number/BA00001
        [HttpDelete("by-number/{invoiceNumber}")]
        public async Task<IActionResult> DeleteByInvoiceNumber(string invoiceNumber)
        {
            try
            {
                var invoices = await _context.Invoices
                    .Where(i => i.InvoiceNumber == invoiceNumber)
                    .ToListAsync();

                if (!invoices.Any())
                {
                    return NotFound(new { message = $"No invoices found with number {invoiceNumber}" });
                }

                _context.Invoices.RemoveRange(invoices);
                await _context.SaveChangesAsync();

                return Ok(new
                {
                    message = $"Deleted {invoices.Count} invoice(s) with number {invoiceNumber}",
                    deletedCount = invoices.Count,
                    deletedInvoices = invoices.Select(i => new
                    {
                        id = i.Id,
                        invoiceNumber = i.InvoiceNumber,
                        pageNumber = i.PageNumber,
                        clientName = i.ClientName
                    }).ToList()
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error deleting invoices", error = ex.Message });
            }
        }

        // DELETE: api/invoices/clear-all
        [HttpDelete("clear-all")]
        public async Task<IActionResult> ClearAll()
        {
            try
            {
                var totalCount = await _context.Invoices.CountAsync();

                if (totalCount == 0)
                {
                    return Ok(new { message = "Database is already empty", deletedCount = 0 });
                }

                // Get summary before deletion
                var summary = await _context.Invoices
                    .GroupBy(i => i.Status)
                    .Select(g => new { Status = g.Key.ToString(), Count = g.Count() })
                    .ToListAsync();

                _context.Invoices.RemoveRange(_context.Invoices);
                await _context.SaveChangesAsync();

                return Ok(new
                {
                    message = $"Successfully deleted all {totalCount} invoices from database",
                    deletedCount = totalCount,
                    previousSummary = summary
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error clearing all invoices", error = ex.Message });
            }
        }

        // DELETE: api/invoices/by-status/Paid
        [HttpDelete("by-status/{status}")]
        public async Task<IActionResult> DeleteByStatus(string status)
        {
            try
            {
                var parsedStatus = ParseStatus(status);
                var invoices = await _context.Invoices
                    .Where(i => i.Status == parsedStatus)
                    .ToListAsync();

                if (!invoices.Any())
                {
                    return NotFound(new { message = $"No invoices found with status '{status}'" });
                }

                _context.Invoices.RemoveRange(invoices);
                await _context.SaveChangesAsync();

                return Ok(new
                {
                    message = $"Deleted {invoices.Count} invoice(s) with status '{status}'",
                    deletedCount = invoices.Count,
                    status = parsedStatus.ToString()
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error deleting invoices by status", error = ex.Message });
            }
        }

        // Helper Methods
        

        private invoiceStatus ParseStatus(string statusString)
        {
            if (string.IsNullOrWhiteSpace(statusString))
            {
                return invoiceStatus.Unpaid;
            }

            return statusString.ToLower() switch
            {
                "paid" => invoiceStatus.Paid,
                "unpaid" => invoiceStatus.Unpaid,
                "missinginfo" => invoiceStatus.MissingInfo,
                _ => invoiceStatus.Unpaid
            };
        }
    }

    // Keep your existing DTO
    public class InvoiceDto
    {
        public string InvoiceNumber { get; set; } = string.Empty;
        public int PageNumber { get; set; }
        public string ClientName { get; set; } = string.Empty;
        public string Company { get; set; } = string.Empty;
        public string VAT { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string PostalCode { get; set; } = string.Empty;
        public string ClientEmail { get; set; } = string.Empty;
        public string IssueDate { get; set; } = string.Empty;  // ← Changed to string
        public string DueDate { get; set; } = string.Empty;    // ← Changed to string
        public decimal Total { get; set; }
        public string Status { get; set; } = string.Empty;
        public string ProblemDescription { get; set; } = string.Empty;
    }
}