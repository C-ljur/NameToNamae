using System;
using System.Globalization;
using Namae;

static float Measure(string value)
{
    float width = 0;
    var elements = StringInfo.GetTextElementEnumerator(StripTags(value));
    while (elements.MoveNext()) width++;
    return width;
}

static string StripTags(string value)
{
    var result = new System.Text.StringBuilder();
    bool tag = false;
    foreach (char character in value)
    {
        if (character == '<') tag = true;
        else if (character == '>') tag = false;
        else if (!tag) result.Append(character);
    }
    return result.ToString();
}

static void Equal(string expected, string actual, string name)
{
    if (expected != actual)
        throw new Exception($"{name}: expected [{expected}] but got [{actual}]");
}

Equal("これは試\n験です。",
    NaturalLineBreaker.Format("これは試験です。", 4, LineBreakMode.Japanese, Measure),
    "Japanese punctuation");
Equal("これは\n「試験」",
    NaturalLineBreaker.Format("これは「試験」", 4, LineBreakMode.Japanese, Measure),
    "Opening bracket");
Equal("测试文\n本。",
    NaturalLineBreaker.Format("测试文本。", 3, LineBreakMode.Chinese, Measure),
    "Chinese punctuation");
Equal("한국어\n문장입니\n다.",
    NaturalLineBreaker.Format("한국어 문장입니다.", 5, LineBreakMode.Korean, Measure),
    "Korean spaces");
Equal("日本語\nEnglish",
    NaturalLineBreaker.Format("日本語English", 7, LineBreakMode.Japanese, Measure),
    "Latin word");
Equal("<b>日本\n語。</b>",
    NaturalLineBreaker.Format("<b>日本語。</b>", 2, LineBreakMode.Japanese, Measure),
    "Rich text tags");
Equal("A👩🏽‍💻日\n本語",
    NaturalLineBreaker.Format("A👩🏽‍💻日本語", 3, LineBreakMode.Japanese, Measure),
    "Grapheme cluster");

Equal("日本...",
    RichTextTruncator.Truncate("日本語の長い名前", 5, Measure),
    "Plain text truncation");
Equal("<color=#999999>日本</color>...",
    RichTextTruncator.Truncate("<color=#999999>日本語の長い肩書</color>", 5, Measure),
    "Rich text tags remain balanced");
Equal("日本..., <color=#999999>科学者</color>",
    RichTextTruncator.Truncate(
        "日本語の長い名前, <color=#999999>科学者</color>", 10, Measure),
    "Colored suffix remains visible");
Equal("日本...<color=#999999>, 科学者</color>",
    RichTextTruncator.Truncate(
        "日本語の長い名前<color=#999999>, 科学者</color>", 10, Measure),
    "Vanilla LabelNoCount suffix remains visible");

Equal("Namae_DevTooltip_unlimitedhugs_002Ehugslib_7B572BD0C1BE9272",
    StableTranslationKey.ForDeveloperTooltip("unlimitedhugs.hugslib",
        "Open the quickstart settings."),
    "Developer tooltip translation key");
Equal(StableTranslationKey.ForDeveloperTooltip("UnlimitedHugs.HugsLib",
        "Open the quickstart settings."),
    StableTranslationKey.ForDeveloperTooltip(" unlimitedhugs.hugslib ",
        "  Open the quickstart settings.  "),
    "Developer tooltip key whitespace normalization");
Equal("Namae_DevTooltip_author_005Fmod_7B572BD0C1BE9272",
    StableTranslationKey.ForDeveloperTooltip("author_mod",
        "Open the quickstart settings."),
    "Developer tooltip package ID encoding");
Equal("Namae_DevTooltip_unknown_7B572BD0C1BE9272",
    StableTranslationKey.ForDeveloperTooltip(null,
        "Open the quickstart settings."),
    "Developer tooltip unknown package fallback");
Equal("Namae_DevCategory_Mapgeneration",
    StableTranslationKey.ForDeveloperCategory("Map generation"),
    "Developer category translation key");
Equal("Namae_DevNode_6B3E061A94FB25FB",
    StableTranslationKey.ForDeveloperNode("100 points"),
    "Developer submenu translation key");
Equal("Namae_DevSetting_Namae_LineBreakTests_DeveloperKeyFixture_enabled",
    StableTranslationKey.ForDeveloperSetting(typeof(DeveloperKeyFixture).GetField("enabled")),
    "Developer setting source-specific key");
Equal("Namae_DevOutput_Namae_LineBreakTests_DeveloperKeyFixture_Output",
    StableTranslationKey.ForDeveloperOutput(typeof(DeveloperKeyFixture).GetMethod("Output")),
    "Developer output source-specific key");

var sourceMethod = typeof(DeveloperKeyFixture).GetMethod(nameof(DeveloperKeyFixture.Output));
var metadata = new DeveloperActionMetadata("Original action", "General",
    "Namae_DevAction_fixture", "表示アクション", new[] { sourceMethod },
    "Namae_DevActionDesc_fixture", "Namae_DevCategory_General");
Equal("Original action", metadata.OriginalLabel,
    "Developer metadata keeps the original label");
Equal("General", metadata.Category,
    "Developer metadata keeps the category");
Equal("Namae_DevAction_fixture", metadata.TranslationKey,
    "Developer metadata keeps the translation key");
Equal("表示アクション", metadata.TranslatedLabel,
    "Developer metadata keeps the translated label");
