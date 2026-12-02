
using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using DocumentSystemApi.Dtos.Document;
using Microsoft.IdentityModel.Tokens;
using UglyToad.PdfPig; //for pdf extraction
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace DocumentSystemApi.Services
{
    public class DocumentExtractionService
    {
        //Main method for extracting text from a document
        public ExtractionResultDto ExtractText(
            string filePath)
        {
            //Check whether the document exists
            if (!File.Exists(filePath))
                throw new FileNotFoundException(
                    "Document file was not found.");

            //Identify the document format
            string extension = Path.GetExtension(filePath)
                .ToLowerInvariant();

            //Call the correct extraction method
            return extension switch
            {
                ".txt" => ExtractTxt(filePath),
                ".pdf" => ExtractPdf(filePath),
                ".docx" => ExtractDocx(filePath),

                _ => throw new NotSupportedException(
                    "Unsupported document format.")
            };
        }

        //Extract text from a TXT document
        private ExtractionResultDto ExtractTxt(string filePath)
        {
            var encoding = new UTF8Encoding(false, true);

            string text = encoding.GetString(
                File.ReadAllBytes(filePath));

            return new ExtractionResultDto
            {
                FullText = text
            };
        }

        //Extract text from a PDF document
        private ExtractionResultDto ExtractPdf(string filePath)
        {
            var fullText = new StringBuilder();

            //Open the PDF file
            using var document = PdfDocument.Open(filePath);

            //Extract text from every page
            foreach (var page in document.GetPages())
            {
                string pageText =
                    ContentOrderTextExtractor.GetText(page);

                fullText.AppendLine(pageText);
            }

            return new ExtractionResultDto
            {
                FullText = fullText.ToString()
            };
        }

        //Extract readable text from a Microsoft Word document
        private ExtractionResultDto ExtractDocx(string filePath)
        {
            //Open the Word document in read-only mode
            using var document =
                WordprocessingDocument.Open(filePath, false);

            //Locate the main document body
            var body = document.MainDocumentPart?
                .Document?
                .Body;

            //Reject documents without a readable body
            if (body == null)
                throw new InvalidDataException(
                    "The Word document has no readable body.");

            //Build the extracted document text
            var textBuilder = new StringBuilder();

            //Read paragraphs, including paragraphs inside tables
            foreach (var paragraph in body.Descendants<Paragraph>())
            {
                //Extract actual Word text elements only
                //This excludes field instructions such as PAGEREF
                var textParts = paragraph
                    .Descendants<Text>()
                    .Select(t => t.Text);

                //Combine the text elements into one paragraph
                string paragraphText = string.Concat(textParts);

                //Skip empty paragraphs
                if (string.IsNullOrWhiteSpace(paragraphText))
                    continue;

                //Preserve paragraph boundaries
                textBuilder.AppendLine(paragraphText.Trim());
            }

            //Get the final extracted text
            string text = textBuilder.ToString().Trim();

            //Reject documents with no extractable text
            if (string.IsNullOrWhiteSpace(text))
                throw new InvalidDataException(
                    "The Word document contains no extractable text.");

            //DOCX does not provide reliable page positions
            return new ExtractionResultDto
            {
                FullText = text
            };
        }
    }
}
