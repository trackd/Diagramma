using System.Buffers;
using System.Buffers.Text;
using System.IO.Pipelines;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace Diagramma.AspNetCore;

/// <summary>
/// The response of <see cref="DiagramResultExtensions"/>: the picture, 304 when the client has it already, or 422 with problem details when the diagram
/// can't be drawn.
/// </summary>
/// <remarks>
/// The picture is drawn whole before anything is sent, so a diagram that turns out too large still gets a proper answer.
/// Drawing stops when the client goes away. <c>Cache-Control</c> and <c>Content-Security-Policy</c> stay as the app has set them.
/// </remarks>
public sealed class DiagramHttpResult : IResult, IEndpointMetadataProvider {
    private const string Svg = "image/svg+xml", Png = "image/png", ProblemJson = "application/problem+json";

    // Strict's own limit is 64 MB of memory for one request.
    private static readonly SecurityProfile s_text = SecurityProfile.Strict with { MaxRasterPixels = 4_194_304 };

    // The program wrote the text of a builder, so its length says nothing about a stranger.
    private static readonly SecurityProfile s_built = s_text with { MaxSourceLength = 0 };

    private readonly string _source;
    private readonly DiagramFormat? _format;
    private readonly DiagramTheme? _theme;
    private readonly float? _width;
    private readonly float _scale;
    private readonly PixelLayoutOptions _layout;

