namespace TreeResearcher.Domain.Models;

public enum SearchJobStatus
{
    Pending,
    Running,
    Completed,
    Failed,
    Cancelled
}

public enum FactType
{
    Birth,
    Death,
    Marriage,
    Divorce,
    Baptism,
    Burial,
    Residence,
    Occupation,
    Military,
    Immigration,
    Naturalization,
    Census,
    Education,
    Other
}

public enum RelationshipType
{
    Parent,
    Child,
    Spouse,
    Sibling,
    Other
}

public enum SourceType
{
    FamilySearchTree,
    FamilySearchRecord,
    Wikidata,
    ChroniclingAmerica,
    NationalArchives,
    NationalArchivesUk,
    IrishGenealogy,
    FindMyPast,
    UserImport,
    Manual,
    Other
}

public enum GenderType
{
    Male,
    Female,
    Unknown
}
