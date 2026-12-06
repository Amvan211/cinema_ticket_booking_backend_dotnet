using System;
using System.Collections.Generic;

namespace CinemaBooking.Api.Entities;

public partial class UserVoucher
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public int VoucherId { get; set; }

    public bool? IsUsed { get; set; }

    public DateTime? AssignedAt { get; set; }

    public DateTime? UsedAt { get; set; }

    public virtual User User { get; set; } = null!;

    public virtual Voucher Voucher { get; set; } = null!;
}
