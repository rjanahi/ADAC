using DocumentSystemApi.Data;
using DocumentSystemApi.Models;
using Microsoft.EntityFrameworkCore;

namespace DocumentSystemApi.Services
{
    public class DocumentAnalysisService
    {
        private readonly DocumentDbContext _context;
        private readonly GeneralAnalysisService _generalAnalysisService;
        private readonly QAAnalysisService _qaAnalysisService;
        private readonly AnalysisPersistenceService _persistenceService;
        private readonly IConfiguration _configuration;


        public DocumentAnalysisService(
            DocumentDbContext context,
            GeneralAnalysisService generalAnalysisService,
            QAAnalysisService qaAnalysisService,
            AnalysisPersistenceService persistenceService,
            IConfiguration configuration)
        {
            _context = context;
            _generalAnalysisService = generalAnalysisService;
            _qaAnalysisService = qaAnalysisService;
            _persistenceService = persistenceService;
            _configuration = configuration;
        }

        //Generate and save an analysis
        public async Task<DocumentAnalysis> GenerateAnalysisAsync(
            Guid documentId,
            Guid userId,
            string analysisType,
            string modelName)
        {
            //Validate the analysis type
            if (analysisType is not ("General" or "QA"))
                throw new ArgumentException("Invalid analysis type.");

            //Get the configured AI model
            string model = modelName switch
            {
                "gpt-Luna" => _configuration["OpenAI:Luna"],
                "gpt-Terra" => _configuration["OpenAI:Terra"],
                "gpt-Sol" => _configuration["OpenAI:Sol"],
                _ => throw new ArgumentException("Invalid AI model.")
            } ?? throw new InvalidOperationException(
                "AI model is not configured.");

            //Check whether this model has already analyzed the document
            var existingAnalysis = await GetExistingAnalysisAsync(
                documentId,
                userId,
                analysisType,
                model);

            //Return the existing analysis if available
            if (existingAnalysis != null)
                return existingAnalysis;

            //Generate and save a General analysis
            if (analysisType == "General")
            {
                var result = await _generalAnalysisService.AnalyzeAsync(
                    documentId,
                    userId,
                    model);

                return await _persistenceService.SaveGeneralAnalysisAsync(
                    documentId,
                    userId,
                    result,
                    model);
            }

            //Generate and save a QA analysis
            else
            {
                var result = await _qaAnalysisService.AnalyzeAsync(
                    documentId,
                    userId, 
                    model);

                return await _persistenceService.SaveQAAnalysisAsync(
                    documentId,
                    userId,
                    result,
                    model);
            }
        }

        //Retrieve an existing completed analysis for a specific model
        private async Task<DocumentAnalysis?> GetExistingAnalysisAsync(
            Guid documentId,
            Guid userId,
            string analysisType,
            string modelName)
        {
            return await _context.DocumentAnalysis
                .AsNoTracking()
                .Where(a =>
                    a.DocumentId == documentId &&
                    a.AnalysisType == analysisType &&
                    a.ModelName == modelName &&
                    a.Status == "Completed" &&
                    _context.Documents.Any(d =>
                        d.Id == a.DocumentId &&
                        d.UserId == userId &&
                        !d.IsArchived))
                .OrderByDescending(a => a.Version)
                .FirstOrDefaultAsync();
        }

        //Get the analysis history for a document
        public async Task<List<DocumentAnalysis>> GetAnalysisHistoryAsync(
            Guid documentId,
            Guid userId)
        {
            //Check id document exists
            bool documentExists = await _context.Documents
                .AnyAsync(d =>
                    d.Id == documentId &&
                    d.UserId == userId &&
                    !d.IsArchived);

            //Reject missing or inaccessible documents
            if (!documentExists)
                throw new KeyNotFoundException(
                    "Document not found.");

            //Retrieve saved analysis records for this document
            var analyses = await _context.DocumentAnalysis
                .AsNoTracking()
                .Where(a => a.DocumentId == documentId)
                .OrderByDescending(a => a.CreatedAt)
                .ToListAsync();

            return analyses;
        }

        //Get the analysis result and its findings
        public async Task<(DocumentAnalysis Analysis, List<DocumentFinding> Findings)>
            GetAnalysisResultAsync(
                Guid analysisId,
                Guid userId)
        {
            //Find the analysis 
            var analysis = await _context.DocumentAnalysis
                .AsNoTracking()
                .Where(a =>
                    a.Id == analysisId &&
                    _context.Documents.Any(d =>
                        d.Id == a.DocumentId &&
                        d.UserId == userId &&
                        !d.IsArchived))
                .FirstOrDefaultAsync();

            //Reject missing analysis
            if (analysis == null)
                throw new KeyNotFoundException(
                    "Analysis not found.");

            //Retrieve findings belonging to the analysis
            var findings = await _context.DocumentFindings
                .AsNoTracking()
                .Where(f => f.AnalysisId == analysisId)
                .OrderBy(f => f.CreatedAt)
                .ToListAsync();

            //Return both the analysis and its findings
            return (analysis, findings);
        }

    }
}