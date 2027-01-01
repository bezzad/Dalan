using System.Text.Json;
using Dalan.Relay.ClientApi;
using Dalan.Relay.Contracts;
using Dalan.Relay.Files;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace Dalan.Relay.BotApi;

/// <summary>The door for bots: Dalan's own Bot API, a thin HTTP layer over <see cref="IBotGateway"/>. The Telegram adapter is a separate plugin.</summary>
internal static class BotApiEndpoints
{
    public static void MapBotApi(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/v1").AddEndpointFilter<BotApiFilter>();
        api.MapGet("/updates", GetUpdatesAsync);
        api.MapPost("/messages", SendMessageAsync);
        api.MapMethods("/messages/{userId:long}/{messageId:long}", ["PATCH"], EditMessageAsync);
        api.MapDelete("/messages/{userId:long}/{messageId:long}", DeleteMessageAsync);
        api.MapPut("/chats/{userId:long}/pin", PinAsync);
        api.MapDelete("/chats/{userId:long}/pin", UnpinAsync);
        api.MapPost("/chats/{userId:long}/action", ActionAsync);
        api.MapPost("/callbacks/{id}/answer", AnswerAsync);
        api.MapPut("/commands", SetCommandsAsync);
        api.MapGet("/commands", GetCommandsAsync);
        api.MapGet("/files/{fileId}", GetFileAsync);
    }

    private static async Task<IResult> GetUpdatesAsync(HttpContext http, IBotGateway gateway, IOptionsMonitor<RelayOptions> options)
    {
        if (PollRequest.Parse(http.Request.Query, options.CurrentValue, out var error) is not { } poll)
            return ApiJson.BadRequest(error);

        var updates = await gateway.GetUpdatesAsync(
            BotApiFilter.BotId(http), poll.Offset, poll.Limit, (long)poll.Timeout.TotalSeconds, http.RequestAborted);

        return updates is null
            ? ApiJson.Error(StatusCodes.Status409Conflict, "conflict",
                "A newer get-updates call with the same token replaced this one. Run only one copy of the bot.")
            : ApiJson.Ok(new UpdatesResponse(updates.Select(UpdateJson.Of)));
    }

    /// <summary>REL-08, REL-17, REL-20, REL-27: JSON, or multipart/form-data with the part "file".</summary>
    private static async Task<IResult> SendMessageAsync(
        HttpContext http, IBotGateway gateway, FileStore files, IOptionsMonitor<RelayOptions> options)
    {
        SendMessageRequest? request;
        IFormFile? upload = null;
        if (http.Request.HasFormContentType)
        {
            AllowFileUpload(http, files);
            try
            {
                var form = await http.Request.ReadFormAsync(http.RequestAborted);
                upload = form.Files["file"];
                request = ReadForm(form);
            }
            catch (InvalidDataException exception)
            {
                return ApiJson.BadRequest($"The form cannot be read: {exception.Message}");
            }
        }
        else
        {
            request = await ApiJson.ReadAsync<SendMessageRequest>(http);
        }

        if (request is not { UserId: { } userId })
        {
            return ApiJson.BadRequest(
                """Send JSON like {"user_id": 1, "text": "hello"}, or a multipart form with user_id, text and the part "file".""");
        }

        if (!TryKind(request.Kind, out var kind)) return ApiJson.BadRequest("'kind' must be photo, document, audio, voice or video.");

        if (ReadReplyKeyboard(request, out var replyKeyboard, out var replyOptions) is { } keyboardProblem)
            return ApiJson.BadRequest(keyboardProblem + ".");
        if (ReadButtons(request.InlineKeyboard, request.Icons, out var inlineKeyboard, out var icons) is { } problem) return ApiJson.BadRequest(problem + ".");

        await using var content = upload?.OpenReadStream();
        var file = content is not null ? new NewFile(kind, content, upload!.FileName, upload.ContentType, Duration: request.Duration)
            : request.FileId is { } fileId ? new NewFile(kind, FileId: fileId, Duration: request.Duration)
            : null;
        if (file is null && request.Text is null) return ApiJson.BadRequest("Send a 'text', a 'file' or a 'file_id'.");

        var (error, message) = await gateway.SendAsync(
            BotApiFilter.BotId(http),
            userId,
            new OutgoingMessage(
                request.Text ?? "", replyKeyboard, inlineKeyboard, file, replyOptions,
                EntityJson.ToEntities(request.Entities), request.ReplyTo, Icons: icons),
            http.RequestAborted);
        return error == BotError.None ? ApiJson.Ok(SentMessageJson.Of(message!)) : await ErrorOfAsync(error, http, gateway, userId, options.CurrentValue);
    }

