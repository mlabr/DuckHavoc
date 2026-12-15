using DuckOff.Models;

namespace DuckOff.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    internal GameEngine Game { get; } = new();
}