    internal DiagramHttpResult(string source, bool isBuilt, DiagramFormat? format, DiagramTheme? theme, float? width, float scale, PixelLayoutOptions? layout) {
        if (width is { } pixels && !(pixels > 0 && float.IsFinite(pixels)))
            throw new ArgumentOutOfRangeException(nameof(width), width, "The width is a positive number of pixels.");
        if (scale is not (> 0 and <= 8))
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "The scale is a number above 0 and at most 8.");
        _source = source;
        _format = format;
        _theme = theme;
        _width = width;
        _scale = scale;
        layout ??= new();
        _layout = layout.Security is null ? layout with { Security = isBuilt ? s_built : s_text } : layout;
    }

    /// <summary>Writes the response. ASP.NET Core calls it.</summary>
    /// <param name="httpContext">The request to answer.</param>
    public async Task ExecuteAsync(HttpContext httpContext) {
        ArgumentNullException.ThrowIfNull(httpContext);
        HttpRequest request = httpContext.Request;
        HttpResponse response = httpContext.Response;
        CancellationToken stop = httpContext.RequestAborted;
        DiagramFormat format = _format ?? Preferred(request.Headers.Accept);
        if (_format is null)
            response.Headers.Append(HeaderNames.Vary, HeaderNames.Accept);

        using var picture = new PooledBytes();
        MermaidException? mistake = null;
        try {
            if (format == DiagramFormat.Png)
                MermaidDiagram.WritePng(_source, picture, _theme, _width, _scale, _layout, stop);
            else
                MermaidDiagram.WriteSvg(_source, picture, _theme, _width, _layout, stop);
        }
        catch (MermaidException exception) {
            mistake = exception;
        }
        if (mistake is not null) {
            await Refuse(httpContext, mistake).ConfigureAwait(false);
            return;
        }

        IHeaderDictionary headers = response.Headers;
        string tag = Tag(picture);
        headers.ETag = tag;
        if (StringValues.IsNullOrEmpty(headers.CacheControl))
            headers.CacheControl = "no-cache";
        headers.XContentTypeOptions = "nosniff";
        // An SVG at an address of its own is a document: nothing in it runs or loads.
        if (format == DiagramFormat.Svg && StringValues.IsNullOrEmpty(headers.ContentSecurityPolicy))
            headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; img-src data:";

        bool isHead = HttpMethods.IsHead(request.Method);
        if ((isHead || HttpMethods.IsGet(request.Method)) && response.StatusCode == StatusCodes.Status200OK && Has(request.Headers.IfNoneMatch, tag)) {
            response.StatusCode = StatusCodes.Status304NotModified;
            return;
        }
        response.ContentType = format == DiagramFormat.Png ? Png : Svg;
        response.ContentLength = picture.Length;
        if (isHead)
            return;
        for (int i = 0; i < picture.Count; i++) {
            FlushResult sent = await response.BodyWriter.WriteAsync(picture[i], stop).ConfigureAwait(false);
            if (sent.IsCompleted || sent.IsCanceled)
                return;
        }
    }

    /// <summary>PNG only when the client asks for it with more weight than for SVG.</summary>
    private static DiagramFormat Preferred(StringValues accept) =>
        !StringValues.IsNullOrEmpty(accept) && MediaTypeHeaderValue.TryParseList(accept, out IList<MediaTypeHeaderValue>? types) && Weight(types, Png) > Weight(types, Svg)
            ? DiagramFormat.Png : DiagramFormat.Svg;

    /// <summary>The weight of the entry that names <paramref name="type"/> most closely: itself, then <c>image/*</c>, then <c>*/*</c>.</summary>
    private static double Weight(IList<MediaTypeHeaderValue> accept, string type) {
        (int closest, double weight) = (0, 0);
        for (int i = 0; i < accept.Count; i++) {
            StringSegment name = accept[i].MediaType;
            int close = name.Equals(type, StringComparison.OrdinalIgnoreCase) ? 3 : name.Equals("image/*", StringComparison.OrdinalIgnoreCase) ? 2 : name.Equals("*/*", StringComparison.Ordinal) ? 1 : 0;
            if (close > closest)
                (closest, weight) = (close, accept[i].Quality ?? 1);
        }
        return weight;
    }

    /// <summary>A tag of the bytes themselves, so that it changes with all that changes the picture: a theme, an icon, the date of a Gantt chart, a new version.</summary>
    private static string Tag(PooledBytes picture) {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        for (int i = 0; i < picture.Count; i++)
            hash.AppendData(picture[i].Span);
        return string.Create(24, hash, static (tag, hash) => {
            Span<byte> bytes = stackalloc byte[SHA256.HashSizeInBytes];
            hash.GetHashAndReset(bytes);
            tag[0] = tag[^1] = '"';
            Base64Url.EncodeToChars(bytes[..16], tag[1..^1]);
        });
    }

    private static bool Has(StringValues known, string tag) {
        if (StringValues.IsNullOrEmpty(known) || !EntityTagHeaderValue.TryParseList(known, out IList<EntityTagHeaderValue>? tags))
            return false;
        foreach (EntityTagHeaderValue one in tags) {
            // A server that compresses the answer makes the tag a weak one.
            if (one.Tag.Equals(tag, StringComparison.Ordinal) || one.Equals(EntityTagHeaderValue.Any))
                return true;
        }
        return false;
    }

    /// <summary>Problem details as the app writes them, or else our own: .NET's need a JSON setting in an app of native code.</summary>
    private static async Task Refuse(HttpContext context, MermaidException mistake) {
        HttpResponse response = context.Response;
        response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        // The other codes are about the text as a whole, such as its length.
        bool hasPlace = mistake.Code is "SYNTAX" or "SEMANTIC";
        if (context.RequestServices?.GetService<IProblemDetailsService>() is { } service) {
            var problem = new ProblemDetails { Status = response.StatusCode, Detail = mistake.ShortMessage };
            problem.Extensions["code"] = mistake.Code;
            if (hasPlace) {
                problem.Extensions["line"] = mistake.Line;
                problem.Extensions["column"] = mistake.Column;
            }
            if (await service.TryWriteAsync(new() { HttpContext = context, ProblemDetails = problem }).ConfigureAwait(false))
                return;
        }
        response.ContentType = ProblemJson;
        var json = new Utf8JsonWriter(response.BodyWriter);
        await using (json.ConfigureAwait(false)) {
            json.WriteStartObject();
            json.WriteString("type"u8, "https://tools.ietf.org/html/rfc4918#section-11.2"u8);
            json.WriteString("title"u8, "Unprocessable Entity"u8);
            json.WriteNumber("status"u8, response.StatusCode);
            json.WriteString("detail"u8, mistake.ShortMessage);
            json.WriteString("code"u8, mistake.Code);
            if (hasPlace) {
                json.WriteNumber("line"u8, mistake.Line);
                json.WriteNumber("column"u8, mistake.Column);
            }
            json.WriteEndObject();
        }
        await response.BodyWriter.FlushAsync(context.RequestAborted).ConfigureAwait(false);
    }

    /// <summary>Tells the description of the API which answers there are.</summary>
    static void IEndpointMetadataProvider.PopulateMetadata(MethodInfo method, EndpointBuilder builder) {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Metadata.Add(new ProducesResponseTypeMetadata(StatusCodes.Status200OK, typeof(Stream), [Svg, Png]));
        builder.Metadata.Add(new ProducesResponseTypeMetadata(StatusCodes.Status304NotModified));
        builder.Metadata.Add(new ProducesResponseTypeMetadata(StatusCodes.Status422UnprocessableEntity, typeof(ProblemDetails), [ProblemJson]));
    }
}
