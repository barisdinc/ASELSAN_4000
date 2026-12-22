using System.Windows;
using System.Windows.Controls;

namespace Studio4000.App.Views;

public partial class HomeView : UserControl
{
    public HomeView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => Layout(e.NewSize.Width < 760);
    }

    void Layout(bool narrow)
    {
        Cards.Columns = narrow ? 1 : 2;
        var c = Cards.Children.OfType<FrameworkElement>().ToArray();
        c[0].Margin = narrow ? new Thickness(0, 0, 0, 14) : new Thickness(0, 0, 10, 0);
        c[1].Margin = narrow ? new Thickness(0) : new Thickness(10, 0, 0, 0);
    }
}
