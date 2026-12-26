using BLL.Exceptions;
using BLL.Helpers;
using Common.Enums;
using DAL.Entities;
using DAL.Repositories.Interfaces;

namespace BLL.Services.Implementations
{
    /// <summary>
    /// Ghi sổ cái điểm thưởng. Mọi hàm ở đây chỉ cập nhật tracked entities,
    /// KHÔNG gọi SaveChanges — việc commit do service gọi trong cùng transaction
    /// với hóa đơn / yêu cầu trả hàng.
    /// </summary>
    internal static class PointLedger
    {
        public const string InvoiceRef = "Invoice";
        public const string ReturnRef = "ReturnRequest";

        public readonly record struct SalePointResult(int Earned, int Redeemed, int BalanceAfter);

        /// <summary>
        /// Tích điểm + trừ điểm dùng cho hóa đơn vừa tạo.
        /// Chống ghi trùng qua unique index (ReferenceType, ReferenceId, Type).
        /// </summary>
        public static async Task<SalePointResult> ApplySaleAsync(
            IUnitOfWork uow,
            Invoice invoice,
            int pointsToUse,
            decimal pointsDiscountAmount,
            int userId)
        {
            var empty = new SalePointResult(0, 0, 0);
            if (!invoice.CustomerId.HasValue || invoice.CustomerId.Value <= 0 ||
                invoice.CustomerId.Value == LoyaltyRules.WalkInCustomerId)
                return empty;

            if (pointsToUse < 0)
                throw new BusinessException("Số điểm dùng không được âm.");

            var ledgerRepo = uow.CustomerPointTransactions;
            var existing = (await ledgerRepo.FindAsync(x =>
                x.ReferenceType == InvoiceRef && x.ReferenceId == invoice.Id)).ToList();

            // Đã xử lý điểm cho hóa đơn này rồi (trường hợp bấm lại nút thanh toán).
            if (existing.Count > 0)
            {
                return new SalePointResult(
                    invoice.PointsEarned, invoice.PointsRedeemed,
                    existing.Max(x => x.BalanceAfter));
            }

            int customerId = invoice.CustomerId!.Value;
            var customer = await uow.Customers.GetByIdAsync(customerId);
            if (customer == null || !LoyaltyRules.IsLoyaltyCustomer(customerId, customer.Phone))
                return empty;

            decimal goodsAfterDiscount = invoice.SubTotal - invoice.DiscountAmount;
            decimal expectedDiscount = LoyaltyRules.RedeemAmount(pointsToUse);

            if (pointsDiscountAmount != expectedDiscount)
                throw new BusinessException("Số tiền giảm từ điểm không khớp với số điểm đã dùng.");
            if (goodsAfterDiscount <= 0)
            {
                pointsToUse = 0;
                pointsDiscountAmount = 0;
            }
            else if (pointsDiscountAmount > goodsAfterDiscount)
            {
                throw new BusinessException("Số điểm dùng vượt quá tiền hàng của đơn này.");
            }

            if (pointsToUse > customer.RewardPoints)
                throw new BusinessException(
                    $"Khách chỉ còn {customer.RewardPoints:N0} điểm, không đủ để dùng {pointsToUse:N0} điểm.");

            int earned = LoyaltyRules.EarnPoints(goodsAfterDiscount);
            int balanceAfter = customer.RewardPoints + earned - pointsToUse;

            customer.RewardPoints = balanceAfter;
            customer.UpdatedAt = DateTime.UtcNow;
            uow.Customers.Update(customer);

            invoice.PointsEarned = earned;
            invoice.PointsRedeemed = pointsToUse;
            invoice.PointsDiscountAmount = pointsDiscountAmount;

            if (earned > 0)
            {
                await ledgerRepo.AddAsync(new CustomerPointTransaction
                {
                    CustomerId = customerId,
                    InvoiceId = invoice.Id,
                    Type = PointTransactionType.Earn,
                    PointsDelta = earned,
                    BalanceAfter = balanceAfter,
                    ReferenceType = InvoiceRef,
                    ReferenceId = invoice.Id,
                    Note = $"Tích điểm từ hóa đơn {invoice.InvoiceNo}",
                    CreatedByUserId = userId,
                    CreatedAt = DateTime.Now
                });
            }

            if (pointsToUse > 0)
            {
                await ledgerRepo.AddAsync(new CustomerPointTransaction
                {
                    CustomerId = customerId,
                    InvoiceId = invoice.Id,
                    Type = PointTransactionType.Redeem,
                    PointsDelta = -pointsToUse,
                    BalanceAfter = balanceAfter,
                    ReferenceType = InvoiceRef,
                    ReferenceId = invoice.Id,
                    Note = $"Dùng {pointsToUse:N0} điểm trừ {pointsDiscountAmount:N0}đ cho hóa đơn {invoice.InvoiceNo}",
                    CreatedByUserId = userId,
                    CreatedAt = DateTime.Now
                });
            }

            return new SalePointResult(earned, pointsToUse, balanceAfter);
        }

