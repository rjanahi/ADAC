using DocumentSystemApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.Security.Claims;
using System.Text.Json;

namespace DocumentSystemApi.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/[controller]")] // /api/Analysis
    public class AnalysisController : ControllerBase
    {

        private readonly DocumentAnalysisService _analysisService;
        private readonly AnalysisPdfService _analysisPdfService;

        //Constructor: receive required services
        public AnalysisController(
          DocumentAnalysisService analysisService,
          AnalysisPdfService analysisPdfService)
        {
            //Service for analyzing documents
            _analysisService = analysisService;

            //Service for exporting analysis as pdf
            _analysisPdfService = analysisPdfService;
        }


        //Get the ID of the authenticated user
        private Guid? GetUserId()
        {
            //Read user ID from authentication claims
            string? userIdValue = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            //Convert the claim to a Guid
            if (Guid.TryParse(userIdValue, out Guid userId))
                return userId;

            //Return null if there is no valid ID
            return null;
        }


        //Generate and save a general document analysis
        [HttpPost("{documentId:guid}/general/{modelName}")]
        public async Task<IActionResult> GenerateGeneralAnalysis(
                Guid documentId,
                string modelName
                )
        {
            return await GenerateAnalysis(documentId, "General", modelName);
        }

        //POST /api/Analysis/{documentId}/qa
        //Generate and save a specialized QA Document analysis
        [HttpPost("{documentId:guid}/qa/{modelName}")]
        public async Task<IActionResult> GenerateQAAnalysis(
                Guid documentId,
                string modelName)
        {
            return await GenerateAnalysis(
                documentId, "QA", modelName);
        }

        //Handle analysis generation requests
        private async Task<IActionResult> GenerateAnalysis(
            Guid documentId,
            string analysisType,
            string modelName)
        {
            //Identify the authenticated user
            Guid? userId = GetUserId();

            if (userId == null)
                return Unauthorized();

            try
            {
                var result =
                    await _analysisService.GenerateAnalysisAsync(
                        documentId,
                        userId.Value,
                        analysisType,
                        modelName);

                //Return the saved analysis information to the frontend
                return Ok(new
                {
                    analysisId = result.Id,
                    documentId = result.DocumentId,
                    analysisType = result.AnalysisType,
                    version = result.Version,
                    status = result.Status,
                    modelName = result.ModelName
                });
            }
            catch (KeyNotFoundException)
            {
                return NotFound(new
                {
                    message = "Document not found."
                });
            }
            catch (InvalidOperationException)
            {
                return Conflict(new
                {
                    message = "Analysis could not be completed."
                });
            }
            catch (HttpRequestException)
            {
                return StatusCode(502, new
                {
                    message = "AI analysis service is unavailable."
                });
            }
            catch (JsonException)
            {
                return StatusCode(502, new
                {
                    message = "AI returned an invalid analysis response."
                });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new
                {
                    message = ex.Message
                });
            }
        }

        //Get the related documents
        [HttpGet("{documentId:guid}")]
        public async Task<IActionResult> GetAnalysisHistory(
            Guid documentId)
        {
            Guid? userId = GetUserId();

            if (userId == null)
                return Unauthorized();

            try
            {
                var analyses = await _analysisService
                    .GetAnalysisHistoryAsync(
                        documentId,
                        userId.Value);

                return Ok(analyses.Select(a => new
                {
                    analysisId = a.Id,
                    analysisType = a.AnalysisType,
                    version = a.Version,
                    status = a.Status,
                    modelName = a.ModelName,
                    createdAt = a.CreatedAt,
                    completedAt = a.CompletedAt
                }));
            }
            catch (KeyNotFoundException)
            {
                return NotFound(new
                {
                    message = "Document not found."
                });
            }
        }


        //Get one analysis together with its findings
        [HttpGet("result/{analysisId:guid}")]
        public async Task<IActionResult> GetAnalysisResult(
            Guid analysisId)
        {
            //Identify the logged-in user
            Guid? userId = GetUserId();

            if (userId == null)
                return Unauthorized();

            try
            {
                //Retrieve the analysis and its findings
                var (analysis, findings) = await _analysisService
                    .GetAnalysisResultAsync(
                        analysisId,
                        userId.Value);

                //Return analysis information and its findings
                return Ok(new
                {
                    analysisId = analysis.Id,
                    documentId = analysis.DocumentId,
                    analysisType = analysis.AnalysisType,
                    version = analysis.Version,
                    status = analysis.Status,
                    overallAssessment = analysis.OverallAssessment,

                    //QA test statistics
                    totalTests = analysis.TotalTests,
                    passedTests = analysis.PassedTests,
                    failedTests = analysis.FailedTests,
                    blockedTests = analysis.BlockedTests,
                    skippedTests = analysis.SkippedTests,

                    //Convert stored JSON into lists
                    keyRisks = JsonSerializer.Deserialize<List<string>>(analysis.KeyRisks) ?? new List<string>(),
                    recommendations = JsonSerializer.Deserialize<List<string>>(analysis.Recommendations) ?? new List<string>(),

                    //Additional analysis information
                    modelName = analysis.ModelName,
                    createdAt = analysis.CreatedAt,
                    completedAt = analysis.CompletedAt,

                    //Return only the required finding properties
                    findings = findings.Select(f => new
                    {
                        f.Id,
                        f.Title,
                        f.Description,
                        f.Category,
                        f.Severity,
                        f.AffectedArea,
                        f.Impact,
                        f.Recommendation,
                        f.SourceLocation
                    })
                });
            }
            catch (KeyNotFoundException)
            {
                return NotFound(new
                {
                    message = "Analysis not found."
                });
            }
        }

        //Download a PDF of a specific saved analysis version
        [HttpGet("{analysisId:guid}/pdf")] //GET /api/Analysis/{id}/pdf
        public async Task<IActionResult> DownloadAnalysisPdf(
            Guid analysisId)
        {
            //Get the authenticated user's identity
            string? userIdValue = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            if (!Guid.TryParse(userIdValue, out Guid userId))
            {
                return Unauthorized();
            }

            try
            {
                //Generate the PDF for the selected analysis
                byte[] pdfBytes =
                    await _analysisPdfService.ExportAnalysisAsync(
                        analysisId,
                        userId);

                //Return a downloadable PDF file
                return File(
                    pdfBytes,
                    "application/pdf",
                    $"Analysis_{analysisId:N}.pdf");
            }
            catch (ArgumentException)
            {
                return BadRequest(new
                {
                    message = "Invalid analysis identifier."
                });
            }
            catch (KeyNotFoundException)
            {
                return NotFound(new
                {
                    message = "Analysis not found."
                });
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new
                {
                    message = ex.Message
                });
            }
        }
    }
}
