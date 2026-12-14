using System.Windows.Media.Imaging;
using CubicAIExplorer.Models;

namespace CubicAIExplorer.Services;

public interface IShellIconService
{
    /// <param name="plainFolder">
    /// The caller knows (from the attributes a listing returned) that this is an ordinary folder,
    /// so the generic folder icon applies and the folder itself need not be looked at.
    /// </param>
    BitmapSource? GetIcon(string path, FileSystemItemType itemType, bool smallIcon = true, bool openFolder = false,
        bool plainFolder = false);
}
