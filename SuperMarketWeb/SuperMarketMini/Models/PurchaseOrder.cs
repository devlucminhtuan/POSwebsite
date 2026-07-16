using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SuperMarketMini.Models
{
    public class PurchaseOrder
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int SupplierId { get; set; }

        [Required]
        public int CreatedBy { get; set; }

        [Column(TypeName = "decimal(15, 2)")]
        public decimal TotalAmount { get; set; } = 0;

        [StringLength(20)]
        public string Status { get; set; } = "DRAFT"; // DRAFT, ORDERED, RECEIVED, CANCELLED

        [StringLength(500)]
        public string? Note { get; set; }

        public DateTime? OrderedAt { get; set; }

        public DateTime? ReceivedAt { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // Navigation properties
        [ForeignKey("SupplierId")]
        public virtual Supplier Supplier { get; set; } = null!;

        [ForeignKey("CreatedBy")]
        public virtual User User { get; set; } = null!;

        public virtual ICollection<PurchaseOrderItem> PurchaseOrderItems { get; set; } = new List<PurchaseOrderItem>();
    }
}
