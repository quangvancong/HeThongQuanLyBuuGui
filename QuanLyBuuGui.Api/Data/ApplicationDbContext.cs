

using Microsoft.EntityFrameworkCore;

namespace QuanLyBuuGui.Api.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }
}
