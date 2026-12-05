
using DocumentSystemApi.Data;
using DocumentSystemApi.Models;
using DocumentSystemApi.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

//Register API controllers and enable automatic CSRF validation
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(
        new AutoValidateAntiforgeryTokenAttribute()
    );
});


//Configure antiforgery protection
builder.Services.AddAntiforgery(options =>
{
    //Name of the header containing the CSRF request token
    options.HeaderName = "X-CSRF-TOKEN";

    //Configure the antiforgery cookie
    options.Cookie.Name = "DocumentSystem.CSRF";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
});


//Connect Entity Framework Core to SQL Server
builder.Services.AddDbContext<DocumentDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DocumentDB")
    ));


//Password hashing service
builder.Services.AddScoped<
    IPasswordHasher<User>,
    PasswordHasher<User>>();

//Authentication service
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<SystemAuthenticationService>();

//Document upload and management service
builder.Services.AddScoped<DocumentService>();

//Document extraction service
builder.Services.AddScoped<DocumentExtractionService>();

//Document processing and chunking service
builder.Services.AddScoped<DocumentProcessingService>();

//Embedding service
builder.Services.AddHttpClient<EmbeddingService>();

//AI document classification service
builder.Services.AddHttpClient<DocumentClassificationService>();

//Document analysis service
builder.Services.AddScoped<DocumentAnalysisService>();

//AI general document analysis service
builder.Services.AddHttpClient<GeneralAnalysisService>(
     client =>
     {
         //Maximum time allowed for one AI analysis request
         client.Timeout = TimeSpan.FromSeconds(120);
     });

//Specialized QA analysis service
builder.Services.AddHttpClient<QAAnalysisService>(
    client =>
    {
        //Maximum time allowed for one AI analysis request
        client.Timeout = TimeSpan.FromSeconds(120);
    });

//AI summary generation service
builder.Services.AddHttpClient<SummaryGenerationService>(
    client =>
    {
        //Set the maximum duration of an AI request
        client.Timeout = TimeSpan.FromSeconds(120);
    });

//Save generated summaries service
builder.Services.AddScoped<SummaryPersistenceService>();

//Save analyses and findings into SQL Server
builder.Services.AddScoped<AnalysisPersistenceService>();

//Document conversations service
builder.Services.AddScoped<ChatConversationService>();

//Document semantic retrieval service
builder.Services.AddScoped<DocumentRetrievalService>();

//Register the AI document chat service
builder.Services.AddHttpClient<DocumentChatService>(
    client =>
    {
        //Set a maximum duration for the AI request
        client.Timeout = TimeSpan.FromSeconds(120);
    });

//Saves and retrieves chat messages service
builder.Services.AddScoped<ChatMessageService>();

//AI document comparisons service
builder.Services.AddHttpClient<DocumentComparisonService>();

//Generate PDF reports from saved analyses
builder.Services.AddScoped<AnalysisPdfService>();

//Configure cookie authentication
builder.Services
    .AddAuthentication(
        CookieAuthenticationDefaults.AuthenticationScheme
    )
    .AddCookie(options =>
    {
        //Authentication cookie settings
        options.Cookie.Name = "DocumentSystem.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;

        //Authentication session duration
        options.ExpireTimeSpan = TimeSpan.FromHours(2);
        options.SlidingExpiration = true;

        //Return 401 instead of redirecting to a login page
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode =
                StatusCodes.Status401Unauthorized;

            return Task.CompletedTask;
        };

        //Return 403 when the user lacks permission
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode =
                StatusCodes.Status403Forbidden;

            return Task.CompletedTask;
        };
    });


//Enable authorization services
builder.Services.AddAuthorization();

//Configure QuestPDF for PDF generation
QuestPDF.Settings.License = LicenseType.Community;

//Build the application
var app = builder.Build();

app.UseHttpsRedirection(); //Redirect HTTP requests to HTTPS
app.UseAuthentication(); //Identify the currently logged-in user
app.UseAuthorization(); //Check whether the user is allowed to access an endpoint
app.MapControllers(); //Map controller endpoints

//Start the API
app.Run();
