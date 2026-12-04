using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;

namespace LollozzOSStore.Helpers;

// (LollozzOS 1.3.1) contenitore con il puntatore a mano: il banner della Home è tutto cliccabile
public partial class LzHandGrid : Grid
{
    public LzHandGrid()
    {
        try
        {
            ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.Hand);
        }
        catch
        {
        }
    }
}
