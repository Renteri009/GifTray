using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

public class GifItem
{
    public string Title, Preview, Url;
}

public static class Catalog
{
    public static string ApiKey = Environment.GetEnvironmentVariable("KLIPY_API_KEY") ?? "";
    const int MaxResults = 24;
    const int MaxPage = 6 * 1024 * 1024;

    static string Read(string url)
    {
        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
        req.AllowAutoRedirect = false;
        req.Timeout = 12000;
        req.ReadWriteTimeout = 12000;
        req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) GifPicker/1.0";
        req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
        try
        {
            using (HttpWebResponse response = (HttpWebResponse)req.GetResponse())
            using (Stream stream = response.GetResponseStream())
            using (MemoryStream buffer = new MemoryStream())
            {
                if (response.StatusCode != HttpStatusCode.OK)
                    throw new InvalidDataException("Нужна прямая ссылка без перенаправления.");
                byte[] bytes = new byte[16384];
                int n;
                while ((n = stream.Read(bytes, 0, bytes.Length)) > 0)
                {
                    if (buffer.Length + n > MaxPage)
                        throw new InvalidDataException("Слишком большой ответ каталога.");
                    buffer.Write(bytes, 0, n);
                }
                return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
            }
        }
        catch (WebException ex)
        {
            using (HttpWebResponse error = ex.Response as HttpWebResponse)
            {
                if (error == null) throw new IOException("Нет соединения с " + req.RequestUri.Host + ".");
                int code = (int)error.StatusCode;
                if (code == 429) throw new IOException("Лимит запросов. Повторите позже.");
                if ((code == 401 || code == 403) && req.RequestUri.Host == "api.klipy.com")
                    throw new IOException("Проверьте ключ KLIPY и его права.");
                throw new IOException(req.RequestUri.Host + " • HTTP " + code);
            }
        }
    }

    static bool Https(string value, out Uri u)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out u) && u.Scheme == "https"
            && u.IsDefaultPort && u.UserInfo.Length == 0 && u.HostNameType == UriHostNameType.Dns;
    }

    public static bool IsMediaUrl(string value)
    {
        Uri u;
        if (!Https(value, out u)) return false;
        string host = u.IdnHost.ToLowerInvariant();
        return host == "cdn.discordapp.com" || host == "media.discordapp.net"
            || host == "images-ext-1.discordapp.net" || host == "images-ext-2.discordapp.net"
            || host.EndsWith(".klipy.com", StringComparison.Ordinal)
            || host.EndsWith(".klipy.co", StringComparison.Ordinal)
            || Regex.IsMatch(host, @"^(?:media[0-9]*|c)\.tenor\.com$")
            || Regex.IsMatch(host, @"^(?:media[0-9]*|i)\.giphy\.com$");
    }

    static string Decode(string html)
    {
        return WebUtility.HtmlDecode(html.Replace(@"\/", "/").Replace(@"\u002F", "/")
            .Replace(@"\u002f", "/").Replace(@"\u0026", "&").Replace(@"\u003A", ":"));
    }

    static string Normalize(string value)
    {
        const string prefix = "https://media1.tenor.com/m/";
        return value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? "https://media.tenor.com/" + value.Substring(prefix.Length) : value;
    }

    static GifItem Item(string url, string title)
    {
        string normalized = Normalize(url);
        return new GifItem { Title = title, Url = normalized, Preview = normalized };
    }

    static readonly Regex DirectGif = new Regex(
        @"https://[a-z0-9.-]+/[^\s""'<>\\?#]{1,1024}?\.gif\b(?:\?[^\s""'<>\\]{1,2048})?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    public static GifItem FromPage(string url)
    {
        url = (url ?? "").Trim();
        Uri u;
        if (Https(url, out u))
        {
            if (IsMediaUrl(url) && u.AbsolutePath.EndsWith(".gif", StringComparison.OrdinalIgnoreCase))
                return Item(url, Path.GetFileNameWithoutExtension(u.AbsolutePath));
            if (Regex.IsMatch(u.IdnHost, @"^(?:www\.)?(?:tenor|klipy)\.com$")
                && Regex.IsMatch(u.AbsolutePath, @"^/(?:[a-zA-Z-]{2,10}/)?(?:view|gifs?)/[^/]+/?$"))
            {
                string html = Decode(Read(u.GetLeftPart(UriPartial.Path)));
                foreach (string attr in new [] { "og:image", "twitter:image", "contentUrl" })
                {
                    foreach (Match tag in Regex.Matches(html, @"<(?:meta|link)\b[^>]{1,8192}>", RegexOptions.IgnoreCase))
                    {
                        if (tag.Value.IndexOf(attr, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        Match media = DirectGif.Match(tag.Value);
                        if (media.Success && IsMediaUrl(media.Value))
                            return Item(media.Value, u.Segments[u.Segments.Length - 1]);
                    }
                }
                foreach (Match m in Regex.Matches(html, @"""contentUrl""\s*:\s*""([^""]{1,2048})"""))
                {
                    string gif = m.Groups[1].Value;
                    if (IsMediaUrl(gif) && new Uri(gif).AbsolutePath.EndsWith(".gif", StringComparison.OrdinalIgnoreCase))
                        return Item(gif, u.Segments[u.Segments.Length - 1]);
                }
                throw new InvalidDataException("На странице нет прямой GIF. Скопируйте адрес самой картинки.");
            }
        }
        throw new ArgumentException("Нужна страница GIF в KLIPY или Tenor либо ссылка на .gif из Discord, KLIPY, GIPHY или Tenor.");
    }

    static object Field(object obj, string name)
    {
        object result;
        Dictionary<string, object> dict = obj as Dictionary<string, object>;
        return dict != null && dict.TryGetValue(name, out result) ? result : null;
    }

    static string Media(object formats, string name)
    {
        string value = Field(Field(formats, name), "url") as string;
        return IsMediaUrl(value) ? value : null;
    }

    internal static List<GifItem> ParseKlipy(string json)
    {
        var result = new List<GifItem>();
        object root = new JavaScriptSerializer { MaxJsonLength = MaxPage }.DeserializeObject(json);
        object[] rows = Field(root, "results") as object[];
        if (rows == null) throw new InvalidDataException("KLIPY не вернул список GIF. Проверьте ключ.");
        foreach (object row in rows)
        {
            object formats = Field(row, "media_formats");
            string full = Media(formats, "gif");
            string small = Media(formats, "tinygif");
            if (full == null && small == null) continue;
            string description = Field(row, "content_description") as string;
            result.Add(new GifItem { Title = !String.IsNullOrWhiteSpace(description) ? description :
                (Field(row, "title") as string ?? "GIF"), Preview = small ?? full, Url = full ?? small });
            if (result.Count >= MaxResults) break;
        }
        return result;
    }

    // Public Tenor search pages are a best-effort fallback. Their HTML may change.
    // Public CDN codes: https://wiki.archiveteam.org/index.php/Tenor#Media
    static readonly Regex TenorAsset = new Regex(
        @"https://(?:media[0-9]*|c)\.tenor\.com/(?:m/)?(?<id>[a-zA-Z0-9_-]{1,128})/(?<slug>[^/\s""'<>\\?#]{1,1024}?)\.(?<ext>gif|webp|png|mp4|webm)\b",
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    internal static List<GifItem> ParseTenor(string html)
    {
        var result = new List<GifItem>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match match in TenorAsset.Matches(Decode(html)))
        {
            string id = match.Groups["id"].Value;
            string name = match.Groups["slug"].Value;
            string title = Uri.UnescapeDataString(name).Replace('-', ' ');
            bool known = Regex.IsMatch(id, @"^.+AAA(?:A[DCedMSx1-5]|P[ow12s34])$");
            if (known) id = id.Substring(0, id.Length - 2);
            else if (match.Groups["ext"].Value != "gif") continue;
            if (!seen.Add(id)) continue;
            if (known)
            {
                string prefix = "https://media.tenor.com/" + id;
                result.Add(new GifItem { Title = title, Url = prefix + "AC/" + name + ".gif",
                    Preview = prefix + "AM/" + name + ".gif" });
            }
            else result.Add(Item(match.Value, title));
            if (result.Count >= MaxResults) break;
        }
        return result;
    }

    public static List<GifItem> Search(string query)
    {
        query = (query ?? "").Trim();
        if (query.Length > 250) throw new ArgumentException("Запрос длиннее 250 символов.");
        string key = (ApiKey ?? "").Trim();
        if (key.Length == 0)
        {
            string term = query.Length == 0 ? "reactions" : Regex.Replace(query, @"\s+", "-");
            return ParseTenor(Read("https://tenor.com/search/" + Uri.EscapeDataString(term) + "-gifs"));
        }
        string endpoint = query.Length == 0 ? "featured?" : "search?q=" + Uri.EscapeDataString(query) + "&";
        return ParseKlipy(Read("https://api.klipy.com/v2/" + endpoint + "key=" + Uri.EscapeDataString(key)
            + "&media_filter=gif,tinygif&locale=ru_RU&contentfilter=medium&limit=" + MaxResults));
    }
}
