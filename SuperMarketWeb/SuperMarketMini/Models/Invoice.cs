using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SuperMarketMini.Models
{
    public class Invoice
    {
        [Key]
        public int Id { get; set; }

        [DatabaseGenerated(DatabaseGeneratedOption.Computed)]
        public string InvoiceNo { get; set; } = string.Empty; // INV00001

        public int? CustomerId { get; set; }

        [Required]
        public int CashierId { get; set; }

        [Required]
        public int ShiftId { get; set; }

        [Column(TypeName = "decimal(15, 2)")]
        public decimal Subtotal { get; set; } = 0;

        [Column(TypeName = "decimal(15, 2)")]
        public decimal DiscountAmount { get; set; } = 0;

        [Column(TypeName = "decimal(15, 2)")]
        public decimal TotalAmount { get; set; } = 0;

        [Column(TypeName = "decimal(15, 2)")]
        public decimal PaidAmount { get; set; } = 0;

        [Column(TypeName = "decimal(15, 2)")]
        public decimal ChangeAmount { get; set; } = 0;

        [StringLength(20)]
        public string PaymentMethod { get; set; } = "CASH"; // CASH, CARD, TRANSFER

        [StringLength(20)]
        public string Status { get; set; } = "PAID"; // PAID, CANCELLED, REFUNDED

        [StringLength(300)]
        public string? Note { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // Navigation properties
        [ForeignKey("CustomerId")]
        public virtual Customer? Customer { get; set; }

        [ForeignKey("CashierId")]
        public virtual User Cashier { get; set; } = null!;

        [ForeignKey("ShiftId")]
        public virtual Shift Shift { get; set; } = null!;

        public virtual ICollection<InvoiceItem> InvoiceItems { get; set; } = new List<InvoiceItem>();
    }
}
