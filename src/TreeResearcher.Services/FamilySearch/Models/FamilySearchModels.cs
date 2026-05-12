using System.Text.Json.Serialization;

namespace TreeResearcher.Services.FamilySearch.Models;

// GedcomX-flavored JSON-LD responses from the FamilySearch Platform API

public class FsPersonsResponse
{
    [JsonPropertyName("persons")]
    public List<FsPerson> Persons { get; set; } = [];
}

public class FsPerson
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("names")]
    public List<FsName> Names { get; set; } = [];

    [JsonPropertyName("gender")]
    public FsGender? Gender { get; set; }

    [JsonPropertyName("facts")]
    public List<FsFact> Facts { get; set; } = [];

    [JsonPropertyName("links")]
    public Dictionary<string, FsLink>? Links { get; set; }
}

public class FsName
{
    [JsonPropertyName("preferred")]
    public bool Preferred { get; set; }

    [JsonPropertyName("nameForms")]
    public List<FsNameForm> NameForms { get; set; } = [];
}

public class FsNameForm
{
    [JsonPropertyName("fullText")]
    public string? FullText { get; set; }

    [JsonPropertyName("parts")]
    public List<FsNamePart> Parts { get; set; } = [];
}

public class FsNamePart
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("value")]
    public string Value { get; set; } = string.Empty;
}

public class FsGender
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;
}

public class FsFact
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("date")]
    public FsDate? Date { get; set; }

    [JsonPropertyName("place")]
    public FsPlace? Place { get; set; }

    [JsonPropertyName("value")]
    public string? Value { get; set; }
}

public class FsDate
{
    [JsonPropertyName("original")]
    public string? Original { get; set; }

    [JsonPropertyName("formal")]
    public string? Formal { get; set; }
}

public class FsPlace
{
    [JsonPropertyName("original")]
    public string? Original { get; set; }

    [JsonPropertyName("normalized")]
    public List<FsPlaceNormalized>? Normalized { get; set; }
}

public class FsPlaceNormalized
{
    [JsonPropertyName("value")]
    public string? Value { get; set; }
}

public class FsLink
{
    [JsonPropertyName("href")]
    public string? Href { get; set; }
}

public class FsRelationshipsResponse
{
    [JsonPropertyName("relationships")]
    public List<FsRelationship> Relationships { get; set; } = [];

    [JsonPropertyName("persons")]
    public List<FsPerson> Persons { get; set; } = [];
}

public class FsRelationship
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("person1")]
    public FsResourceRef? Person1 { get; set; }

    [JsonPropertyName("person2")]
    public FsResourceRef? Person2 { get; set; }
}

public class FsResourceRef
{
    [JsonPropertyName("resourceId")]
    public string? ResourceId { get; set; }

    [JsonPropertyName("resource")]
    public string? Resource { get; set; }
}

public class FsChildAndParentsResponse
{
    [JsonPropertyName("childAndParentsRelationships")]
    public List<FsChildAndParentsRelationship> ChildAndParentsRelationships { get; set; } = [];
}

public class FsChildAndParentsRelationship
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("parent1")]
    public FsResourceRef? Parent1 { get; set; }

    [JsonPropertyName("parent2")]
    public FsResourceRef? Parent2 { get; set; }

    [JsonPropertyName("child")]
    public FsResourceRef? Child { get; set; }
}

public class FsSourcesResponse
{
    [JsonPropertyName("sourceDescriptions")]
    public List<FsSourceDescription> SourceDescriptions { get; set; } = [];
}

public class FsSourceDescription
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("titles")]
    public List<FsTextValue>? Titles { get; set; }

    [JsonPropertyName("citations")]
    public List<FsTextValue>? Citations { get; set; }

    [JsonPropertyName("about")]
    public string? About { get; set; }
}

public class FsTextValue
{
    [JsonPropertyName("value")]
    public string? Value { get; set; }
}

public class FsSearchResponse
{
    [JsonPropertyName("entries")]
    public List<FsSearchEntry> Entries { get; set; } = [];

    [JsonPropertyName("totalHits")]
    public int TotalHits { get; set; }
}

public class FsSearchEntry
{
    [JsonPropertyName("score")]
    public double Score { get; set; }

    [JsonPropertyName("content")]
    public FsSearchEntryContent? Content { get; set; }
}

public class FsSearchEntryContent
{
    [JsonPropertyName("gedcomx")]
    public FsPersonsResponse? Gedcomx { get; set; }
}

public class FsTokenResponse
{
    [JsonPropertyName("access_token")]
    public string AccessToken { get; set; } = string.Empty;

    [JsonPropertyName("token_type")]
    public string TokenType { get; set; } = string.Empty;

    [JsonPropertyName("expires_in")]
    public int ExpiresIn { get; set; }
}
