using System.ComponentModel.DataAnnotations;

namespace invoiceReminder.Models
{
    public class Invoice
    {
        public int Id { get; set; }

        // Invoice Identification
        [Required]
        public string InvoiceNumber { get; set; } = string.Empty;

        public int PageNumber { get; set; }

        // Client Information
        [Required]
        public string ClientName { get; set; } = string.Empty;

        public string Company { get; set; } = string.Empty;

        public string VAT { get; set; } = string.Empty;

        public string Address { get; set; } = string.Empty;

        public string PostalCode { get; set; } = string.Empty;

        // Contact & Payment
        public string? ClientEmail { get; set; } // Changed to nullable

        [Required]
        public DateTime IssueDate { get; set; }

        [Required]
        public DateTime DueDate { get; set; }

        public decimal Total { get; set; }

        // System Fields - UPDATED
        public invoiceStatus Status { get; set; } = invoiceStatus.Unpaid; // New status field
        public string? ProblemDescription { get; set; } // New problem field

        public string? PdfAttachmentPath { get; set; }
        public DateTime? LastReminderSent { get; set; }
        public int ReminderCount { get; set; } = 0;

        // Helper method (optional)
        public bool IsValidForReminders => Status == invoiceStatus.Unpaid &&
                                         !string.IsNullOrEmpty(ClientEmail);
    }
}