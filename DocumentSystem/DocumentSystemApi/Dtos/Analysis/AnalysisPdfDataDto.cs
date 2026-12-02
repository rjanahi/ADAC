using DocumentSystemApi.Services;

namespace DocumentSystemApi.Dtos.Analysis
{
    public class AnalysisPdfDataDto
    {
        public string DocumentTitle { get; set; } = "";
        public string AnalysisType { get; set; } = "";
        public int AnalysisVersion { get; set; }
        public DateTime GeneratedAt { get; set; }

        public string OverallAssessment { get; set; } = "";

        public int? TotalTests { get; set; }
        public int? PassedTests { get; set; }
        public int? FailedTests { get; set; }
        public int? BlockedTests { get; set; }
        public int? SkippedTests { get; set; }

        public List<string> KeyRisks { get; set; } = new();
        public List<string> Recommendations { get; set; } = new();
        public List<AnalysisPdfFindingDto> Findings { get; set; } = new();
    }
}
