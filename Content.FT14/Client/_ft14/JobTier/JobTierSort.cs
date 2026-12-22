// #Cythisiax Added - Orders a job list highest rank first for the lobby and latejoin lists. Wizden's
// JobUIComparer only knows the job_weights profile, which has no entry for the fork's jobs, so they
// would keep yaml order. The fork put jobs in order by their own weight (JobPrototype.RealDisplayWeight),
// so this uses that when a job has one and falls back to the profile weight for jobs without it.
// Sorting is stable, ties keep the order they came in.

using System.Linq;
using Content.Shared.Roles;

namespace Content.Client._ft14.JobTier;

public static class JobTierSort
{
    public static List<JobPrototype> Order(IEnumerable<JobPrototype> jobs, JobUIComparer? comparer)
    {
        return jobs
            .Select((job, index) => (job, index))
            .OrderByDescending(entry => EffectiveWeight(entry.job, comparer))
            .ThenBy(entry => entry.index)
            .Select(entry => entry.job)
            .ToList();
    }

    private static int EffectiveWeight(JobPrototype job, JobUIComparer? comparer)
    {
        if (job.RealDisplayWeight != 0)
            return job.RealDisplayWeight;

        return comparer?.GetWeight(job) ?? 0;
    }
}
