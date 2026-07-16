using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SuperMarketMini.Models
{
    public class InventoryLog
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int ProductId { get; set; }

        public int? UserId { get; set; }

        [Required]
        [StringLength(20)]
        public string ChangeType { get; set; } = string.Empty; // IN, OUT, ADJUST

        public int QuantityBefore { get; set; }

        public int QuantityChange { get; set; }

        public int QuantityAfter { get; set; }

        public int? ReferenceId { get; set; } // InvoiceId or PurchaseOrderId

        [StringLength(300)]
        public string? Note { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // Navigation properties
        [ForeignKey("ProductId")]
        public virtual Product Product { get; set; } = null!;

        [ForeignKey("UserId")]
        public virtual User? User { get; set; }
    }
}
