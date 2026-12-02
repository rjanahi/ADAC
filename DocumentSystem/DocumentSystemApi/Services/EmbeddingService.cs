using System.Net.Http.Headers;
using System.Text.Json;

namespace DocumentSystemApi.Services
{
    public class EmbeddingService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;

        public EmbeddingService(
            HttpClient httpClient,
            IConfiguration configuration)
        {
            _httpClient = httpClient;
            _configuration = configuration;
        }

        //Get the embedding model
        public string GetEmbeddingModel()
        {
            return _configuration["OpenAI:EmbeddingModel"]
                ?? "text-embedding-3-small";
        }

        //Generate embeddings for the provided texts
        public async Task<List<float[]>> GenerateEmbeddingsAsync(
            List<string> texts)
        {
            //Validate the provided texts
            if (texts.Count == 0 || texts.Any(string.IsNullOrWhiteSpace))
                throw new ArgumentException("Valid text is required.");

            //Retrieve the OpenAI API key
            string? apiKey = _configuration["OpenAI:ApiKey"];

            if (string.IsNullOrWhiteSpace(apiKey))
                throw new InvalidOperationException(
                    "OpenAI API key is not configured.");

            var model = GetEmbeddingModel();

            //Build the embedding request
            var requestBody = new
            {
                model,
                input = texts,
                encoding_format = "float"
            };

            //Create the HTTP POST request
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "https://api.openai.com/v1/embeddings");

            //Attach the API key
            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", apiKey);

            //Convert the request body into JSON
            request.Content = JsonContent.Create(requestBody);

            //Send the request to OpenAI
            using var response = await _httpClient.SendAsync(request);

            //Check whether the request succeeded
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException(
                    "Embedding request failed.",
                    null,
                    response.StatusCode);

            //Parse the JSON response
            using var json = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync());

            //Extract the embeddings in their original input order
            var embeddings = json.RootElement
                .GetProperty("data")
                .EnumerateArray()
                .OrderBy(item => item.GetProperty("index").GetInt32())
                .Select(item => item.GetProperty("embedding")
                    .EnumerateArray()
                    .Select(value => value.GetSingle()) //Converts JSON number to a C# float.
                    .ToArray())
                .ToList();

            //Ensure every input has a corresponding embedding
            if (embeddings.Count != texts.Count)
                throw new InvalidOperationException(
                    "Unexpected number of embeddings returned.");

            return embeddings;
        }

        ///Calculate the distance between two embeddings
        public static double CalculateDistance(
            float[] firstEmbedding,
            float[] secondEmbedding)
        {
            //Ensure both embeddings have the same dimensions
            if (firstEmbedding.Length != secondEmbedding.Length ||
                firstEmbedding.Length == 0)
                throw new ArgumentException(
                    "Invalid embedding dimensions.");

            double distance = 0;

            //Calculate the squared difference between each value
            for (int i = 0; i < firstEmbedding.Length; i++)
            {
                double difference =
                    (double)firstEmbedding[i] - secondEmbedding[i];

                distance += difference * difference;
            }

            //Return the Euclidean distance
            return Math.Sqrt(distance);
        }

    }
}