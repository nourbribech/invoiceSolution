using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace invoiceReminder.Models
{
    public enum invoiceStatus
    {
        Unpaid,        // Ready for reminders (has an email)
        Paid,          // Final state, no action needed
        MissingInfo    // Cannot process, needs manual review
    }
}
