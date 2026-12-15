namespace WeddingManager.Application.DTOs
{
    public class StoredFile
    {
        public Stream Content { get; set; } = null;

        public string ContentType { get; set; } = string.Empty;
    }
    
}