public interface IJobTypeOwner
{
    JobTypeEnum MyJob { get; }
    public JobTypeEnum GetJobType() => MyJob;
    public void SetMyJob(JobTypeEnum value);
}