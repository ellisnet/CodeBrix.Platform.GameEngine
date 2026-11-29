using System;
using System.Linq;
using System.Security.Cryptography;
using System.Xml.Linq;
using CodeBrix.Platform.GameEngine.CardsAndDice.Assets;
using CodeBrix.Platform.GameEngine.Drawing;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.CardsAndDice.Tests;

public class AssetCatalogTests
{
    [Fact]
    public void Every_embedded_asset_matches_its_provenance_hash_and_has_a_permissive_license()
    {
        AssetCatalog.All.Count.Should().BeGreaterThan(500);
        AssetCatalog.All.Select(a => a.Key).Should().OnlyHaveUniqueItems();
        var resources = typeof(AssetCatalog).Assembly.GetManifestResourceNames()
            .Where(n => n != "cardsdice/catalog.json").Select(n => n["cardsdice/".Length..]).Order();
        resources.Should().Equal(AssetCatalog.All.Select(a => a.Key).Order());
        foreach (var asset in AssetCatalog.All)
        {
            new[] { "MIT", "CC0-1.0", "Public-Domain" }.Should().Contain(asset.License);
            asset.Source.Should().NotBeEmpty();
            using var stream = AssetCatalog.Open(asset.Key);
            Convert.ToHexStringLower(SHA256.HashData(stream)).Should().Be(asset.Sha256);
        }
    }

    [Fact]
    public void All_svg_assets_are_self_contained_vector_art_and_render_nonempty()
    {
        foreach (var asset in AssetCatalog.All.Where(a => a.Key.EndsWith(".svg")))
        {
            var xml = XDocument.Parse(AssetCatalog.ReadSvg(asset.Key));
            xml.Descendants().Should().NotContain(e => e.Name.LocalName == "image" || e.Name.LocalName == "script" || e.Name.LocalName == "foreignObject");
            xml.Descendants().Attributes().Should().NotContain(a => a.Name.LocalName == "href" && !a.Value.StartsWith("#"));
            using var stream = AssetCatalog.Open(asset.Key);
            using var svg = SvgResource.Load(stream);
            var bitmap = svg.Rasterize(80, 120);
            bitmap.Pixels.Any(p => p.Alpha > 0).Should().BeTrue(asset.Key + " rendered empty");
        }
    }

    [Fact]
    public void Playing_card_assets_are_pure_shapes_with_no_text_elements()
    {
        //Arrange - every embedded playing card, traditional and simple.
        var cards = AssetCatalog.All.Where(a => a.Key.StartsWith("playing/")).ToList();
        cards.Should().NotBeEmpty();

        //Act & Assert - no card draws text, which would depend on a font that is not shipped.
        foreach (var card in cards)
        {
            var svg = AssetCatalog.ReadSvg(card.Key);
            svg.Should().NotContain("<text", card.Key + " carries a text element");
            XDocument.Parse(svg).Descendants().Should().NotContain(e => e.Name.LocalName == "text", card.Key + " carries a text element");
        }
    }

    [Fact]
    public void Ace_of_spades_carries_the_site_address_line_as_one_path_of_letter_shapes()
    {
        //Arrange - the creator's own paths all sit inside the pip symbols under <defs>; the site
        //  address line is the only path drawn directly on the card.
        var ace = AssetCatalog.All.Single(a => a.Key == "playing/traditional/AS.svg");
        var card = XDocument.Parse(AssetCatalog.ReadSvg(ace.Key)).Elements().Single();

        //Act
        var linePaths = card.Elements().Where(e => e.Name.LocalName == "path").ToList();

        //Assert - one black path replaces the text element, and the shipped file is the creator's
        //  file changed in that one place.
        linePaths.Should().ContainSingle();
        linePaths[0].Attributes().Should().Contain(a => a.Name.LocalName == "fill" && a.Value == "black");
        linePaths[0].Attributes().Should().Contain(a => a.Name.LocalName == "d" && a.Value.Length > 0);
        ace.SourceSha256.Should().Be("62a8737167f1e5b239fd7af93a2d5252429b4c1a39208e48f4759003593fb651");
        ace.Sha256.Should().Be("919c89b989b145229a4e86de5f3bf0d00458af11e8b4311de7bad50852e8f9df");
    }
}
