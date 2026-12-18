using DevExpress.Persistent.BaseImpl;
using DevExpress.Persistent.BaseImpl.PermissionPolicy;
using DevExpress.Xpo;

namespace RenderCantata.Web;

public sealed class Attempt(Session session) : BaseObject(session)
{
    private string? mediaDirectory;
    public string? MediaDirectory { get => mediaDirectory; set => SetPropertyValue(nameof(MediaDirectory), ref mediaDirectory, value); }
    private bool renamePending;
    public bool RenamePending { get => renamePending; set => SetPropertyValue(nameof(RenamePending), ref renamePending, value); }

    private bool hiddenFromPortfolio;
    public bool HiddenFromPortfolio { get => hiddenFromPortfolio; set => SetPropertyValue(nameof(HiddenFromPortfolio),ref hiddenFromPortfolio,value); }
    private DateTime? publishedUtc;
    public DateTime? PublishedUtc { get => publishedUtc; set => SetPropertyValue(nameof(PublishedUtc), ref publishedUtc, value); }
    private bool portfolio;
    public bool Portfolio { get => portfolio; set => SetPropertyValue(nameof(Portfolio),ref portfolio,value); }
    private string? chainTitle;
    [Size(160)]
    public string? ChainTitle { get => chainTitle; set => SetPropertyValue(nameof(ChainTitle),ref chainTitle,value); }

    private DateTime? historyDeletedUtc;
    public DateTime? HistoryDeletedUtc { get => historyDeletedUtc; set => SetPropertyValue(nameof(HistoryDeletedUtc), ref historyDeletedUtc, value); }

    private DateTime? mediaRemovedUtc;
    public DateTime? MediaRemovedUtc { get => mediaRemovedUtc; set => SetPropertyValue(nameof(MediaRemovedUtc), ref mediaRemovedUtc, value); }

    private string? scenarioId;
    public string? ScenarioId { get => scenarioId; set => SetPropertyValue(nameof(ScenarioId), ref scenarioId, value); }
    private int scenarioVersion;
    public int ScenarioVersion { get => scenarioVersion; set => SetPropertyValue(nameof(ScenarioVersion), ref scenarioVersion, value); }
    private string? parametersJson;
    [Size(SizeAttribute.Unlimited)]
    public string? ParametersJson { get => parametersJson; set => SetPropertyValue(nameof(ParametersJson), ref parametersJson, value); }
    private int width;
    public int Width { get => width; set => SetPropertyValue(nameof(Width), ref width, value); }
    private int height;
    public int Height { get => height; set => SetPropertyValue(nameof(Height), ref height, value); }
    private string? mediaType;
    public string? MediaType { get => mediaType; set => SetPropertyValue(nameof(MediaType), ref mediaType, value); }

    private DomainUser owner = null!;
    private Attempt? parent;
    private string model = "";
    private string prompt = "";
    private string? negativePrompt;
    private string? seed;
    private DateTime createdUtc;
    private DateTime? startedUtc;
    private DateTime? finishedUtc;
    private GenerationStatus status;
    private string? result;
    private string? failure;
    private string? comfyPromptId;

    public DomainUser Owner { get => owner; set => SetPropertyValue(nameof(Owner), ref owner, value); }

    [Association("Attempt-Children")]
    public Attempt? Parent { get => parent; set => SetPropertyValue(nameof(Parent), ref parent, value); }

    [Association("Attempt-Children")]
    public XPCollection<Attempt> Children => GetCollection<Attempt>(nameof(Children));

    [Association("Attempt-References"), Aggregated]
    public XPCollection<AttemptReference> References => GetCollection<AttemptReference>(nameof(References));

    [Size(120)]
    public string Model { get => model; set => SetPropertyValue(nameof(Model), ref model, value); }

    [Size(SizeAttribute.Unlimited)]
    public string Prompt { get => prompt; set => SetPropertyValue(nameof(Prompt), ref prompt, value); }

    [Size(SizeAttribute.Unlimited)]
    public string? NegativePrompt { get => negativePrompt; set => SetPropertyValue(nameof(NegativePrompt), ref negativePrompt, value); }

    // Preserve the full unsigned 64-bit value in SQLite and JSON clients.
    [Size(20)]
    public string? Seed { get => seed; set => SetPropertyValue(nameof(Seed), ref seed, value); }

    public DateTime CreatedUtc { get => createdUtc; set => SetPropertyValue(nameof(CreatedUtc), ref createdUtc, value); }
    public DateTime? StartedUtc { get => startedUtc; set => SetPropertyValue(nameof(StartedUtc), ref startedUtc, value); }
    public DateTime? FinishedUtc { get => finishedUtc; set => SetPropertyValue(nameof(FinishedUtc), ref finishedUtc, value); }
    public GenerationStatus Status { get => status; set => SetPropertyValue(nameof(Status), ref status, value); }

    [Size(260)]
    public string? Result { get => result; set => SetPropertyValue(nameof(Result), ref result, value); }

    [Size(500)]
    public string? Failure { get => failure; set => SetPropertyValue(nameof(Failure), ref failure, value); }

    [Size(36)]
    public string? ComfyPromptId { get => comfyPromptId; set => SetPropertyValue(nameof(ComfyPromptId), ref comfyPromptId, value); }
}
