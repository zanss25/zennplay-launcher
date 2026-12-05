using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using zennplay_launcher.Models;

namespace zennplay_launcher.Views.Controls
{
    public partial class FaIcon : UserControl
    {
        public static readonly StyledProperty<string?> IconKeyProperty =
            AvaloniaProperty.Register<FaIcon, string?>(nameof(IconKey));

        public static readonly StyledProperty<double> IconSizeProperty =
            AvaloniaProperty.Register<FaIcon, double>(nameof(IconSize), defaultValue: 14);

        public string? IconKey
        {
            get => GetValue(IconKeyProperty);
            set => SetValue(IconKeyProperty, value);
        }

        public double IconSize
        {
            get => GetValue(IconSizeProperty);
            set => SetValue(IconSizeProperty, value);
        }

        static FaIcon()
        {
            IconKeyProperty.Changed.AddClassHandler<FaIcon>((x, _) => x.UpdateGlyph());
            IconSizeProperty.Changed.AddClassHandler<FaIcon>((x, _) => x.UpdateSize());
        }

        public FaIcon()
        {
            InitializeComponent();
            UpdateSize();
            UpdateGlyph();
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            UpdateGlyph();
        }

        private void UpdateSize()
        {
            PART_Glyph.FontSize = IconSize;
        }

        private void UpdateGlyph()
        {
            var def = AppIconRegistry.Resolve(IconKey);
            PART_Glyph.Text = def.Glyph;

            string fontKey = def.Style switch
            {
                FaFontStyle.Regular => "FontAwesomeRegular",
                FaFontStyle.Brands => "FontAwesomeBrands",
                _ => "FontAwesomeSolid"
            };

            if ((this.TryFindResource(fontKey, ActualThemeVariant, out var res) ||
                 (Application.Current != null && Application.Current.TryFindResource(fontKey, ActualThemeVariant, out res)))
                && res is FontFamily ff)
            {
                PART_Glyph.FontFamily = ff;
            }
        }
    }
}
