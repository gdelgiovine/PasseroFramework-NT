using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Passero.Framework.NT.PasseroDemo;

[Table("publishers")]
public sealed class Publisher
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None), Required, StringLength(4)] public string pub_id { get; set; } = "";
    [StringLength(40)] public string? pub_name { get; set; }
    [StringLength(20)] public string? city { get; set; }
    [StringLength(2)] public string? state { get; set; }
    [StringLength(30)] public string? country { get; set; }
    [StringLength(50)] public string? phone { get; set; }
    [StringLength(50)] public string? email { get; set; }
    [NotMapped] public string pub_fullinfo => $"{pub_id} {pub_name}".Trim();
}

[Table("authors")]
public sealed class Author
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None), Required, StringLength(11)] public string au_id { get; set; } = "";
    [Required, StringLength(40)] public string au_lname { get; set; } = "";
    [Required, StringLength(20)] public string au_fname { get; set; } = "";
    [Required, StringLength(12)] public string phone { get; set; } = "";
    [StringLength(40)] public string? address { get; set; }
    [StringLength(20)] public string? city { get; set; }
    [StringLength(2)] public string? state { get; set; }
    [StringLength(5)] public string? zip { get; set; }
    public bool contract { get; set; }
    [StringLength(50)] public string? email { get; set; }
    [NotMapped] public string au_fullname => $"{au_fname.Trim()} {au_lname.Trim()}".Trim();
}

[Table("titles")]
public sealed class Title
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None), Required, StringLength(10)] public string title_id { get; set; } = "";
    [Required, StringLength(80)] public string title { get; set; } = "";
    [Required, StringLength(12)] public string type { get; set; } = "";
    [StringLength(4)] public string? pub_id { get; set; }
    public decimal? price { get; set; }
    public decimal? advance { get; set; }
    public int? royalty { get; set; }
    public int? ytd_sales { get; set; }
    [StringLength(200)] public string? notes { get; set; }
    public DateTime pubdate { get; set; }
}

[Table("titleauthor"), PrimaryKey(nameof(au_id), nameof(title_id))]
public sealed class Titleauthor
{
    [DatabaseGenerated(DatabaseGeneratedOption.None), Required, StringLength(11)] public string au_id { get; set; } = "";
    [DatabaseGenerated(DatabaseGeneratedOption.None), Required, StringLength(10)] public string title_id { get; set; } = "";
    public byte? au_ord { get; set; }
    public int? royaltyper { get; set; }
}

[Table("roysched"), PrimaryKey(nameof(title_id), nameof(lorange), nameof(hirange))]
public sealed class Roysched
{
    [DatabaseGenerated(DatabaseGeneratedOption.None), Required, StringLength(10)] public string title_id { get; set; } = "";
    [DatabaseGenerated(DatabaseGeneratedOption.None)] public int lorange { get; set; }
    [DatabaseGenerated(DatabaseGeneratedOption.None)] public int hirange { get; set; }
    public int? royalty { get; set; }
}

[Table("stores")]
public sealed class Store
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None), Required, StringLength(4)] public string stor_id { get; set; } = "";
    [StringLength(40)] public string? stor_name { get; set; }
    [StringLength(40)] public string? stor_address { get; set; }
    [StringLength(20)] public string? city { get; set; }
    [StringLength(2)] public string? state { get; set; }
    [StringLength(5)] public string? zip { get; set; }
}

[Table("salesmaster")]
public sealed class Salesmaster
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)] public int ord_num { get; set; }
    [Required, StringLength(4)] public string stor_id { get; set; } = "";
    public DateTime ord_date { get; set; }
    [StringLength(20)] public string? payterms { get; set; }
    [StringLength(20)] public string? stor_ord_num { get; set; }
    public DateTime? stor_ord_date { get; set; }
}

[Table("salesdetails"), PrimaryKey(nameof(ord_num), nameof(title_id))]
public sealed class Salesdetail
{
    [DatabaseGenerated(DatabaseGeneratedOption.None)] public int ord_num { get; set; }
    [DatabaseGenerated(DatabaseGeneratedOption.None), Required, StringLength(10)] public string title_id { get; set; } = "";
    [Range(1, 32767)] public short qty { get; set; }
    public decimal price { get; set; }
}

[Table("pub_info")]
public sealed class Pub_Info
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None), Required, StringLength(4)] public string pub_id { get; set; } = "";
    public byte[]? logo { get; set; }
    public string? pr_info { get; set; }
}

[Table("discounts")]
public sealed class Discount
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None), Required, StringLength(10)] public string discount_id { get; set; } = "";
    [StringLength(40)] public string? discounttype { get; set; }
    [StringLength(4)] public string? stor_id { get; set; }
    public short? lowqty { get; set; }
    public short? highqty { get; set; }
    public decimal? discount { get; set; }
}

[Table("jobs")]
public sealed class Job
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)] public int job_id { get; set; }
    [Required, StringLength(50)] public string job_desc { get; set; } = "";
    public byte min_lvl { get; set; }
    public byte max_lvl { get; set; }
    [NotMapped] public string job_fullinfo => $"{job_id} ({job_desc})";
}

[Table("employee")]
public sealed class Employee
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None), Required, StringLength(9)] public string emp_id { get; set; } = "";
    [Required, StringLength(20)] public string fname { get; set; } = "";
    [StringLength(1)] public string? minit { get; set; }
    [Required, StringLength(30)] public string lname { get; set; } = "";
    public int job_id { get; set; }
    public byte? job_lvl { get; set; }
    [Required, StringLength(4)] public string pub_id { get; set; } = "";
    public DateTime hire_date { get; set; }
    [StringLength(50)] public string? phone { get; set; }
    [StringLength(50)] public string? email { get; set; }
}

