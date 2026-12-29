// The element description is passed to SuperMemo as a Delphi UnicodeString. Chinese text in fields and references
// must reach SuperMemo unchanged, while the original element description format and reference markup stay intact.
namespace SuperMemoAssistant.Tests.Elements;

using SuperMemoAssistant.Interop.SuperMemo.Elements.Builders;
using SuperMemoAssistant.Interop.SuperMemo.Elements.Models;
using SuperMemoAssistant.SuperMemo.Common.Elements.Builders;
using Xunit;

public sealed class ElementBuilderEncodingTests
{
  private const string PercentEncodedLink =
    "https://luolibrary.com/2026/12/28/%E3%80%8A%E6%97%B6%E4%BB%A3%E7%9A%84%E7%B2%BE%E7%A5%9E%E7%8A%B6%E5%86%B5%E3%80%8B%E8%AF%BB%E4%B9%A6%E7%AC%94%E8%AE%B0/";
  private const string ChineseLink = "https://luolibrary.com/2026/12/28/《时代的精神状况》读书笔记/";

  [Fact]
  public void ReferenceHtml_KeepsOriginalFieldsAndEncodesNonAsciiText()
  {
    var reference = new References().WithTitle("Book")
                                    .WithAuthor("Ann")
                                    .WithDate("2026")
                                    .WithSource("Shelf")
                                    .WithLink("https://example.org/a")
                                    .WithEmail("a@example.org")
                                    .WithComment("c")
                                    .ToString();

    Assert.Contains("#Title: Book", reference);
    Assert.Contains("#Author: Ann [mailto:a@example.org]", reference);
    Assert.Contains("#Date: 2026", reference);
    Assert.Contains("#Source: Shelf", reference);
    Assert.Contains("#Link: <a href=\"https://example.org/a\">https://example.org/a</a>", reference);
    Assert.Contains("#E-mail: a@example.org", reference);
    Assert.Contains("#Comment: c", reference);
  }

  [Fact]
  public void ChineseReferenceLink_StaysChineseInTheReferenceHtml()
  {
    var reference = new References().WithTitle("《时代的精神状况》读书笔记")
                                    .WithLink(PercentEncodedLink)
                                    .ToString();

    Assert.DoesNotContain('\uFFFD', reference);
    Assert.DoesNotContain("ã€Š", reference);
    Assert.Contains($"href=\"{ChineseLink}\"", reference);
    Assert.Contains("#Title: &#12298;&#26102;", reference);
  }

  [Fact]
  public void ElementDescription_KeepsUnicodeFieldsAndOriginalFormat()
  {
    const string layoutContents = "Begin Component #1\nType=HTML\nHTMFile=C:\\集合\\page.htm\nEnd Component #1";
    const string collectionPath = "C:\\集合";

    var builder = new ElementBuilder(ElementType.Topic, "<p>正文</p>")
                  .WithTitle("《时代的精神状况》读书笔记")
                  .WithParent(42)
                  .WithPriority(30)
                  .WithStatus(ElementStatus.Memorized)
                  .WithReference(r => r.WithTitle("《时代的精神状况》读书笔记")
                                       .WithSource("luolibrary")
                                       .WithLink(PercentEncodedLink));
    var description = ElementBuilderEx.FormatElementString(builder, collectionPath, layoutContents);

    Assert.Contains("Begin Element #1", description);
    Assert.Contains($"Source={collectionPath}", description);
    Assert.Contains("Parent=42", description);
    Assert.Contains("Priority=30", description);
    Assert.Contains("Title=《时代的精神状况》读书笔记", description);
    Assert.Contains("Type=Topic", description);
    Assert.Contains("Status=Memorized", description);
    Assert.Contains($"href=\"{ChineseLink}\"", description);
    Assert.Contains(layoutContents, description);
    Assert.Contains("End Element #1", description);
    Assert.DoesNotContain('\uFFFD', description);
    Assert.DoesNotContain("ã€Š", description);
  }
}
