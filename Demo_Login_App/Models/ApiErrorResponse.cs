namespace Demo_Login_App.Models
{
    public class ApiErrorResponse
    {
        public bool IsSuccess { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? Detail { get; set; }
    }
}
