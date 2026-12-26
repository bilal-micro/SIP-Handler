using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace SIPManagementNewMVVM.View.Helpers
{
    public static class PasswordBoxAssistant
    {
        public static readonly DependencyProperty BindPasswordProperty =
            DependencyProperty.RegisterAttached(
                "BindPassword",
                typeof(bool),
                typeof(PasswordBoxAssistant),
                new PropertyMetadata(false, OnBindPasswordChanged));

        public static readonly DependencyProperty BoundPasswordProperty =
            DependencyProperty.RegisterAttached(
                "BoundPassword",
                typeof(string),
                typeof(PasswordBoxAssistant),
                new FrameworkPropertyMetadata(
                    string.Empty,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                    OnBoundPasswordChanged)
                {
                    DefaultUpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
                });

        private static readonly DependencyProperty UpdatingPasswordProperty =
            DependencyProperty.RegisterAttached(
                "UpdatingPassword",
                typeof(bool),
                typeof(PasswordBoxAssistant),
                new PropertyMetadata(false));

        public static bool GetBindPassword(DependencyObject obj) => (bool)obj.GetValue(BindPasswordProperty);
        public static void SetBindPassword(DependencyObject obj, bool value) => obj.SetValue(BindPasswordProperty, value);

        public static string GetBoundPassword(DependencyObject obj) => (string)obj.GetValue(BoundPasswordProperty);
        public static void SetBoundPassword(DependencyObject obj, string value) => obj.SetValue(BoundPasswordProperty, value);

        private static bool GetUpdatingPassword(DependencyObject obj) => (bool)obj.GetValue(UpdatingPasswordProperty);
        private static void SetUpdatingPassword(DependencyObject obj, bool value) => obj.SetValue(UpdatingPasswordProperty, value);

        private static void OnBindPasswordChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var box = d as PasswordBox;
            if (box == null)
                return;

            box.PasswordChanged -= HandlePasswordChanged;
            box.Loaded -= HandleLoaded;
            box.Unloaded -= HandleUnloaded;

            if ((bool)e.NewValue)
            {
                box.Loaded += HandleLoaded;
                box.Unloaded += HandleUnloaded;
                box.PasswordChanged += HandlePasswordChanged;
                SyncBoxFromBoundProperty(box);
            }
        }

        private static void OnBoundPasswordChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var box = d as PasswordBox;
            if (box == null || !GetBindPassword(box) || GetUpdatingPassword(box))
                return;

            SyncBoxFromValue(box, e.NewValue as string);
        }

        private static void HandleLoaded(object sender, RoutedEventArgs e)
        {
            var box = sender as PasswordBox;
            if (box == null || !GetBindPassword(box))
                return;

            box.PasswordChanged -= HandlePasswordChanged;
            box.PasswordChanged += HandlePasswordChanged;
            SyncBoxFromBoundProperty(box);
        }

        private static void HandleUnloaded(object sender, RoutedEventArgs e)
        {
            var box = sender as PasswordBox;
            if (box == null)
                return;

            box.PasswordChanged -= HandlePasswordChanged;
        }

        private static void HandlePasswordChanged(object sender, RoutedEventArgs e)
        {
            var box = sender as PasswordBox;
            if (box == null)
                return;

            SetUpdatingPassword(box, true);
            try
            {
                SetBoundPassword(box, box.Password);
            }
            finally
            {
                SetUpdatingPassword(box, false);
            }
        }

        private static void SyncBoxFromBoundProperty(PasswordBox box)
        {
            SyncBoxFromValue(box, GetBoundPassword(box));
        }

        private static void SyncBoxFromValue(PasswordBox box, string value)
        {
            var nextPassword = value ?? string.Empty;
            if (string.Equals(box.Password, nextPassword, StringComparison.Ordinal))
                return;

            box.PasswordChanged -= HandlePasswordChanged;
            try
            {
                box.Password = nextPassword;
            }
            finally
            {
                if (GetBindPassword(box))
                    box.PasswordChanged += HandlePasswordChanged;
            }
        }
    }
}
