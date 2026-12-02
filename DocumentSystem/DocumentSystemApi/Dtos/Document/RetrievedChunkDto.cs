namespace DocumentSystemApi.Dtos.Document
{
    //Represents one document chunk found by retrieval
    public class RetrievedChunkDto
    {
        //Unique identifier of the chunk
        public Guid ChunkId { get; set; }

        //Position of the chunk inside the document
        public int ChunkIndex { get; set; }

        //The extracted document text
        public string Content { get; set; } = "";

        //The embeddings
        public string Embedding { get; set; } = null!;

        //Distance
        public double Distance { get; set; }
    }
}