    /// <summary>REL-23.</summary>
    private static async Task<IResult> EditMessageAsync(
        long userId, long messageId, HttpContext http, IBotGateway gateway, IOptionsMonitor<RelayOptions> options)
    {
        if (await ApiJson.ReadAsync<EditMessageRequest>(http) is not { } request)
            return ApiJson.BadRequest("""Send JSON like {"text": "new text", "inline_keyboard": [...]}.""");

        if (ReadButtons(request.InlineKeyboard, request.Icons, out var inlineKeyboard, out var icons) is { } problem) return ApiJson.BadRequest(problem + ".");

        var edit = new MessageEdit(request.Text, EntityJson.ToEntities(request.Entities), inlineKeyboard, Icons: icons);
        var (error, message) = await gateway.EditAsync(BotApiFilter.BotId(http), userId, messageId, edit, http.RequestAborted);
        return error == BotError.None ? ApiJson.Ok(SentMessageJson.Of(message!)) : await ErrorOfAsync(error, http, gateway, userId, options.CurrentValue);
    }

    /// <summary>REL-24.</summary>
    private static async Task<IResult> DeleteMessageAsync(
        long userId, long messageId, HttpContext http, IBotGateway gateway, IOptionsMonitor<RelayOptions> options) =>
        await DoneAsync(await gateway.DeleteAsync(BotApiFilter.BotId(http), userId, messageId, http.RequestAborted), http, gateway, userId, options);

    /// <summary>REL-25.</summary>
    private static async Task<IResult> PinAsync(long userId, HttpContext http, IBotGateway gateway, IOptionsMonitor<RelayOptions> options)
    {
        if (await ApiJson.ReadAsync<PinRequest>(http) is not { MessageId: { } messageId })
            return ApiJson.BadRequest("""Send JSON like {"message_id": 2}.""");

        return await DoneAsync(await gateway.PinAsync(BotApiFilter.BotId(http), userId, messageId, http.RequestAborted), http, gateway, userId, options);
    }

    private static async Task<IResult> UnpinAsync(long userId, HttpContext http, IBotGateway gateway, IOptionsMonitor<RelayOptions> options) =>
        await DoneAsync(await gateway.UnpinAsync(BotApiFilter.BotId(http), userId, http.RequestAborted), http, gateway, userId, options);

    /// <summary>REL-62.</summary>
    private static async Task<IResult> ActionAsync(long userId, HttpContext http, IBotGateway gateway, IOptionsMonitor<RelayOptions> options)
    {
        if (await ApiJson.ReadAsync<ActionRequest>(http) is not { Action: { } action })
            return ApiJson.BadRequest("""Send JSON like {"action": "typing"}.""");

        return await DoneAsync(await gateway.SendChatActionAsync(BotApiFilter.BotId(http), userId, action, http.RequestAborted), http, gateway, userId, options);
    }

    /// <summary>REL-22. An empty body is fine: the answer then has no text.</summary>
    private static async Task<IResult> AnswerAsync(string id, HttpContext http, IBotGateway gateway, IOptionsMonitor<RelayOptions> options)
    {
        var request = http.Request.ContentLength is null or 0 ? new AnswerRequest(null, null) : await ApiJson.ReadAsync<AnswerRequest>(http);
        if (request is null) return ApiJson.BadRequest("""Send JSON like {"text": "Saved", "show_alert": false}, or no body.""");

        return Done(await gateway.AnswerCallbackAsync(
            BotApiFilter.BotId(http), id, request.Text, request.ShowAlert ?? false, http.RequestAborted), options);
    }

