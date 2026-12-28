public class JobHolder : IJobTypeOwner
{
    public JobTypeEnum MyJob { get; }
    public void SetMyJob(JobTypeEnum value)
    {
        throw new System.NotImplementedException();
    }
}