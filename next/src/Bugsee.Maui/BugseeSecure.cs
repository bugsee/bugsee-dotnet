using System;
using Microsoft.Maui.Controls;

namespace BugseePlugin.Maui
{
    /// <summary>
    /// Marks an element as holding secret content. The view-hierarchy walk reports a marked element alone: with no identifiers
    /// and nothing below it, and (iOS and Android) its native view is registered with the SDK's secure-view call so its pixels are blacked out in screenshots and video. XAML: <c>bugsee:BugseeSecure.IsSecure="True"</c>.
    /// </summary>
    public static class BugseeSecure
    {
        /// <summary>The attached property behind <see cref="GetIsSecure"/> and <see cref="SetIsSecure"/>. Default false.</summary>
        public static readonly BindableProperty IsSecureProperty =
            BindableProperty.CreateAttached("IsSecure", typeof(bool), typeof(BugseeSecure), false, propertyChanged: BugseePlugin.Internal.Maui.SecureViewBinding.OnMarkChanged);

        /// <summary>Whether the element is marked secure.</summary>
        /// <param name="element">The element.</param>
        /// <returns>True when marked secure; false for a null element or a failed read.</returns>
        public static bool GetIsSecure(BindableObject element)
        {
            try
            {
                return element != null && element.GetValue(IsSecureProperty) is true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Marks or unmarks the element as secure.</summary>
        /// <param name="element">The element.</param>
        /// <param name="value">True to mark it secure.</param>
        public static void SetIsSecure(BindableObject element, bool value)
        {
            try
            {
                element?.SetValue(IsSecureProperty, value);
            }
            catch (Exception)
            {
                // Never throws into app code: the element stays unmarked.
            }
        }
    }
}
