using Microsoft.EntityFrameworkCore;

namespace RSipe.DAL;

public sealed class RSipeDbContext(DbContextOptions<RSipeDbContext> options) : DbContext(options);
