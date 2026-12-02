namespace DocumentSystemApi.Dtos
{
    public class CurrentUserDto
    {
        public string UserId { get; set; } = string.Empty;
        public string? FullName { get; set; }
        public string? Email { get; set; }
    }
}