    /// <summary>REL-26.</summary>
    private static async Task<IResult> SetCommandsAsync(HttpContext http, IBotGateway gateway, IOptionsMonitor<RelayOptions> options)
    {
        if (await ApiJson.ReadAsync<CommandsRequest>(http) is not { Commands: { } commands })
            return ApiJson.BadRequest("""Send JSON like {"commands": [{"command": "start", "description": "Start"}]}.""");

        return Done(await gateway.SetCommandsAsync(
            BotApiFilter.BotId(http), commands.ConvertAll(c => new BotCommand(c?.Command!, c?.Description!)), http.RequestAborted), options);
    }

    private static async Task<IResult> GetCommandsAsync(HttpContext http, IBotGateway gateway) =>
        ApiJson.Ok(new CommandsJson((await gateway.GetCommandsAsync(BotApiFilter.BotId(http), http.RequestAborted))
            .Select(c => new CommandJson(c.Command, c.Description))));

    /// <summary>REL-29.</summary>
    private static async Task<IResult> GetFileAsync(string fileId, HttpContext http, IBotGateway gateway)
    {
        var botId = BotApiFilter.BotId(http);
        if (await gateway.GetFileAsync(botId, fileId, http.RequestAborted) is { } file
            && await gateway.OpenFileAsync(botId, fileId, http.RequestAborted) is { } content)
        {
            return FileResponse.Of(http, file, content);
        }

        return FileNotFound();
    }

    /// <summary>The body may be as big as one file, plus a little for the other fields.</summary>
    public static void AllowFileUpload(HttpContext http, FileStore files)
    {
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
            limit.MaxRequestBodySize = files.MaxBytes + (1024 * 1024);
    }