Equal("Namae_DevActionDesc_fixture", metadata.DescriptionKey,
    "Developer metadata keeps the description key");
Equal("Namae_DevCategory_General", metadata.CategoryKey,
    "Developer metadata keeps the category key");
Equal("True", (metadata.SourceMembers.Count == 1
    && object.ReferenceEquals(sourceMethod, metadata.SourceMembers[0])).ToString(),
    "Developer metadata keeps the source member");

Equal("Third-party action without a bundled description",
    DeveloperTooltipPolicy.Select("Third-party action without a bundled description", null,
        actionRow: true, truncated: false),
    "Developer action label fallback does not depend on overflow detection");
Equal(null,
    DeveloperTooltipPolicy.Select("Ordinary label", null,
        actionRow: false, truncated: false),
    "Ordinary label without overflow has no redundant tooltip");
Equal("Clipped ordinary label",
    DeveloperTooltipPolicy.Select("Clipped ordinary label", null,
        actionRow: false, truncated: true),
    "Clipped ordinary label uses the full label");
Equal("Clipped action label\n\nAction description",
    DeveloperTooltipPolicy.Select("Clipped action label", "Action description",
        actionRow: true, truncated: true),
    "Clipped action combines the full label and description");
Equal("Action description",
    DeveloperTooltipPolicy.Select("Visible action label", "Action description",
        actionRow: true, truncated: false),
    "Visible action does not repeat its label");

Equal("True",
    DeveloperSearchPolicy.Matches("襲撃", "襲撃を実行", "Execute raid",
        "指定した条件で襲撃を発生させます。").ToString(),
    "Developer search matches translated tooltip description");
Equal("True",
    DeveloperSearchPolicy.Matches("RAID", "襲撃を実行", "Execute raid",
        "指定した条件で襲撃を発生させます。").ToString(),
    "Developer search matches original English label case-insensitively");
Equal("False",
    DeveloperSearchPolicy.Matches("weather", "襲撃を実行", "Execute raid",
        "指定した条件で襲撃を発生させます。").ToString(),
    "Developer search rejects unrelated text");

Equal("\"comma,quote\"\"\"",
    CsvField.Quote("comma,quote\""),
    "CSV fields quote commas and quotes");
Equal("\"line break value\"",
    CsvField.Quote("line\nbreak\rvalue"),
    "CSV fields flatten line breaks");

var sourceCache = new DeveloperTooltipSourceCache();
var firstIcon = new object();
var secondIcon = new object();
int sourceResolutionCount = 0;
int keyResolutionCount = 0;
System.Reflection.MethodInfo ResolveSource()
{
    sourceResolutionCount++;
    return typeof(DeveloperKeyFixture).GetMethod(nameof(DeveloperKeyFixture.Output));
}
string ResolveKey(string tooltip, System.Reflection.MethodInfo source)
{
    keyResolutionCount++;
    return tooltip + ":" + source.Name;
}
sourceCache.Resolve(0, "Shared tooltip", firstIcon, null, null,
    ResolveSource, ResolveKey, out bool firstAdded);
sourceCache.Resolve(0, "Shared tooltip", firstIcon, null, null,
    ResolveSource, ResolveKey, out bool secondAdded);
Equal("1", sourceResolutionCount.ToString(CultureInfo.InvariantCulture),
    "Developer tooltip source is resolved once per toolbar identity");
Equal("1", keyResolutionCount.ToString(CultureInfo.InvariantCulture),
    "Developer tooltip key is resolved once per toolbar identity");
Equal("True:False", firstAdded + ":" + secondAdded,
    "Developer tooltip observation is registered once per toolbar identity");
sourceCache.Resolve(1, "Shared tooltip", firstIcon, null, null,
    ResolveSource, ResolveKey, out _);
sourceCache.Resolve(0, "Shared tooltip", secondIcon, null, null,
    ResolveSource, ResolveKey, out _);
Equal("3", sourceResolutionCount.ToString(CultureInfo.InvariantCulture),
    "Developer tooltip source keeps slots and icons separate");
sourceCache.Resolve(2, "Known tooltip", firstIcon,
    typeof(DeveloperKeyFixture).GetMethod(nameof(DeveloperKeyFixture.Output)), "KnownKey",
    ResolveSource, ResolveKey, out _);
Equal("3:3", sourceResolutionCount + ":" + keyResolutionCount,
    "Known developer tooltips bypass source and key resolution");

var hotPathCache = new DeveloperTooltipSourceCache();
Func<System.Reflection.MethodInfo> hotPathSourceResolver = ResolveSource;
Func<string, System.Reflection.MethodInfo, string> hotPathKeyResolver = ResolveKey;
hotPathCache.Resolve(0, "Repeated tooltip", firstIcon, null, null,
    hotPathSourceResolver, hotPathKeyResolver, out _);
var stopwatch = new System.Diagnostics.Stopwatch();
long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
stopwatch.Start();
for (int i = 0; i < 60000; i++)
{
    hotPathCache.Resolve(0, "Repeated tooltip", firstIcon, null, null,
        hotPathSourceResolver, hotPathKeyResolver, out _);
}
stopwatch.Stop();
long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
Console.WriteLine($"Developer tooltip cache hits: 60000 calls, {allocatedBytes} bytes, "
    + $"{stopwatch.Elapsed.TotalMilliseconds:F3} ms.");

Console.WriteLine("Namae tests passed.");

public static class DeveloperKeyFixture
{
    public static bool enabled;
    public static void Output() { }
}
