using global::SiloAI.Application.Shared;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using SiloAI.Application.Api;
using SiloAI.Shared;
using System.Diagnostics;
using System.Net;
using System.Text;

public class AppExceptionHandlerMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<AppExceptionHandlerMiddleware> logger;

    public AppExceptionHandlerMiddleware(RequestDelegate next
        , ILogger<AppExceptionHandlerMiddleware> logger)
    {
        _next = next;
        this.logger = logger;
    }

    public async Task Invoke(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await LogRequest(context);

            await ConvertException(context, ex);
        }
    }

    private async Task LogRequest(HttpContext context)
    {
        using StreamReader reader = new(context.Request.Body, Encoding.UTF8, true, 1024, true);

        string requestBody = await reader.ReadToEndAsync();

        logger.LogInformation($"{Environment.NewLine}Request Body:{Environment.NewLine} {requestBody}{Environment.NewLine}User Id: {context.User.GetUserId()}");

        context.Request.Body.Position = 0;
    }

    private Task ConvertException(HttpContext context, Exception exception)
    {
        logger.LogWarning(exception, exception.Message);

        HttpStatusCode httpStatusCode = HttpStatusCode.InternalServerError;

        context.Response.ContentType = "application/json";

        var result = string.Empty;

#if DEBUG
        Debugger.Break();
#endif

        switch (exception)
        {
            case SqlException sqlException:

                httpStatusCode = HttpStatusCode.ServiceUnavailable;

                result = JsonConvert.SerializeObject(new ApiResponse()
                {
                    Successful = false,
                    Messages = new[]
                    {
                        string.Format($"خطا در اجرای کوئری sql server با کد{sqlException.ErrorCode} به وجود آمده است ", sqlException.ErrorCode),
                        sqlException.Message
                    }
                });

                break;

            case SqliteException sqliteException:

                httpStatusCode = HttpStatusCode.BadGateway;

                result = JsonConvert.SerializeObject(new ApiResponse()
                {
                    Successful = false,
                    Messages = new[]
                    {
                        "خطایی در اجرای کوئری sqllite  به وجود امده است",
                        sqliteException.Message
                    },
                });

                break;

            case MethodNotFoundException methodNotFoundException:

                httpStatusCode = HttpStatusCode.NotFound;

                result = JsonConvert.SerializeObject(new ApiResponse()
                {
                    Successful = false,
                    Messages = new[]
                    {
                        methodNotFoundException.Message
                    },
                });

                break;

            case UserNotFoundException userNotFoundException:

                httpStatusCode = HttpStatusCode.Unauthorized;

                result = JsonConvert.SerializeObject(new ApiResponse()
                {
                    Successful = false,
                    Messages =
                    [
                        userNotFoundException.Message
                    ],
                });

                break;

            case TokenRequiredException tokenRequiredException:

                httpStatusCode = HttpStatusCode.Unauthorized;

                result = JsonConvert.SerializeObject(new ApiResponse()
                {
                    Successful = false,
                    Messages =
                    [
                        tokenRequiredException.Message
                    ],
                });

                break;

            case ProductNotFoundException productNotFoundException:

                httpStatusCode = HttpStatusCode.BadRequest;

                result = JsonConvert.SerializeObject(new ApiResponse()
                {
                    Successful = false,
                    Value = null,
                    Messages = productNotFoundException.Errors.ToArray()
                });

                break;

            case SqlServerConnectionStringException connectionStringException:

                httpStatusCode = HttpStatusCode.Ambiguous;

                result = JsonConvert.SerializeObject(new ApiResponse()
                {
                    Successful = false,
                    Value = null
                });

                break;

            case SiloValidationException validationException:
                httpStatusCode = HttpStatusCode.BadRequest;

                result = JsonConvert.SerializeObject(new ApiResponse()
                {
                    Successful = false,
                    Value = null,
                    Messages = validationException.ErrorMessages.ToArray(),
                });

                break;

            case MethodExecutionFailedException methodExecutionFailedException:

                httpStatusCode = HttpStatusCode.InternalServerError;

                result = JsonConvert.SerializeObject(new ApiResponse()
                {
                    Successful = false,
                    Value = null,
                    Messages = 
                    [
                       "در انجام عملیات مشکلی به وجود آمده است"
                    ],
                });

                break;

            case ConversationNotFoundException notFoundException:

                httpStatusCode = HttpStatusCode.NotFound;

                result = JsonConvert.SerializeObject(new ApiResponse()
                {
                    Successful = false,
                    Value = null,
                    Messages =
                    [
                       "مکالمه یافت نشد یا دسترسی به آن مجاز نیست"
                    ],
                });

                break;  
            
            case InsufficientCreditException:

                httpStatusCode = HttpStatusCode.PaymentRequired;

                // Same body the AI endpoints returned before: { "message": ... }.
                result = JsonConvert.SerializeObject(new { message = "اعتبار مشتری به پایان رسیده است." });

                break;

            case BadRequestException badRequestException:

                httpStatusCode = HttpStatusCode.BadRequest;

                result = JsonConvert.SerializeObject(new { message = badRequestException.Message });

                break;

            case NotFoundException platformNotFoundException:

                httpStatusCode = HttpStatusCode.NotFound;

                result = JsonConvert.SerializeObject(new { message = platformNotFoundException.Message });

                break;

            case TooManyRequestsException tooManyRequestsException:

                httpStatusCode = HttpStatusCode.TooManyRequests;

                // "code" names the limit that was hit (key_rate_limit, workspace_document_limit, ...).
                result = JsonConvert.SerializeObject(new { code = tooManyRequestsException.Code, message = tooManyRequestsException.Message });

                break;

            case ForbiddenException forbiddenException:

                httpStatusCode = HttpStatusCode.Forbidden;

                result = JsonConvert.SerializeObject(new { message = forbiddenException.Message });

                break;

            case HttpRequestException or System.ClientModel.ClientResultException:

                // The AI provider (speech / image / chat backend) failed or was unreachable.
                httpStatusCode = HttpStatusCode.BadGateway;

                result = JsonConvert.SerializeObject(new { message = $"AI provider error: {exception.Message}" });

                break;

            case InvalidOperationException invalidOperationException:

                // Misconfiguration or a rule the request cannot satisfy (no model assigned, wrong
                // capabilities, no image returned, ...).
                httpStatusCode = HttpStatusCode.UnprocessableEntity;

                result = JsonConvert.SerializeObject(new { message = invalidOperationException.Message });

                break;

            default:

                httpStatusCode = HttpStatusCode.InternalServerError;

                result = JsonConvert.SerializeObject(new ApiResponse()
                {
                    Successful = false,
                    Value = null,
                    Messages = new[]
                    {
                        "در انجام عملیات مشکلی به وجود آمده است",
                        exception.Message
                    },
                });

                break;
        }

        context.Response.StatusCode = (int)httpStatusCode;

        return context.Response.WriteAsync(result);
    }
}