    private static SendMessageRequest? ReadForm(IFormCollection form)
    {
        try
        {
            return new SendMessageRequest(
                long.TryParse(form["user_id"], out var userId) ? userId : null,
                form.TryGetValue("text", out var text) ? text.ToString() : null,
                Json<List<List<JsonElement>>>(form["reply_keyboard"]),
                Json<List<List<InlineButtonRequest>>>(form["inline_keyboard"]),
                form.TryGetValue("file_id", out var fileId) ? fileId.ToString() : null,
                form.TryGetValue("kind", out var kind) ? kind.ToString() : null,
                Flag(form["reply_keyboard_persistent"]),
                Flag(form["reply_keyboard_resize"]),
                Flag(form["reply_keyboard_one_time"]),
                int.TryParse(form["duration"], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var duration) ? duration : null,
                Json<List<EntityJson>>(form["entities"]),
                long.TryParse(form["reply_to"], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var replyTo) ? replyTo : null,
                FormIcons(form["icons"]));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>REL-82: in a form "icons" is JSON in a text. Another text stays a text, so the error names the field.</summary>
    private static JsonElement FormIcons(string? value)
    {
        if (string.IsNullOrEmpty(value)) return default;
        try
        {
            return JsonSerializer.Deserialize<JsonElement>(value);
        }
        catch (JsonException)
        {
            return JsonSerializer.SerializeToElement(value);
        }
    }

    private static bool? Flag(string? value) => string.IsNullOrEmpty(value) ? null : string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>REL-17: a button is a text or an object with "text" and an optional "style" and icon. Returns what is wrong, or null.</summary>
    private static string? ReadReplyKeyboard(SendMessageRequest request, out List<List<string>>? rows, out KeyboardOptions? options)
    {
        const string Problem = """'reply_keyboard' must be rows of buttons; a button is a text or {"text": "Yes", "style": "success"}""";
        rows = null;
        options = null;
        if (request.ReplyKeyboard is not { } given) return null;

        var styles = new List<List<string?>>();
        rows = [];
        var icons = new List<List<string?>>();
        var only = new List<List<bool>>();
        var anyStyle = false;
        foreach (var row in given)
        {
            if (row is null)
            {
                // Not a list of buttons: the core refuses it as a bad keyboard (REL-17).
                rows.Add(null!);
                styles.Add(null!);
                continue;
            }

            var texts = new List<string>();
            var rowStyles = new List<string?>();
            var rowIcons = new List<string?>();
            var rowOnly = new List<bool>();
            foreach (var button in row)
            {
                string? text, style = null, icon = null;
                var iconOnly = false;
                if (button.ValueKind is JsonValueKind.String or JsonValueKind.Null) text = button.GetString();
                else if (button.ValueKind == JsonValueKind.Object
                    && button.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String)
                {
                    text = t.GetString();
                    button.TryGetProperty("icon", out var givenIcon);
                    button.TryGetProperty("icon_only", out var givenOnly);
                    if (IconFields.ReadButton(givenIcon, givenOnly, out icon, out iconOnly) is { } iconProblem) return iconProblem;
                    if (button.TryGetProperty("style", out var s) && s.ValueKind != JsonValueKind.Null)
                    {
                        if (s.ValueKind != JsonValueKind.String) return Problem;
                        style = s.GetString();
                    }
                }
                else return Problem;

                texts.Add(text!);
                rowStyles.Add(style);
                rowIcons.Add(icon);
                rowOnly.Add(iconOnly);
                anyStyle |= style is not null;
            }

            rows.Add(texts);
            styles.Add(rowStyles);
            icons.Add(rowIcons);
            only.Add(rowOnly);
        }

        options = new KeyboardOptions(
            request.ReplyKeyboardPersistent ?? false, request.ReplyKeyboardResize ?? false, request.ReplyKeyboardOneTime ?? false,
            anyStyle ? styles : null, icons, only);
        return null;
    }

    private static T? Json<T>(string? value) where T : class =>
        string.IsNullOrEmpty(value) ? null : JsonSerializer.Deserialize<T>(value, ApiJson.Options);

    private static bool TryKind(string? text, out FileKind kind)
    {
        kind = FileKind.Document;
        return text is null || (Enum.TryParse(text, ignoreCase: true, out kind) && !int.TryParse(text, out _));
    }

    /// <summary>REL-20, and the "icons" of both keyboards (REL-82). A missing row or button stays null, for the core to refuse. Returns what is wrong with an icon field, or null.</summary>
    private static string? ReadButtons(
        List<List<InlineButtonRequest>>? given, JsonElement givenIcons, out List<List<InlineButton>>? rows, out Dictionary<string, string>? icons)
    {
        var problem = IconFields.ReadMap(givenIcons, out icons);
        rows = given?.ConvertAll(row => row?.ConvertAll(button =>
        {
            if (button is null) return null!;
            var iconProblem = IconFields.ReadButton(button.Icon, button.IconOnly, out var icon, out var only);
            problem ??= iconProblem;
            return new InlineButton(button.Text, button.CallbackData, button.Url, button.Style, button.SwitchQuery, icon, only);
        })!);
        return problem;
    }

    private static IResult Done(BotError error, IOptionsMonitor<RelayOptions> options) =>
        error == BotError.None ? ApiJson.Ok(true) : ErrorOf(error, options.CurrentValue);

    /// <summary>REL-56: like <see cref="ErrorOf"/>, and a moved chat names the user id it has now.</summary>
    private static async Task<IResult> ErrorOfAsync(BotError error, HttpContext http, IBotGateway gateway, long userId, RelayOptions options) =>
        error == BotError.ChatMoved && await gateway.MovedToAsync(BotApiFilter.BotId(http), userId, http.RequestAborted) is { } to
            ? ApiJson.Error(StatusCodes.Status400BadRequest, "chat_moved",
                $"This user's account was merged into user {to}. Write to user_id {to} from now on.", toUserId: to)
            : ErrorOf(error, options);

    private static async Task<IResult> DoneAsync(BotError error, HttpContext http, IBotGateway gateway, long userId, IOptionsMonitor<RelayOptions> options) =>
        error == BotError.None ? ApiJson.Ok(true) : await ErrorOfAsync(error, http, gateway, userId, options.CurrentValue);

    private static IResult FileNotFound() => ApiJson.Error(StatusCodes.Status404NotFound, "file_not_found",
        "There is no file with this id for this bot, or it expired. A file is kept for a limited time.");

    /// <summary>REL-11: one stable code and a message that says how to fix it, for every refusal of the gateway.</summary>
    private static IResult ErrorOf(BotError error, RelayOptions options) => error switch
    {
        BotError.TextEmpty => ApiJson.Error(StatusCodes.Status400BadRequest, "text_empty",
            "'text' is empty. Send at least one character."),
        BotError.TextTooLong => ApiJson.Error(StatusCodes.Status400BadRequest, "text_too_long",
            $"The text is too long: at most {options.MaxTextLength} characters for a message, {options.MaxCaptionLength} " +
            $"for a file caption, {options.MaxCallbackAnswerLength} for a button answer."),
        BotError.BadKeyboard => ApiJson.Error(StatusCodes.Status400BadRequest, "bad_keyboard",
            $"A keyboard must be rows of buttons: at most {options.MaxKeyboardButtons} buttons, each text 1 to " +
            $"{options.MaxButtonTextLength} characters, and an optional 'style' of success, danger or primary. An inline button needs exactly one of 'callback_data' " +
            $"(1 to {options.MaxCallbackDataBytes} bytes), 'url' (http or https) or 'switch_query' (text put in the user's input)."),
        BotError.BadIcon => ApiJson.Error(StatusCodes.Status400BadRequest, "bad_keyboard",
            "'icon' takes the text of the SVG file (it starts with '<') or a key of 'icons' (at most 64 characters). It cannot be empty " +
            "or hold characters that cannot be stored, and 'icon_only' needs an 'icon'."),
        BotError.IconTooBig => ApiJson.Error(StatusCodes.Status400BadRequest, "icon_too_big",
            $"An 'icon' is too big: one SVG has at most {options.MaxIconSvgKb} KB."),
        BotError.IconsTooBig => ApiJson.Error(StatusCodes.Status400BadRequest, "icons_too_big",
            $"The SVGs of this message are too big together ('icon' and 'icons'): at most {options.MaxMessageIconsKb} KB, each different one counted once."),
        BotError.BadEntities => ApiJson.Error(StatusCodes.Status400BadRequest, "bad_entities",
            $"'entities' must be at most {options.MaxTextEntities} items of {{type, offset, length}} inside the text (UTF-16 units), " +
            "of type bold, italic, underline, strikethrough, spoiler, code, pre, text_link (with an http or https 'url'), blockquote, " +
            "expandable_blockquote or table (with 'table': {rows, align}, at most " +
            $"{options.MaxTableRows} rows of the same {options.MaxTableColumns} or fewer cells {{text, entities}}); " +
            "two entities must be apart, or one inside the other, and nothing holds or crosses a table."),
        BotError.ReplyNotFound => ApiJson.Error(StatusCodes.Status404NotFound, "message_not_found",
            "The message in 'reply_to' is not in this chat, or it was deleted."),
        BotError.MessageNotFound => ApiJson.Error(StatusCodes.Status404NotFound, "message_not_found",
            "This chat has no such message, or it was deleted."),
        BotError.NotEditable => ApiJson.Error(StatusCodes.Status400BadRequest, "not_editable",
            "A bot can edit only its own messages."),
        BotError.NoText => ApiJson.Error(StatusCodes.Status400BadRequest, "no_text",
            "This message carries a file; its caption cannot be edited. Send only 'inline_keyboard'."),
        BotError.NotModified => ApiJson.Error(StatusCodes.Status400BadRequest, "not_modified",
            "The new text and buttons are the same as the old ones."),
        BotError.FileTooBig => ApiJson.Error(StatusCodes.Status413PayloadTooLarge, "file_too_big",
            $"The file is bigger than {options.MaxFileSizeMb} MB."),
        BotError.FileNotFound => ApiJson.Error(StatusCodes.Status400BadRequest, "file_not_found",
            "This bot has no file with this 'file_id', or it expired. Upload the file again."),
        BotError.CallbackNotFound => ApiJson.Error(StatusCodes.Status400BadRequest, "callback_not_found",
            $"There is no button press with this id for this bot, or it is older than {options.CallbackAnswerSeconds} seconds."),
        BotError.BadAction => ApiJson.Error(StatusCodes.Status400BadRequest, "bad_action",
            $"'action' must be one of {string.Join(", ", ChatActions.All)}."),
        BotError.BadCommands => ApiJson.Error(StatusCodes.Status400BadRequest, "bad_commands",
            $"At most {options.MaxCommands} commands; each 'command' is 1 to 32 of a-z, 0-9 and _, " +
            $"each 'description' 1 to {options.MaxCommandDescriptionLength} characters."),
        _ => ApiJson.Error(StatusCodes.Status403Forbidden, "chat_not_active",
            "This user has not started the bot, or has stopped it. A bot can write only to users who started it."),
    };
}
