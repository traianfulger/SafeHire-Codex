using System.ComponentModel;
using Microsoft.SemanticKernel;
using SafeHire.Core.State;

namespace SafeHire.Core.Plugins;

public sealed class ResumeTools(ResumeContextStore contextStore)
{
    [KernelFunction, Description("Performs local semantic-ish search over masked resume text for a candidate.")]
    public string SearchResume(Guid candidateId, string query)
    {
        return contextStore.Search(candidateId, query);
    }

    [KernelFunction, Description("Gets full details for a project keyword from masked resume text.")]
    public string GetProjectDetails(Guid candidateId, string projectKeyword)
    {
        return contextStore.GetProjectDetails(candidateId, projectKeyword);
    }
}
