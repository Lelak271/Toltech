namespace Toltech.App.ViewModels
{

    public class HomePageViewModel : BaseViewModel
    {
        public string AppVersion => AppInfo.VersionApp;
        public string NameApp => AppInfo.ProductName;
        public string Framework => AppInfo.Framework;


    }
}
