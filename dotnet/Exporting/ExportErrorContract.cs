using Microsoft.AspNetCore.Http;

namespace WishList.Exporting
{
    /// <summary>
    /// Public failure contract of the export: the same code and retryable flag for REST and GraphQL.
    /// Messages are fixed text, so nothing from Master Data reaches the caller.
    /// </summary>
    public sealed class ExportErrorContract
    {
        private ExportErrorContract(int statusCode, string code, string message, bool retryable)
        {
            StatusCode = statusCode;
            Code = code;
            Message = message;
            Retryable = retryable;
        }

        public int StatusCode { get; }

        public string Code { get; }

        public string Message { get; }

        public bool Retryable { get; }

        public static ExportErrorContract From(WishListExportException exception)
        {
            switch (exception?.ResultCode)
            {
                case ExportResultCode.Busy:
                    return new ExportErrorContract(
                        StatusCodes.Status429TooManyRequests,
                        "EXPORT_IN_PROGRESS",
                        "Another export is already running on this instance.",
                        retryable: true);
                case ExportResultCode.NoProgress:
                    return new ExportErrorContract(
                        StatusCodes.Status502BadGateway,
                        "EXPORT_NO_PROGRESS",
                        "Master Data repeated a scroll page. The export was stopped.",
                        retryable: true);
                case ExportResultCode.InvalidResponse:
                    // An unparseable page usually comes from stored data, so a retry is unlikely to help.
                    return new ExportErrorContract(
                        StatusCodes.Status502BadGateway,
                        "EXPORT_INVALID_RESPONSE",
                        "Master Data returned a response the export could not read.",
                        retryable: false);
                default:
                    return new ExportErrorContract(
                        StatusCodes.Status502BadGateway,
                        "EXPORT_MASTERDATA_ERROR",
                        "Master Data failed while the export was reading the lists.",
                        retryable: true);
            }
        }
    }
}
