using DocumentSystemApi.Data;
using DocumentSystemApi.Dtos.Document;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;


namespace DocumentSystemApi.Services
{
    public class DocumentRetrievalService
    {
        private readonly DocumentDbContext _context;
        private readonly EmbeddingService _embeddingService;

        //Maximum number of relevant chunks to retrieve
        private const int ChunkLimit = 3;

        //Constructor: receive the database context
        public DocumentRetrievalService(
            DocumentDbContext context,
            EmbeddingService embeddingService
            )
        {
            _context = context;
            _embeddingService = embeddingService;
        }

        //Find the most relevant chunks for a question
        public async Task<List<RetrievedChunkDto>> RetrieveAsync(
                Guid documentId,
                Guid userId,
                string question
                )
        {
            if (documentId == Guid.Empty ||
                userId == Guid.Empty)
            {
                throw new ArgumentException(
                    "Valid document and user IDs are required.");
            }

            if (string.IsNullOrWhiteSpace(question))
            {
                throw new ArgumentException(
                    "Question cannot be empty.");
            }

            //Get the document
            var document = await _context.Documents
                .Where(d =>
                    d.Id == documentId &&
                    d.UserId == userId &&
                    !d.IsArchived)
                .Select(d => new
                {
                    d.Id,
                    d.Status
                })
                .FirstOrDefaultAsync();

            if (document == null)
                throw new KeyNotFoundException(
                    "Document not found.");

            //Make sure document is ready
            if (document.Status != "Ready")
                throw new InvalidOperationException(
                    "Document must be Ready before searching.");

            //Retrieve the embedding model
            string embeddingModel = _embeddingService.GetEmbeddingModel();

            Console.WriteLine($"Document ID: {documentId}");
            Console.WriteLine($"Question: {question}");

            //Get document chunks
            var chunks = await _context.DocumentChunks
                .Where(c =>
                    c.DocumentId == documentId &&
                    c.EmbeddingModel == embeddingModel)
                .OrderBy(c => c.ChunkIndex)
                .Select(c => new RetrievedChunkDto
                {
                    ChunkId = c.Id,
                    ChunkIndex = c.ChunkIndex,
                    Content = c.Content,
                    Embedding = c.Embedding
                })
                .ToListAsync();

            //Return empty if no chunks exist
            if (chunks.Count == 0)
                return new List<RetrievedChunkDto>();

            //Generate an embedding for the user's question
            var embeddings = await _embeddingService
                .GenerateEmbeddingsAsync(new List<string> { question });

            //Get the question embedding
            float[] questionEmbedding = embeddings[0];

            //List to hold the relevant chunks
            var relevantChunks = new List<RetrievedChunkDto>();

            //Compare each chunk against the question
            foreach (var chunk in chunks)
            {
                //Convert the stored JSON to a vector
                float[]? chunkEmbedding =
                    JsonSerializer.Deserialize<float[]>(chunk.Embedding);

                //Ignore empty embeddings
                if (chunkEmbedding == null ||
                     chunkEmbedding.Length == 0 ||
                    chunkEmbedding.Length != questionEmbedding.Length)
                    continue;

                //Calculate the semantic similarity
                double distance = EmbeddingService.CalculateDistance(
                    questionEmbedding,
                    chunkEmbedding);

                //Add the scored chunk to the results
                relevantChunks.Add(new RetrievedChunkDto
                {
                    ChunkId = chunk.ChunkId,
                    ChunkIndex = chunk.ChunkIndex,
                    Content = chunk.Content,
                    Distance = distance
                });
            }

            // Return up to three closest document chunks
            return relevantChunks
                .Where(c => c.Distance <= 1.5)
                .OrderBy(c => c.Distance)
                .Take(ChunkLimit)
                .ToList();
        }

    }
}
