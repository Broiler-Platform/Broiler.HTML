using System.Globalization;

namespace Broiler.HTML.Tests;

/// <summary>
/// The text that a field shows for its value: a password has a bullet for each character, and a date or a time is written as the
/// user has it. The texts are Chromium's.
/// </summary>
/// <remarks>A password was shown as it is, and a field for a date or a time was empty.</remarks>
public sealed class FieldTextTests : IDisposable
{
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;

    public void Dispose() => CultureInfo.CurrentCulture = _culture;

    /// <summary>What the field shows, without the spaces: each word is drawn on its own, also after a hyphen.</summary>
    private static string TextIn(string field, string culture = "en-US")
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        using var page = FieldPage.Of(field);
        return WithoutSpaces(string.Concat(page.Texts.Select(static text => text.Text)));
    }

    private static string WithoutSpaces(string text) => text.Replace(" ", string.Empty);

    [Theory]
    [InlineData("secret", 6)]
    [InlineData("two words", 9)]
    [InlineData(" ", 1)]
    [InlineData("a\U0001F600e\u0301\U0001F468\u200D\U0001F469\u200D\U0001F467b", 5)]
    public void A_Password_Has_A_Bullet_For_Each_Character(string value, int bullets)
    {
        foreach (var type in new[] { "password", "PassWord" })
            Assert.Equal(new string('\u2022', bullets), TextIn($"<input type=\"{type}\" value=\"{value}\">"));
    }

    [Fact]
    public void A_Password_Without_A_Value_Shows_Its_Placeholder()
    {
        Assert.Equal("Password", TextIn("<input type=\"password\" value=\"\" placeholder=\"Password\">"));
        Assert.Equal(string.Empty, TextIn("<input type=\"password\">"));
    }

    [Fact]
    public void A_Typed_Password_Is_Not_Shown_Either()
    {
        using var page = FieldPage.Of("<input id=\"f\" type=\"password\" value=\"old\">");
        foreach (var value in new[] { "typed", "typed more", "", "again" })
        {
            Assert.True(page.Container.SetEditableInputValueAtDocumentPoint(page.Inside("f"), value));
            page.Container.PerformLayout();
            Assert.Equal(new string('\u2022', value.Length), string.Concat(page.Texts.Select(static text => text.Text)));
        }
    }

    /// <summary>A type that the standard does not know stands for a text (HTML §4.10.5), as does one with a space in it.</summary>
    /// <remarks>Such a field did not show its value, and nobody could type into it.</remarks>
    [Theory]
    [InlineData("")]
    [InlineData("phone")]
    [InlineData("username")]
    [InlineData("datetime")]
    [InlineData("textarea")]
    [InlineData("text ")]
    [InlineData(" password ")]
    [InlineData("hidden ")]
    [InlineData("chec\u212Abox")]
    public void A_Type_That_Nobody_Knows_Is_A_Text(string type)
    {
        Assert.Equal("value", TextIn($"<input type=\"{type}\" value=\"value\">"));

        using var page = FieldPage.Of($"<input id=\"f\" type=\"{type}\" placeholder=\"hint\">");
        Assert.Equal("text", page.Container.GetEditableInputAt(page.Inside("f"))?.Type);
        Assert.True(page.Container.SetEditableInputValueAtDocumentPoint(page.Inside("f"), "typed"));
        page.Container.PerformLayout();
        Assert.Equal("typed", Assert.Single(page.Texts).Text);
    }

    /// <summary>A host is given the type in small letters, however the page writes it, and no field that is not typed into.</summary>
    [Theory]
    [InlineData("Text", "text")]
    [InlineData("EMAIL", "email")]
    [InlineData("PassWord", "password")]
    [InlineData("DATE", null)]
    [InlineData("CheckBox", null)]
    [InlineData("Submit", null)]
    public void A_Type_Can_Be_Written_In_Any_Letter_Case(string type, string? expected)
    {
        using var page = FieldPage.Of($"<input id=\"f\" type=\"{type}\">");

        Assert.Equal(expected, page.Container.GetEditableInputAt(page.Inside("f"))?.Type);
    }

    [Theory]
    [InlineData("date", "2026-06-05", "06/05/2026", "05.06.2026")]
    [InlineData("month", "2026-06", "June 2026", "Juni 2026")]
    [InlineData("week", "2026-W05", "Week 05, 2026", "2026-W05")]
    [InlineData("time", "01:05", "01:05 AM", "01:05")]
    [InlineData("time", "13:05:00", "01:05 PM", "13:05")]
    [InlineData("time", "13:05:07", "01:05:07 PM", "13:05:07")]
    [InlineData("time", "13:05:07.5", "01:05:07.500 PM", "13:05:07,500")]
    [InlineData("datetime-local", "2026-06-05T00:34", "06/05/2026 12:34 AM", "05.06.2026 00:34")]
    [InlineData("datetime-local", "2026-06-05 12:34:56", "06/05/2026 12:34:56 PM", "05.06.2026 12:34:56")]
    public void A_Date_Is_Written_As_The_User_Has_It(string type, string value, string english, string german)
    {
        var field = $"<input type=\"{type}\" value=\"{value}\">";
        Assert.Equal(WithoutSpaces(english), TextIn(field));
        Assert.Equal(WithoutSpaces(german), TextIn(field, "de-DE"));
    }

    // Browsers have no other calendar, whatever the user has.
    [Theory]
    [InlineData("th-TH")]
    [InlineData("ar-SA")]
    [InlineData("fa-IR")]
    public void A_Date_Is_Gregorian(string culture)
    {
        Assert.Contains("2026", TextIn("<input type=\"date\" value=\"2026-06-05\">", culture));
    }

    [Theory]
    [InlineData("date", "")]
    [InlineData("date", "2026-02-30")]
    [InlineData("date", "05.06.2026")]
    [InlineData("month", "2026-13")]
    [InlineData("week", "2026-W54")]
    [InlineData("week", "2025-W53")]
    [InlineData("week", "0000-W01")]
    [InlineData("time", "24:00")]
    [InlineData("time", "1:05")]
    [InlineData("time", "12:60")]
    [InlineData("datetime-local", "2026-06-05")]
    [InlineData("datetime-local", "2026-06-05T")]
    [InlineData("datetime-local", "2026-06-05T25:00")]
    public void What_Is_No_Date_Is_Not_Shown(string type, string value) =>
        Assert.Equal(string.Empty, TextIn($"<input type=\"{type}\" value=\"{value}\">"));

    [Theory]
    [InlineData("date", "2026-06-05")]
    [InlineData("month", "2026-09")]
    [InlineData("week", "2026-W05")]
    [InlineData("time", "13:05")]
    [InlineData("time", "13:05:07")]
    [InlineData("time", "13:05:07.5")]
    [InlineData("datetime-local", "2026-06-05T12:34")]
    [InlineData("datetime-local", "2026-06-05T12:34:56")]
    public void A_Date_Fits_Into_Its_Field(string type, string value)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        using var page = FieldPage.Of($"<input id=\"f\" type=\"{type}\" value=\"{value}\">");

        var field = page.Bounds("f");
        foreach (var text in page.Texts)
            Assert.InRange(text.Bounds.Right, field.Left, field.Right - 3);
    }
}
