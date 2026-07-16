using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SuperMarketMini.Models
{
    public class Shift
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int CashierId { get; set; }

        [Column(TypeName = "decimal(15, 2)")]
        public decimal OpeningCash { get; set; } = 0;

        [Column(TypeName = "decimal(15, 2)")]
        public decimal? ClosingCash { get; set; }

        [Column(TypeName = "decimal(15, 2)")]
        public decimal TotalSales { get; set; } = 0;

        public int TotalInvoices { get; set; } = 0;

        [StringLength(10)]
        public string Status { get; set; } = "OPEN"; // OPEN, CLOSED

        [StringLength(500)]
        public string? Note { get; set; }

        public DateTime StartedAt { get; set; } = DateTime.Now;

        public DateTime? EndedAt { get; set; }

        // Navigation properties
        [ForeignKey("CashierId")]
        public virtual User Cashier { get; set; } = null!;

        public virtual ICollection<Invoice> Invoices { get; set; } = new List<Invoice>();
    }
}
