using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace QuanLyKTX.Models;

public class RoomType
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int Capacity { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public decimal? MonthlyPrice { get; set; }

    [NotMapped]
    public string Name => $"Phòng {Capacity} người";
}