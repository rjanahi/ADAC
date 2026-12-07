
import { useCallback, useEffect, useState } from "react";
import { documentService } from "../../services/documentService";
import "./DocumentDashboard.css";

//Import the analysis results page
import AnalysisViewer from "../analysis/AnalysisViewer";

function DocumentDashboard({ user, onLogout }) {

    //Store documents received from SQL Server through the API
    const [documents, setDocuments] = useState([]);

    //Store the selected file
    const [selectedFile, setSelectedFile] = useState(null);

    //Store the document title entered by the user
    const [title, setTitle] = useState("");

    //Track loading and uploading operations
    const [loading, setLoading] = useState(true);
    const [uploading, setUploading] = useState(false);

    //Store the ID of the document currently being processed
    const [processingId, setProcessingId] = useState(null);

    //Store the ID of the document currently being classified
    const [classifyingId, setClassifyingId] = useState(null);

    //Store the ID of the document currently being archived
    const [archivingId, setArchivingId] = useState(null);
    const [activatingId, setActivatingId] = useState(null);

    //Store the document currently opened for analysis
    const [selectedDocument, setSelectedDocument] = useState(null);

    //Store the text entered in the document search box
    const [searchQuery, setSearchQuery] = useState("");

    //Store the currently selected document filter
    const [statusFilter, setStatusFilter] = useState("All");

    // Archived view is determined by the selected filter
    const isArchived = statusFilter === "Archived";

    //Store success and error messages
    const [message, setMessage] = useState("");
    const [error, setError] = useState("");


    // Retrieve documents for the selected archive view
    const loadDocuments = useCallback(async (archived = false) => {
        try {
            setLoading(true);
            setError("");

            const result = await documentService.getDocuments(
                archived
            );

            setDocuments(result);

        } catch (err) {
            setError(err.message);
        } finally {
            setLoading(false);
        }
    }, []);


    // Reload documents when the archive view changes
    useEffect(() => {
        setError("");
        setMessage("");
        loadDocuments(isArchived);
    }, [isArchived, loadDocuments]);

    //Handle the user's file selection
    function handleFileChange(event) {
        const file = event.target.files[0];

        setSelectedFile(file || null);

        //Use the filename as the default document title
        if (file) {
            setTitle(file.name.replace(/\.[^.]+$/, ""));
        }
    }


    //Upload the document when the form is submitted
    async function handleUpload(event) {
        event.preventDefault();

        //Make sure a file was selected
        if (!selectedFile) {
            setError("Please select a document.");
            return;
        }

        //Reject files larger than 10 MB
        if (selectedFile.size > 10 * 1024 * 1024) {
            setError("Maximum file size is 10 MB.");
            return;
        }

        try {
            setUploading(true);
            setError("");
            setMessage("");

            //Send the file and title to the backend
            await documentService.uploadDocument(
                selectedFile,
                title
            );

            //Display success message
            setMessage("Document uploaded successfully.");

            //Reset the upload form
            setSelectedFile(null);
            setTitle("");

            //Reload documents from SQL Server
            if (statusFilter === "All") {
                await loadDocuments(false);
            } else {
                setStatusFilter("All");
            }

        } catch (err) {
            setError(err.message);
        } finally {
            setUploading(false);
        }
    }


    //Process the selected document
    async function handleProcessAndClassify(documentId) {

        try {

            //Remember which document is being processed
            setProcessingId(documentId);

            //Clear previous messages
            setError("");
            setMessage("");

            //Call the document processing endpoint
            const result = await documentService.processDocument(
                documentId
            );

            //Remember which document is being classified
            setClassifyingId(documentId);

            //Call the ASP.NET Core classification endpoint
            const result2 = await documentService.classifyDocument(
                documentId
            );

            //Display the number of chunks generated and what is was classified as
            setMessage(
                `Document processed and clissified successfully. ${result.chunksCreated} chunks created, classified successfully as ${result2.documentType}. .`
            );

            //Retrieve updated document statuses from SQL Server
            await loadDocuments();

        } catch (err) {
            //Display errors returned from the backend
            setError(err.message);

        } finally {
            //Enable the processing button again
            setProcessingId(null);
            //Reset the classification loading state
            setClassifyingId(null);

        }
    }


    //Archive a document selected by the user
    async function handleArchive(documentId, documentTitle) {

        //Ask the user to confirm before archiving
        const confirmed = window.confirm(
            `Are you sure you want to archive "${documentTitle}"?`
        );

        //Stop if the user cancels
        if (!confirmed)
            return;

        try {
            //Remember which document is being archived
            setArchivingId(documentId);

            //Clear previous messages
            setError("");
            setMessage("");

            //Call the C# archive endpoint
            await documentService.archiveDocument(documentId);

            //Show confirmation after the backend succeeds
            setMessage("Document archived successfully.");

            //Reload active documents from SQL Server
            await loadDocuments();

        } catch (err) {
            //Display errors from the backend
            setError(err.message);

        } finally {
            //Reset the archiving state
            setArchivingId(null);
        }
    }

    // Restore an archived document
    async function handleActivate(documentId) {

        try {
            setActivatingId(documentId);

            setError("");
            setMessage("");

            // Request restoration from ASP.NET Core
            await documentService.activateDocument(documentId);

            setMessage("Document restored successfully.");

            // Reload archived documents
            await loadDocuments(true);

        } catch (err) {
            setError(err.message);

        } finally {
            setActivatingId(null);
        }
    }

    //Count documents that finished text extraction
    const readyCount = documents.filter(
        (doc) => doc.status === "Ready"
    ).length;


    //Count documents waiting for processing
    const uploadedCount = documents.filter(
        (doc) => doc.status === "Uploaded"
    ).length;

    //Filter documents based on their title and selected status
    const filteredDocuments = documents.filter((document) => {

        //Check whether the title or filename matches the search
        const matchesSearch =
            document.title.toLowerCase().includes(
                searchQuery.toLowerCase()
            ) ||
            document.originalFileName.toLowerCase().includes(
                searchQuery.toLowerCase()
            );

        //Check whether the document matches the selected filter
        const matchesStatus =
            statusFilter === "All" ||
            statusFilter === "Archived" ||
            document.status === statusFilter ||
            document.documentType === statusFilter;

        //Only display documents meeting both conditions
        return matchesSearch && matchesStatus;
    });

    

    //Show the analysis viewer when a document is selected
    if (selectedDocument) {
        return (
            <AnalysisViewer
                document={selectedDocument}
                onBack={() => setSelectedDocument(null)}
            />
        );
    }

    return (
        <div className="dashboard">

            {/* Dashboard header */}
            <header className="dashboard-header">
                <div>
                    <h1>ADAC</h1>
                    <p>Welcome, {user.fullName}</p>
                </div>

                <button onClick={onLogout}>
                    Logout
                </button>
            </header>

            {/* Document upload form */}
            <section className="dashboard-card">
                {/* Success and error messages */}
                {message && (
                    <p className="success-message">{message}</p>
                )}

                {error && (
                    <p className="error-message">{error}</p>
                )}

                <h2>Upload Document</h2>

                <p>Supported formats: PDF, DOCX and TXT (10 MB max)</p>

                <form onSubmit={handleUpload}>

                    <div className="form-group">
                        <label>Choose Document</label>

                        <input
                            type="file"
                            accept=".pdf,.docx,.txt"
                            onChange={handleFileChange}
                            required
                        />
                    </div>

                    <div className="form-group">
                        <label>Document Title</label>

                        <input
                            type="text"
                            value={title}
                            onChange={(event) =>
                                setTitle(event.target.value)
                            }
                            maxLength={200}
                            required
                        />
                    </div>

                    <button type="submit" disabled={uploading}>
                        {uploading ? "Uploading..." : "Upload Document"}
                    </button>

                </form>

               

            </section>

            {/* Document statistics */}
            <section className="stats">

                <div className="stat-card">
                    <h3>Total Documents</h3>
                    <strong>{documents.length}</strong>
                </div>

                <div className="stat-card">
                    <h3>Ready</h3>
                    <strong>{readyCount}</strong>
                </div>

                <div className="stat-card">
                    <h3>Awaiting Processing</h3>
                    <strong>{uploadedCount}</strong>
                </div>

            </section>


            {/* Documents list */}
            <section className="dashboard-card">

                <div className="section-heading">
                    <h2>My Documents</h2>

                    <button
                        type="button"
                        onClick={() => loadDocuments(isArchived)}
                        disabled={loading}
                    >
                        Refresh
                    </button>
                </div>


                {/* Search and filter documents */}
                <div className="document-toolbar">

                    {/* Search documents by title or filename */}
                    <input
                        type="search"
                        placeholder="Search documents..."
                        value={searchQuery}
                        onChange={(event) =>
                            setSearchQuery(event.target.value)
                        }
                        aria-label="Search documents"
                    />

                    {/* Filter documents by processing status or type */}
                    <select
                        value={statusFilter}
                        onChange={(event) =>
                            setStatusFilter(event.target.value)
                        }
                        aria-label="Filter documents"
                    >
                        <option value="All">All Documents</option>
                        <option value="Archived">Archived</option>
                        <option value="Uploaded">Awaiting Processing</option>
                        <option value="Processing">Processing</option>
                        <option value="Ready">Ready</option>
                        <option value="Failed">Failed</option>
                        <option value="General">General Documents</option>
                        <option value="QA">QA Documents</option>
                    </select>

                </div>


                {loading ? (
                    <p>Loading documents...</p>
                ) : documents.length === 0 ? (
                        <p>
                            {isArchived
                                ? "No archived documents."
                                : "No documents uploaded yet."}
                        </p>
                ) : filteredDocuments.length === 0 ? (
                    <p>No documents match your search or filter.</p>
                ) : (
                    <div className="documents-list">

                        {filteredDocuments.map((document) => (

                            <div
                                className="document-row"
                                key={document.id}
                            >
                                <div>
                                    <strong>{document.title}</strong>

                                    <p>{document.originalFileName}</p>

                                    <small>
                                        {document.documentType}
                                        {" | "}
                                        {(document.fileSizeBytes / 1024).toFixed(1)}
                                        {" KB"}
                                    </small>
                                </div>


                                {/* Document status and available actions */}
                                <div className="document-actions">

                                    {/* Apply a visual style based on the document status */}
                                    {!isArchived &&
                                        <span
                                            className={`document-status status-${document.status.toLowerCase()}`}
                                        >
                                            {document.status === "Uploaded"
                                                ? "Awaiting Processing"
                                                : document.status}
                                        </span>
                                    }

                                    {/* Only show Process when extraction hasn't completed */}
                                    {!isArchived && document.status === "Uploaded" && (
                                        <button
                                            type="button"
                                            onClick={() => handleProcessAndClassify(document.id)}
                                            disabled={processingId !== null && classifyingId !== null}
                                        >
                                            {processingId === document.id
                                                ? "Processing..."
                                                : "Process"}

                                        </button>
                                    )}

                                    {/* Allow retrying a failed extraction */}
                                    {!isArchived && document.status === "Failed" && (
                                        <button
                                            type="button"
                                            onClick={() => handleProcessAndClassify(document.id)}
                                            disabled={processingId !== null && classifyingId !== null}
                                        >
                                            {processingId === document.id
                                                ? "Retrying..."
                                                : "Retry"}
                                        </button>
                                    )}

                                    {/* Allow analysis for both General and QA documents */}
                                    {!isArchived && document.status === "Ready" &&
                                        ["General", "QA"].includes(document.documentType) && (
                                            <button
                                                type="button"
                                                onClick={() => setSelectedDocument(document)}
                                            >
                                                {document.documentType === "QA"
                                                    ? "QA Analysis"
                                                    : "Analyze / View"}
                                            </button>
                                        )}


                                    {/* Show Restore for archived documents */}
                                    {isArchived ? (

                                        <button
                                            type="button"
                                            className="activate-button"
                                            onClick={() => handleActivate(document.id)}
                                            disabled={activatingId !== null}
                                        >
                                            {activatingId === document.id
                                                ? "Restoring..."
                                                : "Restore"}
                                        </button>

                                    ) : (

                                        // Show Archive for active documents
                                        <button
                                            type="button"
                                            className="archive-button"
                                            onClick={() =>
                                                handleArchive(document.id, document.title)
                                            }
                                            disabled={
                                                archivingId !== null ||
                                                processingId !== null ||
                                                classifyingId !== null ||
                                                document.status === "Processing"
                                            }
                                        >
                                            {archivingId === document.id
                                                ? "Archiving..."
                                                : "Archive"}
                                        </button>

                                    )}

                                </div>

                            </div>

                        ))}

                    </div>
                )}

            </section>
        </div>
    );
}

export default DocumentDashboard;
