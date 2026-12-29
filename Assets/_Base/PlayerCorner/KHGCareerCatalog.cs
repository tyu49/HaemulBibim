// 테스트 씬과 본 게임은 같은 자격 조건과 기본급을 사용한다.
internal static class KHGCareerCatalog
{
    internal static string StatName(StatType type) => type switch
    {
        StatType.Health => "건강",
        StatType.Strength => "근력",
        StatType.Intelligence => "지능",
        _ => "운"
    };

    internal enum Career : byte
    {
        None, Athlete, Cook, Developer, PartTime, Student, Retired,
        Doctor, Teacher, Lawyer, CivilServant, Scientist, Architect, Designer,
        GamePlanner, GameArtist, ProGamer, Hairdresser, BroadcastProducer
    }

    internal sealed class JobDefinition
    {
        public readonly Career Career;
        public readonly string Name;
        public readonly StatType Stat;
        public readonly int Required;
        public readonly int Pay;

        public JobDefinition(Career career, string name, StatType stat, int required, int pay)
        {
            Career = career;
            Name = name;
            Stat = stat;
            Required = required;
            Pay = pay;
        }
    }

    internal static readonly JobDefinition[] JobDefinitions =
    {
        new(Career.Developer, "게임 개발자", StatType.Intelligence, 6, 400),
        new(Career.Doctor, "의사", StatType.Intelligence, 7, 550),
        new(Career.Teacher, "교사", StatType.Intelligence, 5, 370),
        new(Career.Lawyer, "변호사", StatType.Intelligence, 7, 450),
        new(Career.CivilServant, "공무원", StatType.Health, 7, 350),
        new(Career.Scientist, "과학자", StatType.Intelligence, 7, 450),
        new(Career.Architect, "건축가", StatType.Strength, 7, 400),
        new(Career.Designer, "디자이너", StatType.Strength, 5, 320),
        new(Career.Athlete, "운동선수", StatType.Strength, 7, 500),
        new(Career.Cook, "요리사", StatType.Strength, 5, 300),
        new(Career.GamePlanner, "게임 기획자", StatType.Intelligence, 5, 350),
        new(Career.GameArtist, "게임 아티스트", StatType.Strength, 5, 350),
        new(Career.ProGamer, "프로게이머", StatType.Health, 7, 450),
        new(Career.Hairdresser, "미용사", StatType.Health, 5, 300),
        new(Career.BroadcastProducer, "방송 프로듀서", StatType.Health, 6, 400)
    };

    internal static JobDefinition FindJob(Career career)
    {
        foreach (var job in JobDefinitions)
            if (job.Career == career) return job;
        return null;
    }
}
