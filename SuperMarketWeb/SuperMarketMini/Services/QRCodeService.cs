using QRCoder;
using System.Text;
using System.Text.RegularExpressions;

namespace SuperMarketMini.Services
{
    public class QRCodeService : IQRCodeService
    {
        private readonly ILogger<QRCodeService> _logger;

        public QRCodeService(ILogger<QRCodeService> logger)
        {
            _logger = logger;
        }

        private static string BuildTlv(string id, string value)
        {
            return $"{id}{value.Length:D2}{value}";
        }

        private string RemoveDiacritics(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;

            var normalized = text.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();

            foreach (var c in normalized)
            {
                var category = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c);
                if (category != System.Globalization.UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(c);
                }
            }

            var result = sb.ToString().Normalize(NormalizationForm.FormC);
            return Regex.Replace(result, @"[^a-zA-Z0-9\s]", "").Trim();
        }

        private string NormalizeAccountName(string accountName)
        {
            if (string.IsNullOrEmpty(accountName)) return "USER";

            var normalized = RemoveDiacritics(accountName).ToUpperInvariant();
            normalized = Regex.Replace(normalized, @"\s+", " ");

            return string.IsNullOrEmpty(normalized) ? "USER" : normalized;
        }

        private string NormalizeAccountNumber(string accountNumber)
        {
            if (string.IsNullOrEmpty(accountNumber)) return string.Empty;
            return Regex.Replace(accountNumber, @"[^0-9]", "");
        }

        private string NormalizeDescription(string description)
        {
            if (string.IsNullOrEmpty(description)) return "THANH TOAN";

            var normalized = RemoveDiacritics(description).ToUpperInvariant();
            normalized = Regex.Replace(normalized, @"\s+", " ");

            if (normalized.Length > 100)
                normalized = normalized.Substring(0, 100);

            return string.IsNullOrEmpty(normalized) ? "THANH TOAN" : normalized;
        }

        public string GeneratePaymentQR(
            string bankBin,
            string accountNumber,
            string accountName,
            decimal amount,
            string description)
        {
            try
            {
                var payload = GenerateVietQRPayload(bankBin, accountNumber, accountName, amount, description);
                return GenerateQRCodeBase64(payload);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Loi khi tao QR code VietQR");
                throw;
            }
        }

        public string GenerateSimpleQR(string content)
        {
            try
            {
                return GenerateQRCodeBase64(content);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Loi khi tao QR code don gian");
                throw;
            }
        }

        public string GenerateSimpleTransferQR(
            string accountNumber,
            string bankName,
            string accountName,
            decimal amount,
            string description)
        {
            try
            {
                var content = new StringBuilder();
                content.AppendLine($"Ngan hang: {bankName}");
                content.AppendLine($"So TK: {accountNumber}");
                content.AppendLine($"Chu TK: {accountName}");
                content.AppendLine($"So tien: {amount:N0} VND");
                content.AppendLine($"Noi dung CK: {description}");

                return GenerateQRCodeBase64(content.ToString());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Loi khi tao QR code chuyen khoan don gian");
                throw;
            }
        }

        private string GenerateVietQRPayload(
            string bankBin,
            string accountNumber,
            string accountName,
            decimal amount,
            string description)
        {
            var normalizedAccountNumber = NormalizeAccountNumber(accountNumber);
            var normalizedAccountName = NormalizeAccountName(accountName);
            var normalizedDescription = NormalizeDescription(description);

            _logger.LogInformation(
                "VietQR Payload - AccountNumber: {AccNum}, AccountName: {AccName}, Desc: {Desc}",
                normalizedAccountNumber,
                normalizedAccountName,
                normalizedDescription);

            if (bankBin?.Length != 6 || !bankBin.All(char.IsDigit))
            {
                _logger.LogWarning("BankBin khong hop le: {BankBin}, can 6 chu so", bankBin);
                bankBin = "970418";
            }

            if (string.IsNullOrEmpty(normalizedAccountNumber))
            {
                throw new ArgumentException("So tai khoan khong duoc de trong");
            }

            var payload = new StringBuilder();
            payload.Append(BuildTlv("00", "01"));
            payload.Append(BuildTlv("01", "12"));

            var beneficiaryInfo = new StringBuilder();
            beneficiaryInfo.Append(BuildTlv("00", bankBin));
            beneficiaryInfo.Append(BuildTlv("01", normalizedAccountNumber));

            var accountInfo = new StringBuilder();
            accountInfo.Append(BuildTlv("00", "A000000727"));
            accountInfo.Append(BuildTlv("01", beneficiaryInfo.ToString()));
            accountInfo.Append(BuildTlv("02", "QRIBFTTA"));
            payload.Append(BuildTlv("38", accountInfo.ToString()));

            payload.Append(BuildTlv("52", "0000"));
            payload.Append(BuildTlv("53", "704"));

            if (amount > 0)
            {
                var amountStr = decimal.Truncate(amount).ToString("0");
                payload.Append(BuildTlv("54", amountStr));
            }

            payload.Append(BuildTlv("58", "VN"));

            var merchantName = normalizedAccountName.Length > 25
                ? normalizedAccountName.Substring(0, 25)
                : normalizedAccountName;
            payload.Append(BuildTlv("59", merchantName));
            payload.Append(BuildTlv("60", "HANOI"));

            if (!string.IsNullOrEmpty(normalizedDescription))
            {
                var billNumber = normalizedDescription.Length > 25
                    ? normalizedDescription.Substring(0, 25)
                    : normalizedDescription;

                payload.Append(BuildTlv("62", BuildTlv("08", billNumber)));
            }

            payload.Append("6304");
            payload.Append(CalculateCRC16(payload.ToString()));

            var result = payload.ToString();
            _logger.LogInformation("VietQR Payload: {Payload}", result);
            return result;
        }

        private string GenerateQRCodeBase64(string content)
        {
            using var qrGenerator = new QRCodeGenerator();
            using var qrCodeData = qrGenerator.CreateQrCode(content, QRCodeGenerator.ECCLevel.Q);
            using var qrCode = new PngByteQRCode(qrCodeData);
            var qrCodeImage = qrCode.GetGraphic(20);

            return $"data:image/png;base64,{Convert.ToBase64String(qrCodeImage)}";
        }

        private string CalculateCRC16(string data)
        {
            const ushort polynomial = 0x1021;
            ushort crc = 0xFFFF;
            var bytes = Encoding.ASCII.GetBytes(data);

            foreach (byte b in bytes)
            {
                crc ^= (ushort)(b << 8);
                for (int i = 0; i < 8; i++)
                {
                    if ((crc & 0x8000) != 0)
                        crc = (ushort)((crc << 1) ^ polynomial);
                    else
                        crc <<= 1;
                }
            }

            return crc.ToString("X4").ToUpperInvariant();
        }
    }
}