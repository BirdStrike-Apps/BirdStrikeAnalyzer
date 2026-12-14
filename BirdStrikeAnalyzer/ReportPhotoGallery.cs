namespace BirdStrikeAnalyzer;

/// <summary>Shared renderer for URLs already stored in public.photos.photo_url.</summary>
internal static class ReportPhotoGallery
{
    public static VerticalStackLayout Create(IReadOnlyList<string> photoUrls, Color mutedColor)
    {
        var gallery = new VerticalStackLayout { Spacing = 10 };
        if (photoUrls.Count == 0)
        {
            gallery.Children.Add(new Label
            {
                Text = "No photos are attached to this report.",
                TextColor = mutedColor
            });
            return gallery;
        }

        foreach (var photoUrl in photoUrls)
        {
            if (!Uri.TryCreate(photoUrl, UriKind.Absolute, out var imageUri) ||
                (imageUri.Scheme != Uri.UriSchemeHttps && imageUri.Scheme != Uri.UriSchemeHttp))
            {
                gallery.Children.Add(new Label
                {
                    Text = "Photo unavailable: the saved photo URL is invalid.",
                    TextColor = Color.FromArgb("#B42318")
                });
                continue;
            }

            gallery.Children.Add(new Image
            {
                Source = ImageSource.FromUri(imageUri),
                Aspect = Aspect.AspectFit,
                HeightRequest = 240,
                HorizontalOptions = LayoutOptions.Fill
            });
        }
        return gallery;
    }
}
