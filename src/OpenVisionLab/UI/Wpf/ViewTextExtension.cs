using System;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Markup;

namespace OpenVisionLab
{
    // Only the shared source subscribes to the static event. WPF owns the bindings to individual views.
    [MarkupExtensionReturnType(typeof(string))]
    public sealed class ViewTextExtension : MarkupExtension
    {
        private static readonly CatalogSource Catalog = new CatalogSource();

        public string Key { get; set; }

        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            return CreateBinding(Key).ProvideValue(serviceProvider);
        }

        internal static Binding CreateBinding(string key)
        {
            return new Binding("[" + key + "]")
            {
                Source = Catalog,
                Mode = BindingMode.OneWay
            };
        }

        private sealed class CatalogSource : INotifyPropertyChanged
        {
            internal CatalogSource()
            {
                OpenVisionLanguageService.LanguageChanged += (_, _) =>
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
            }

            public string this[string key] => OpenVisionLanguageService.T(key);

            public event PropertyChangedEventHandler PropertyChanged;
        }
    }
}