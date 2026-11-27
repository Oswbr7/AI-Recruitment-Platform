using CandidateService.Domain.Enums;

namespace CandidateService.Domain.Entities;

public class Candidate
{
    public Guid Id { get; private set; }

    public string FirstName { get; private set; } = string.Empty;

    public string LastName { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public string? Phone { get; private set; }

    public string? Location { get; private set; }

    public string? Headline { get; private set; }

    public string? Summary { get; private set; }

    public string? LinkedInUrl { get; private set; }

    public string? GithubUrl { get; private set; }

    public string? PortfolioUrl { get; private set; }

    public string? CurrentCompany { get; private set; }

    public string? CurrentPosition { get; private set; }

    public int? YearsOfExperience { get; private set; }

    public decimal? ExpectedSalary { get; private set; }

    public string? Currency { get; private set; }

    /// <summary>
    /// Usuario (auth-service) dueño de este perfil. Null para perfiles
    /// creados por recruiters sin vínculo de cuenta. Habilita "mis
    /// aplicaciones": sub del JWT -> candidato -> aplicaciones.
    /// </summary>
    public Guid? UserId { get; private set; }

    /// <summary>
    /// Habilidades técnicas del candidato (Etapa 2, docs/ai-roadmap.md). Se
    /// extraen con IA de headline/summary/experiencia; el matching las usa
    /// como dimensión estructurada. EF las persiste como JSON (texto).
    /// </summary>
    public List<string> Skills { get; private set; } = [];

    /// <summary>
    /// CV adjunto (Etapa 3, docs/ai-roadmap.md): nombre original, tipo de
    /// contenido y clave de almacenamiento. Null hasta el primer upload.
    /// </summary>
    public string? CvFileName { get; private set; }

    public string? CvContentType { get; private set; }

    public string? CvStorageKey { get; private set; }

    public DateTime? CvUploadedAt { get; private set; }

    public CandidateStage Stage { get; private set; }

    public CandidateStatus Status { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    private Candidate() { }

    private Candidate(
        string firstName,
        string lastName,
        string email,
        string? phone,
        string? location,
        string? headline,
        string? summary,
        string? linkedInUrl,
        string? githubUrl,
        string? portfolioUrl,
        string? currentCompany,
        string? currentPosition,
        int? yearsOfExperience,
        decimal? expectedSalary,
        string? currency,
        Guid? userId)
    {
        Id = Guid.NewGuid();

        FirstName = firstName;

        LastName = lastName;

        Email = email;

        Phone = phone;

        Location = location;

        Headline = headline;

        Summary = summary;

        LinkedInUrl = linkedInUrl;

        GithubUrl = githubUrl;

        PortfolioUrl = portfolioUrl;

        CurrentCompany = currentCompany;

        CurrentPosition = currentPosition;

        YearsOfExperience = yearsOfExperience;

        ExpectedSalary = expectedSalary;

        Currency = currency;

        UserId = userId;

        Stage = CandidateStage.Applied;

        Status = CandidateStatus.Active;

        CreatedAt = DateTime.UtcNow;

        UpdatedAt = DateTime.UtcNow;
    }

    public static Candidate Create(
        string firstName,
        string lastName,
        string email,
        string? phone = null,
        string? location = null,
        string? headline = null,
        string? summary = null,
        string? linkedInUrl = null,
        string? githubUrl = null,
        string? portfolioUrl = null,
        string? currentCompany = null,
        string? currentPosition = null,
        int? yearsOfExperience = null,
        decimal? expectedSalary = null,
        string? currency = null,
        Guid? userId = null)
    {
        return new Candidate(
            firstName,
            lastName,
            email,
            phone,
            location,
            headline,
            summary,
            linkedInUrl,
            githubUrl,
            portfolioUrl,
            currentCompany,
            currentPosition,
            yearsOfExperience,
            expectedSalary,
            currency,
            userId);
    }

    public void UpdateProfile(
        string firstName,
        string lastName,
        string email,
        string? phone,
        string? location,
        string? headline,
        string? summary,
        string? linkedInUrl,
        string? githubUrl,
        string? portfolioUrl,
        string? currentCompany,
        string? currentPosition,
        int? yearsOfExperience,
        decimal? expectedSalary,
        string? currency)
    {
        FirstName = firstName;
        LastName = lastName;
        Email = email;
        Phone = phone;
        Location = location;
        Headline = headline;
        Summary = summary;
        LinkedInUrl = linkedInUrl;
        GithubUrl = githubUrl;
        PortfolioUrl = portfolioUrl;
        CurrentCompany = currentCompany;
        CurrentPosition = currentPosition;
        YearsOfExperience = yearsOfExperience;
        ExpectedSalary = expectedSalary;
        Currency = currency;

        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Reemplaza las skills del candidato (extracción IA o edición).
    /// Reemplazar la instancia hace que EF detecte el cambio.
    /// </summary>
    public void SetSkills(IEnumerable<string> skills)
    {
        Skills = skills.ToList();
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>Adjunta (o reemplaza) el CV del candidato.</summary>
    public void AttachCv(string fileName, string contentType, string storageKey)
    {
        CvFileName = fileName;
        CvContentType = contentType;
        CvStorageKey = storageKey;
        CvUploadedAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Aplica el perfil estructurado que la IA extrajo del CV (Etapa 3):
    /// headline, summary y experiencia se actualizan si la IA los devolvió;
    /// nombre y email NO se tocan (identidad controlada por el usuario).
    /// </summary>
    public void ApplyCvProfile(
        string? headline,
        string? summary,
        int? yearsOfExperience,
        IEnumerable<string>? skills)
    {
        if (!string.IsNullOrWhiteSpace(headline))
            Headline = headline;

        if (!string.IsNullOrWhiteSpace(summary))
            Summary = summary;

        if (yearsOfExperience.HasValue)
            YearsOfExperience = yearsOfExperience;

        if (skills is not null)
            Skills = skills.ToList();

        UpdatedAt = DateTime.UtcNow;
    }

    public void MoveToStage(CandidateStage newStage)
    {
        if (Status == CandidateStatus.Archived)
            throw new InvalidOperationException(
                "Cannot move an archived candidate. Restore it first.");

        if (Stage == newStage)
            throw new InvalidOperationException(
                $"Candidate is already in stage '{Stage}'.");

        Stage = newStage;
        UpdatedAt = DateTime.UtcNow;
    }

    public void Archive()
    {
        if (Status == CandidateStatus.Archived)
            throw new InvalidOperationException(
                "This candidate is already archived.");

        Status = CandidateStatus.Archived;
        UpdatedAt = DateTime.UtcNow;
    }

    public void Restore()
    {
        if (Status == CandidateStatus.Active)
            throw new InvalidOperationException(
                "This candidate is already active.");

        Status = CandidateStatus.Active;
        UpdatedAt = DateTime.UtcNow;
    }
}
