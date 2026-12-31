
using DocumentSystemApi.Data;
using DocumentSystemApi.Models;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace DocumentSystemApi.Services
{
    public class DocumentProcessingService
    {
        private readonly DocumentDbContext _context;
        private readonly DocumentExtractionService _extractionService;
        private readonly EmbeddingService _embeddingService;

        //Maximum number of words in each chunk
        private const int WordsPerChunk = 300;

        //Number of words shared between consecutive chunks
        private const int ChunkOverlap = 50;

        //Maximum number of chunks per embedding request
                const int batchSize = 100;

        //Constructor: receive services through dependency injection
        public DocumentProcessingService(
            DocumentDbContext context,
            DocumentExtractionService extractionService,
            EmbeddingService embeddingService)
        {
            _context = context;
            _extractionService = extractionService;
            _embeddingService = embeddingService;
        }

        //Process an uploaded document and save its text as chunks
        public async Task<int> ProcessDocumentAsync(
            Guid documentId,
            Guid userId)
        {
            //Find the document and verify that the user owns it
            var document = await _context.Documents
                .FirstOrDefaultAsync(d =>
                    d.Id == documentId &&
                    d.UserId == userId &&
                    !d.IsArchived);

            //If document is not found
            if (document == null)
                throw new KeyNotFoundException(
                    "Document not found.");

            //Only allow uploaded or failed documents to be processed
            if (document.Status != "Uploaded" &&
                document.Status != "Failed")
                throw new InvalidOperationException(
                    "Document is already processed or being processed.");

            //Mark the document as Processing
            document.Status = "Processing";
            document.UpdatedAt = DateTimeOffset.UtcNow;

            //Save the update
            await _context.SaveChangesAsync();

            try
            {
                //Extract text from the stored document
                var extraction = _extractionService.ExtractText(
                    document.FilePath);

                //Reject documents without readable text
                if (string.IsNullOrWhiteSpace(extraction.FullText))
                    throw new InvalidDataException(
                        "No readable text was found.");

                Console.WriteLine($"Extracted {extraction.FullText.Length} characters.");

                //Divide the extracted text into smaller chunks
                var parts = SplitIntoChunks(extraction.FullText);

                Console.WriteLine("Generating embeddings...");

                //Store embeddings from all batches
                var embeddings = new List<float[]>();

                //Process chunks in smaller batches
                foreach (var batch in parts.Chunk(batchSize))
                {
                    var batchEmbeddings = await _embeddingService
                        .GenerateEmbeddingsAsync(batch.ToList());

                    //Append embeddings in their original order
                    embeddings.AddRange(batchEmbeddings);

                    Console.WriteLine(
                        $"Generated {embeddings.Count}/{parts.Count} embeddings.");
                
                    //Wait 2 seconds before sending the next batch
                    if (embeddings.Count < parts.Count)
                        await Task.Delay(2000);
                }
                //Retrieve the embedding model
                string embeddingModel = _embeddingService.GetEmbeddingModel();

                //Prepare the new chunks
                var newChunks = new List<DocumentChunk>();

                int chunkIndex = 0;

                //Create a database record for each chunk
                foreach (string part in parts)
                {
                    var chunk = new DocumentChunk
                    {
                        Id = Guid.NewGuid(),
                        DocumentId = document.Id,
                        ChunkIndex = chunkIndex,
                        Content = part,
                        Embedding = JsonSerializer.Serialize(embeddings[chunkIndex]),
                        EmbeddingModel = embeddingModel,
                        CreatedAt = DateTimeOffset.UtcNow
                    };

                    newChunks.Add(chunk);

                    chunkIndex++;
                }

                //Find any previous chunks for this document
                var oldChunks = await _context.DocumentChunks
                    .Where(c => c.DocumentId == document.Id)
                    .ToListAsync();

                //Remove old chunks to avoid duplicate records
                _context.DocumentChunks.RemoveRange(oldChunks);

                //Add the newly extracted chunks
                _context.DocumentChunks.AddRange(newChunks);

                //Mark extraction as complete
                document.Status = "Ready";
                document.UpdatedAt = DateTimeOffset.UtcNow;

                //Save the chunks and Document status
                await _context.SaveChangesAsync();

                //Return how many chunks were created
                return newChunks.Count;
            }
            catch
            {

                //Clear pending changes if saving chunks failed
                _context.ChangeTracker.Clear();

                //Find the document again
                var failedDocument = await _context.Documents
                    .FirstOrDefaultAsync(d =>
                        d.Id == documentId &&
                        d.UserId == userId &&
                        !d.IsArchived);

                if (failedDocument != null &&
                    failedDocument.Status == "Processing")
                {
                    //Record that processing failed
                    failedDocument.Status = "Failed";
                    failedDocument.UpdatedAt = DateTimeOffset.UtcNow;

                    await _context.SaveChangesAsync();
                }

                //Pass the original error back to the caller
                throw;
            }
        }

        //Split text into smaller overlapping chunks
        private static List<string> SplitIntoChunks(string text)
        {
            var chunks = new List<string>();

            //Ignore if empty
            if (string.IsNullOrWhiteSpace(text))
                return chunks;

            //Split the text into individual words
            string[] words = text.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries);

            //Calculate the distance between consecutive chunks
            int step = WordsPerChunk - ChunkOverlap;

            //Create overlapping chunks
            for (int i = 0; i < words.Length; i += step)
            {
                //Get the words for the current chunk
                var chunkWords = words
                    .Skip(i)
                    .Take(WordsPerChunk);

                //Join the words back into a single string
                string chunk = string.Join(" ", chunkWords);

                //Add the chunk to the list
                chunks.Add(chunk);

                //Stop when the end of the document is reached
                if (i + WordsPerChunk >= words.Length)
                    break;
            }

            return chunks;
        }
    }
}
