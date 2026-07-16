using Microsoft.EntityFrameworkCore;
using SuperMarketMini.Data;

namespace SuperMarketMini.Services
{
    /// <summary>
    /// Implementation of barcode validation service
    /// Handles all barcode validation logic with proper soft-delete filtering
    /// </summary>
    public class BarcodeValidator : IBarcodeValidator
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<BarcodeValidator> _logger;

        public BarcodeValidator(
            ApplicationDbContext context,
            ILogger<BarcodeValidator> logger)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <inheritdoc />
        public string? NormalizeBarcode(string? barcode)
        {
            // Handle null or whitespace-only barcodes
            if (string.IsNullOrWhiteSpace(barcode))
            {
                return null;
            }

            // Trim whitespace from both ends
            var normalized = barcode.Trim();

            // Additional normalization: remove all whitespace characters from within the barcode
            // This prevents issues with barcodes like "123 456" vs "123456"
            normalized = new string(normalized.Where(c => !char.IsWhiteSpace(c)).ToArray());

            // Return null if empty after normalization
            if (string.IsNullOrEmpty(normalized))
            {
                return null;
            }

            return normalized;
        }

        /// <inheritdoc />
        public async Task<bool> IsBarcodeExistsAsync(string barcode, int? excludeProductId = null)
        {
            if (string.IsNullOrEmpty(barcode))
            {
                throw new ArgumentException("Barcode cannot be null or empty", nameof(barcode));
            }

            // CRITICAL: Must explicitly filter for non-deleted records only
            // This prevents false positives when a product with the same barcode
            // has been soft-deleted (DeletedAt != null)
            var query = _context.Products
                .AsNoTracking() // Read-only query for performance
                .Where(p => p.DeletedAt == null) // Only active records
                .Where(p => p.Barcode != null) // Ensure Barcode is not null
                .Where(p => p.Barcode == barcode); // Exact match (not Contains)

            // For update operations: exclude the current product from check
            // This prevents "false duplicate" when product keeps its own barcode
            if (excludeProductId.HasValue)
            {
                query = query.Where(p => p.Id != excludeProductId.Value);
            }

            var exists = await query.AnyAsync();

            // Log all products with this barcode for debugging
            var allProductsWithBarcode = await _context.Products
                .AsNoTracking()
                .Where(p => p.Barcode == barcode)
                .Select(p => new { p.Id, p.Name, p.DeletedAt, p.Barcode })
                .ToListAsync();

            _logger.LogInformation(
                "[Barcode Check] Barcode '{Barcode}': Exists={Exists}, ExcludeId={ExcludeId}, " +
                "All matching products (including soft-deleted): {ProductCount} - Details: {Products}",
                barcode,
                exists,
                excludeProductId?.ToString() ?? "N/A",
                allProductsWithBarcode.Count,
                string.Join(", ", allProductsWithBarcode.Select(p => $"[Id:{p.Id}, DeletedAt:{p.DeletedAt?.ToString() ?? "null"}]")));

            return exists;
        }

        /// <inheritdoc />
        public async Task<BarcodeValidationResult> ValidateForCreateAsync(string? barcode)
        {
            try
            {
                // Step 1: Normalize the barcode
                var normalizedBarcode = NormalizeBarcode(barcode);

                // Step 2: If null/empty, it's valid (barcode is optional)
                if (normalizedBarcode == null)
                {
                    return BarcodeValidationResult.Success(null);
                }

                // Step 3: Check for duplicates (excluding soft-deleted records)
                var exists = await IsBarcodeExistsAsync(normalizedBarcode);

                if (exists)
                {
                    return BarcodeValidationResult.Failure(
                        $"Barcode '{normalizedBarcode}' already exists. Please use a different barcode.");
                }

                return BarcodeValidationResult.Success(normalizedBarcode);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating barcode '{Barcode}' for create operation", barcode);
                return BarcodeValidationResult.Failure("An error occurred while validating the barcode.");
            }
        }

        /// <inheritdoc />
        public async Task<BarcodeValidationResult> ValidateForUpdateAsync(
            string? barcode,
            int currentProductId,
            string? currentBarcode)
        {
            try
            {
                // Step 1: Normalize the new barcode
                var normalizedBarcode = NormalizeBarcode(barcode);
                var normalizedCurrentBarcode = NormalizeBarcode(currentBarcode);

                // Step 2: If null/empty, keep current barcode (no change needed)
                if (normalizedBarcode == null)
                {
                    return BarcodeValidationResult.Success(normalizedCurrentBarcode);
                }

                // Step 3: If barcode hasn't changed, it's valid
                // Use exact string comparison
                if (normalizedBarcode == normalizedCurrentBarcode)
                {
                    return BarcodeValidationResult.Success(normalizedBarcode);
                }

                // Step 4: Check for duplicates, excluding the current product
                // This prevents the product from conflicting with itself
                var exists = await IsBarcodeExistsAsync(normalizedBarcode, currentProductId);

                if (exists)
                {
                    return BarcodeValidationResult.Failure(
                        $"Barcode '{normalizedBarcode}' already exists. Please use a different barcode.");
                }

                return BarcodeValidationResult.Success(normalizedBarcode);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error validating barcode '{Barcode}' for update operation (ProductId: {ProductId})",
                    barcode,
                    currentProductId);
                return BarcodeValidationResult.Failure("An error occurred while validating the barcode.");
            }
        }
    }
}
