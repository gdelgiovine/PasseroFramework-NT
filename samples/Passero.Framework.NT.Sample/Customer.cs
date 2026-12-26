using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Passero.Framework.NT.Sample;

[Table("PASSERO_CUSTOMERS")]
public sealed class Customer
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None), Column("ID")]
    public int Id { get; set; }
    [Required, MaxLength(120), Column("DISPLAY_NAME")]
    public string Name { get; set; } = "";
    [MaxLength(100), Column("CITY")]
    public string? City { get; set; }
}
