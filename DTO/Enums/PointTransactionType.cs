namespace Common.Enums
{
    /// <summary>
    /// Loại biến động điểm thưởng ghi trong sổ cái CustomerPointTransactions.
    /// </summary>
    public enum PointTransactionType
    {
        /// <summary>Tích điểm từ hóa đơn mua hàng.</summary>
        Earn = 0,

        /// <summary>Dùng điểm để trừ tiền ở hóa đơn.</summary>
        Redeem = 1,

        /// <summary>Nhân viên cộng/trừ điểm thủ công.</summary>
        ManualAdjust = 2,

        /// <summary>Điều chỉnh lại điểm khi trả hàng.</summary>
        ReturnAdjust = 3,

        /// <summary>Điều chỉnh lại điểm khi hủy hóa đơn.</summary>
        CancelAdjust = 4
    }
}
