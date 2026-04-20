using Slutty.App.Models;

namespace Slutty.App.Services;

public interface IAppSettingsStore
{
    AppSettings Load();

    void Save(AppSettings settings);
}