        /// <summary>Cộng/trừ điểm thủ công. Không gắn ReferenceType để không bị khóa unique.</summary>
        public static async Task<int> ApplyManualAdjustAsync(
            IUnitOfWork uow, int customerId, int delta, string reason, int userId)
        {
            var customer = await uow.Customers.GetByIdAsync(customerId)
                ?? throw new BusinessException($"Không tìm thấy khách hàng ID {customerId}.");

            if (customer.Phone == LoyaltyRules.WalkInPhone)
                throw new BusinessException("Không thể điều chỉnh điểm cho Khách lẻ vãng lai.");

            int newBalance = customer.RewardPoints + delta;
            if (newBalance < 0)
                throw new BusinessException(
                    $"Khách chỉ còn {customer.RewardPoints:N0} điểm, không đủ để trừ {Math.Abs(delta):N0} điểm.");

            customer.RewardPoints = newBalance;
            customer.UpdatedAt = DateTime.UtcNow;
            uow.Customers.Update(customer);

            await uow.CustomerPointTransactions.AddAsync(new CustomerPointTransaction
            {
                CustomerId = customerId,
                Type = PointTransactionType.ManualAdjust,
                PointsDelta = delta,
                BalanceAfter = newBalance,
                Note = string.IsNullOrWhiteSpace(reason)
                    ? (delta > 0 ? "Cộng điểm thưởng" : "Trừ điểm thưởng")
                    : reason.Trim(),
                CreatedByUserId = userId,
                CreatedAt = DateTime.Now
            });

            return newBalance;
        }

        /// <summary>Điều chỉnh điểm khi trả hàng. delta &lt; 0 = thu hồi điểm tích, &gt; 0 = hoàn điểm đã dùng.</summary>
        public static async Task ApplyReturnAdjustAsync(
            IUnitOfWork uow, Invoice invoice, int requestId, int delta, string note, int userId)
        {
            if (delta == 0 || !invoice.CustomerId.HasValue) return;

            var repo = uow.CustomerPointTransactions;
            var exists = (await repo.FindAsync(x =>
                x.ReferenceType == ReturnRef && x.ReferenceId == requestId &&
                x.Type == PointTransactionType.ReturnAdjust)).Any();
            if (exists) return;

            var customer = await uow.Customers.GetByIdAsync(invoice.CustomerId.Value);
            if (customer == null || customer.Phone == LoyaltyRules.WalkInPhone) return;

            // Không để số dư âm khi thu hồi điểm khách đã tiêu mất.
            int applied = delta < 0 ? Math.Max(delta, -customer.RewardPoints) : delta;
            if (applied == 0) return;

            customer.RewardPoints += applied;
            customer.UpdatedAt = DateTime.UtcNow;
            uow.Customers.Update(customer);

            await repo.AddAsync(new CustomerPointTransaction
            {
                CustomerId = customer.Id,
                InvoiceId = invoice.Id,
                Type = PointTransactionType.ReturnAdjust,
                PointsDelta = applied,
                BalanceAfter = customer.RewardPoints,
                ReferenceType = ReturnRef,
                ReferenceId = requestId,
                Note = note,
                CreatedByUserId = userId,
                CreatedAt = DateTime.Now
            });
        }

        /// <summary>Hoàn toàn bộ điểm của hóa đơn khi hủy hóa đơn.</summary>
        public static async Task ApplyCancelAdjustAsync(IUnitOfWork uow, Invoice invoice, int userId)
        {
            if (!invoice.CustomerId.HasValue || invoice.CustomerId.Value <= 0 ||
                invoice.CustomerId.Value == LoyaltyRules.WalkInCustomerId) return;
            int delta = invoice.PointsRedeemed - invoice.PointsEarned;
            if (delta == 0) return;

            var repo = uow.CustomerPointTransactions;
            var exists = (await repo.FindAsync(x =>
                x.ReferenceType == InvoiceRef && x.ReferenceId == invoice.Id &&
                x.Type == PointTransactionType.CancelAdjust)).Any();
            if (exists) return;

            var customer = await uow.Customers.GetByIdAsync(invoice.CustomerId!.Value);
            if (customer == null || !LoyaltyRules.IsLoyaltyCustomer(customer.Id, customer.Phone)) return;

            int applied = delta < 0 ? Math.Max(delta, -customer.RewardPoints) : delta;
            customer.RewardPoints += applied;
            customer.UpdatedAt = DateTime.UtcNow;
            uow.Customers.Update(customer);

            await repo.AddAsync(new CustomerPointTransaction
            {
                CustomerId = customer.Id,
                InvoiceId = invoice.Id,
                Type = PointTransactionType.CancelAdjust,
                PointsDelta = applied,
                BalanceAfter = customer.RewardPoints,
                ReferenceType = InvoiceRef,
                ReferenceId = invoice.Id,
                Note = $"Điều chỉnh điểm khi hủy hóa đơn {invoice.InvoiceNo}",
                CreatedByUserId = userId,
                CreatedAt = DateTime.Now
            });
        }
    }
}
