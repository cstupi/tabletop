using Tabletop.Client.Core;

namespace Tabletop.Client.Tests;

public class GlbJpegIccTests
{
    /// <summary>A JPEG header with an APP2 ICC_PROFILE segment (4 bytes of profile) between APP0 and the frame header.</summary>
    static byte[] JpegWithIcc() =>
    [
        0xFF, 0xD8,
        0xFF, 0xE0, 0x00, 0x04, 0x00, 0x00,
        0xFF, 0xE2, 0x00, 0x14, .."ICC_PROFILE\0"u8, 0x01, 0x01, 0xAA, 0xBB, 0xCC, 0xDD,
        0xFF, 0xC0, 0x00, 0x0B, 0x08, 0x00, 0x40, 0x00, 0x40, 0x01, 0x01, 0x11, 0x00,
        0xFF, 0xD9,
    ];

    static int IndexOf(byte[] haystack, byte[] needle) => haystack.AsSpan().IndexOf(needle);

    [Fact]
    public void An_ICC_profile_segment_becomes_a_comment_in_place()
    {
        var glb = GlbPreflightTests.WithImages(JpegWithIcc());
        var before = (byte[])glb.Clone();
        var at = IndexOf(glb, [0xFF, 0xE2, 0x00, 0x14]);

        Assert.Equal(1, GlbJpegIcc.Neutralize(glb));

        Assert.Equal(0xFE, glb[at + 1]);
        glb[at + 1] = 0xE2;
        Assert.Equal(before, glb);   // nothing else moved or changed
        Assert.Null(GlbPreflight.Check(GlbPreflightTests.WithImages(JpegWithIcc())));
    }

    [Fact]
    public void A_file_without_ICC_profiles_is_untouched()
    {
        var glb = GlbPreflightTests.WithImages(GlbPreflightTests.Jpeg(64, 64));
        var before = (byte[])glb.Clone();
        Assert.Equal(0, GlbJpegIcc.Neutralize(glb));
        Assert.Equal(before, glb);
    }

    [Fact]
    public void Each_JPEG_image_is_handled()
    {
        var glb = GlbPreflightTests.WithImages(JpegWithIcc(), GlbPreflightTests.Jpeg(8, 8), JpegWithIcc());
        Assert.Equal(2, GlbJpegIcc.Neutralize(glb));
        Assert.Equal(-1, IndexOf(glb, [0xFF, 0xE2]));
    }

    [Fact]
    public void A_malformed_file_is_left_alone()
    {
        var junk = new byte[] { 1, 2, 3 };
        Assert.Equal(0, GlbJpegIcc.Neutralize(junk));
        Assert.Equal(new byte[] { 1, 2, 3 }, junk);
    }
}
