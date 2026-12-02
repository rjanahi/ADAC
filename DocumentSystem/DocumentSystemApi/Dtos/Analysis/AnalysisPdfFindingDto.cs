namespace DocumentSystemApi.Dtos.Analysis
{
    public class AnalysisPdfFindingDto
    {
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string? Severity { get; set; }
        public string? Category { get; set; }
        public string? Impact { get; set; }
        public string? Recommendation { get; set; }
        public string? SourceLocation { get; set; }
    }
}
