using Tabletop.Client.Core;

namespace Tabletop.Client.Tests;

/// <summary>Built-in terrain takes the tones of the board it stands on.</summary>
public class BoardTonesTests
{
    [Fact]
    public void Every_board_texture_has_tones() => Assert.Equal(BuiltinContent.Textures.Order(), BoardTones.Names.Order());

    [Fact]
    public void A_board_that_is_not_a_built_in_leaves_the_paint_as_it_is()
    {
        Assert.Same(BoardTones.Plain, BoardTones.Of(null));
        Assert.Same(BoardTones.Plain, BoardTones.Of("my-own"));
        Assert.All(Enum.GetValues<BoardPart>(), p => Assert.Equal(0, BoardTones.Plain.For(p).Strength));
    }

    [Theory]
    [InlineData("crater", "earth", BoardPart.Ground)]
    [InlineData("woods", "forest-floor", BoardPart.Ground)]
    [InlineData("hill", "grass", BoardPart.Grass)]
    [InlineData("woods-pine", "needles", BoardPart.Leaves)]
    [InlineData("hill", "stone", BoardPart.Rock)]
    [InlineData("building", "stone", BoardPart.Other)]
    [InlineData("woods-autumn", "leaves", BoardPart.Other)]
    [InlineData("woods-cactus", "cactus-plant", BoardPart.Other)]
    [InlineData("deadly-vegetation", "leaf", BoardPart.Other)]
    [InlineData("sandbags-long", "sandbag", BoardPart.Other)]
    public void A_surface_is_a_part_by_its_mesh_and_material(string mesh, string material, BoardPart part) => Assert.Equal(part, BoardTones.PartOf(mesh, material));
}
