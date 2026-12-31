using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CommonService.Interfaces
{
    public interface IEvent
    {
        DateTime ProcessedAt {get; set; }
    }
}
