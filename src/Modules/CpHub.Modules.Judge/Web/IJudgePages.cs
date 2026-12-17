using CpHub.Contracts;
using CpHub.Modules.Judge.Web.ViewModels;
using CpHub.SharedKernel;

namespace CpHub.Modules.Judge.Web;

/// <summary>
/// The one public door between the Judge's controllers and its internal use cases.
/// MVC needs controllers (and what they receive) to be public, while the spec keeps handlers internal,
/// so the controller talks to this small interface. It only speaks in ViewModels and contract DTOs.
/// </summary>
public interface IJudgePages
{
    Task<PracticeListVm> ListAsync(string? query, int? difficulty, int? userId, CancellationToken ct = default);

    Task<Result<ProblemPageVm>> ProblemAsync(string slug, int? userId, string? tab, int? submissionId, CancellationToken ct = default);

    /// <summary>The problem page again, with a custom run result shown inside it (used when JavaScript is off).</summary>
    Task<Result<ProblemPageVm>> ProblemAfterRunAsync(string slug, int? userId, string sourceCode, string customInput, RunResult lastRun, CancellationToken ct = default);

    Task<SubmissionsPageVm> SubmissionsAsync(int userId, CancellationToken ct = default);

    /// <summary>Runs code on custom input. Null when the problem does not exist.</summary>
    Task<RunResult?> RunAsync(string slug, string sourceCode, string customInput, CancellationToken ct = default);

    /// <summary>Judges code against all tests. Returns the new submission id.</summary>
    Task<Result<int>> SubmitAsync(string slug, int userId, string sourceCode, CancellationToken ct = default);

    /// <summary>The embeddable editor for one problem (null if the problem does not exist).</summary>
    Task<JudgePanelVm?> PanelAsync(int problemId, CancellationToken ct = default);
}
