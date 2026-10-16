using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EarnMate.Application.Models.DTO
{
    public class LookupItem
    {
        public int Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public int? Number { get; init; }
    }
}
