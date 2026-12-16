using DuckHavoc.Models;

namespace DuckHavoc.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    internal GameEngine Game { get; } = new(GameSettings.Load());
}
