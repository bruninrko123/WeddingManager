namespace WeddingManager.Application.DTOs
{
    public class StoredFile
    {
        public Stream Content { get; set; } = Stream.Null;

        public string ContentType { get; set; } = string.Empty;
    }
    
}