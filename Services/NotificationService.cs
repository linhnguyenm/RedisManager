using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace RedisManager.Services
{
    public class NotificationService
    {
        private static NotificationService? _instance;
        private Panel? _notificationPanel;

        public static NotificationService Instance => _instance ??= new NotificationService();

        public void Initialize(Panel notificationPanel)
        {
            _notificationPanel = notificationPanel;
        }

        public void ShowSuccess(string message)
        {
            ShowNotification(message, Brushes.Green);
        }

        public void ShowInfo(string message)
        {
            ShowNotification(message, Brushes.Blue);
        }

        public void ShowWarning(string message)
        {
            ShowNotification(message, Brushes.Orange);
        }

        private void ShowNotification(string message, Brush backgroundColor)
        {
            if (_notificationPanel == null)
                return;

            Application.Current.Dispatcher.Invoke(() =>
            {
                var notification = CreateNotificationControl(message, backgroundColor);
                _notificationPanel.Children.Add(notification);

                // Auto-dismiss after 3 seconds
                var timer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromSeconds(3)
                };

                timer.Tick += (s, e) =>
                {
                    timer.Stop();
                    AnimateOut(notification, _notificationPanel);
                };

                timer.Start();
                AnimateIn(notification);
            });
        }

        private Border CreateNotificationControl(string message, Brush backgroundColor)
        {
            var border = new Border
            {
                Background = backgroundColor,
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(15, 10, 15, 10),
                Margin = new Thickness(0, 0, 0, 10),
                MaxWidth = 300,
                HorizontalAlignment = HorizontalAlignment.Right,
                Opacity = 0
            };

            var textBlock = new TextBlock
            {
                Text = message,
                Foreground = Brushes.White,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap
            };

            border.Child = textBlock;

            // Add shadow effect
            border.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Colors.Black,
                Direction = 270,
                ShadowDepth = 3,
                BlurRadius = 10,
                Opacity = 0.5
            };

            return border;
        }

        private void AnimateIn(UIElement element)
        {
            var fadeIn = new DoubleAnimation
            {
                From = 0,
                To = 1,
                Duration = TimeSpan.FromMilliseconds(300),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };

            var slideIn = new ThicknessAnimation
            {
                From = new Thickness(50, 0, -50, 10),
                To = new Thickness(0, 0, 0, 10),
                Duration = TimeSpan.FromMilliseconds(300),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };

            element.BeginAnimation(UIElement.OpacityProperty, fadeIn);
            if (element is FrameworkElement fe)
            {
                fe.BeginAnimation(FrameworkElement.MarginProperty, slideIn);
            }
        }

        private void AnimateOut(UIElement element, Panel parent)
        {
            var fadeOut = new DoubleAnimation
            {
                From = 1,
                To = 0,
                Duration = TimeSpan.FromMilliseconds(300),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };

            fadeOut.Completed += (s, e) =>
            {
                parent.Children.Remove(element);
            };

            element.BeginAnimation(UIElement.OpacityProperty, fadeOut);
        }
    }
}
