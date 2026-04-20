using System.Threading;
using System.Threading.Tasks;
using Slutty.App.Models;

namespace Slutty.App.Services;

public interface IUpdateService
{
    Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken);
}
