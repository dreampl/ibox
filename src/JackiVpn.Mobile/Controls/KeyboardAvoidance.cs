namespace JackiVpn.Mobile.Controls;

internal static class KeyboardAvoidance
{
    internal static void Attach(Layout layout)
    {
        var original=layout.Padding;
        global::Android.Views.View? root=null;
        double last=-1;
        void Update(object? sender,EventArgs e)
        {
            if(root is null)return;
            var insets=AndroidX.Core.View.ViewCompat.GetRootWindowInsets(root);
            if(insets is null)return;
            var keyboard=insets.GetInsets(AndroidX.Core.View.WindowInsetsCompat.Type.Ime())?.Bottom??0;
            var bars=insets.GetInsets(AndroidX.Core.View.WindowInsetsCompat.Type.NavigationBars())?.Bottom??0;
            var height=Math.Max(0,keyboard-bars)/(root.Resources?.DisplayMetrics?.Density??1);
            if(Math.Abs(height-last)<.5)return;
            last=height;layout.Padding=new Thickness(original.Left,original.Top,original.Right,original.Bottom+height);
        }
        void Detach()
        {
            if(root?.ViewTreeObserver is {IsAlive:true} observer)observer.GlobalLayout-=Update;
            root=null;last=-1;
        }
        layout.Loaded+=(_,_)=>
        {
            Detach();
            if(layout.Handler?.PlatformView is not global::Android.Views.View native)return;
            root=native.RootView;
            if(root?.ViewTreeObserver is {} observer)observer.GlobalLayout+=Update;
            Update(null,EventArgs.Empty);
        };
        layout.Unloaded+=(_,_)=>Detach();
    }
}
