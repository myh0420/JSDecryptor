using JSDecryptor.Network;

namespace JSDecryptor.Tests;

public class HtmlExtractionTests
{
    [Fact]
    public void ExtractEmbeddedScripts_SkipsExternalAndNonJsTypes()
    {
        const string html = """
            <html><head>
            <script src="app.js">fallback()</script>
            <script type="application/ld+json">{"name":"demo"}</script>
            <script>var a = 1;</script>
            <script type='text/javascript'>var b = 2;</script>
            </head></html>
            """;

        var scripts = ResourceCollector.ExtractEmbeddedScripts(html);

        Assert.Equal(["var a = 1;", "var b = 2;"], scripts);
    }

    [Fact]
    public void ExtractExternalScriptUrls_HandlesQuotesRelativeAndBaseHref()
    {
        const string html = """
            <html><head><base href="https://cdn.example.com/assets/"></head>
            <body>
            <script src="a.js"></script>
            <script src='b.js'></script>
            <script src=c.js></script>
            <script src="//static.example.com/d.js"></script>
            <script src="data:text/javascript,alert(1)"></script>
            </body></html>
            """;

        var urls = ResourceCollector.ExtractExternalScriptUrls(html, "https://example.com/page/index.html");

        Assert.Equal(
            [
                "https://cdn.example.com/assets/a.js",
                "https://cdn.example.com/assets/b.js",
                "https://cdn.example.com/assets/c.js",
                "https://static.example.com/d.js"
            ],
            urls);
    }

    [Fact]
    public void GetBaseUri_UsesDeclaredBaseHref()
    {
        var baseUri = HtmlUrlResolver.GetBaseUri(
            """<base href="/assets/">""", "https://example.com/dir/page.html");

        Assert.NotNull(baseUri);
        Assert.Equal("https://example.com/assets/", baseUri!.ToString());
    }

    [Fact]
    public void ExtractAllUrls_ResolvesRelativeLinks()
    {
        const string html = """<a href="/a/b">x</a><a href="c">y</a>""";
        var collector = new AdvancedResourceCollector();

        var urls = collector.ExtractAllUrls(html, "https://example.com/dir/page.html");

        Assert.Contains("https://example.com/a/b", urls);
        Assert.Contains("https://example.com/dir/c", urls);
    }

    [Fact]
    public void ResolvePageResourceUrls_TurnsRelativeResourcesAbsolute()
    {
        var page = new PageCollectionResult
        {
            Url = "https://example.com/dir/page.html",
            Content = """<script src="./app.js"></script>"""
        };
        page.Scripts.Add(new ScriptResource { Type = ScriptType.External, Url = "./app.js" });
        page.Stylesheets.Add(new StyleResource { Url = "../css/site.css" });

        AdvancedResourceCollector.ResolvePageResourceUrls(page);

        Assert.Equal("https://example.com/dir/app.js", page.Scripts[0].Url);
        Assert.Equal("https://example.com/css/site.css", page.Stylesheets[0].Url);
    }
}
