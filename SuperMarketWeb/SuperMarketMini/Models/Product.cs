using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SuperMarketMini.Models
{
    public class Product
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(300)]
        public string Name { get; set; } = string.Empty;

        [StringLength(100)]
        public string? Barcode { get; set; }

        [Column(TypeName = "decimal(15, 2)")]
        public decimal CostPrice { get; set; }

        [Column(TypeName = "decimal(15, 2)")]
        public decimal SellPrice { get; set; }

        [StringLength(50)]
        public string Unit { get; set; } = string.Empty;

        public int StockQuantity { get; set; } = 0;

        public int? CategoryId { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        [StringLength(50)]
        public string? SKU { get; set; }

        [Column(TypeName = "nvarchar(max)")]
        public string? Description { get; set; }

        [StringLength(500)]
        public string? ImageUrl { get; set; }

        [Column(TypeName = "decimal(5, 2)")]
        public decimal TaxRate { get; set; }

        [Column(TypeName = "decimal(10, 3)")]
        public decimal Weight { get; set; }

        public int? SupplierId { get; set; }

        public int? CreatedBy { get; set; }

        public DateTime? DeletedAt { get; set; }

        // Navigation properties
        [ForeignKey("CategoryId")]
        public virtual Category? Category { get; set; }

        [ForeignKey("SupplierId")]
        public virtual Supplier? Supplier { get; set; }

        [ForeignKey("CreatedBy")]
        public virtual User? CreatedByUser { get; set; }

        public virtual Inventory? Inventory { get; set; }

        public virtual ICollection<InvoiceItem> InvoiceItems { get; set; } = new List<InvoiceItem>();

        public virtual ICollection<PurchaseOrderItem> PurchaseOrderItems { get; set; } = new List<PurchaseOrderItem>();

        public virtual ICollection<InventoryLog> InventoryLogs { get; set; } = new List<InventoryLog>();
    }
}
