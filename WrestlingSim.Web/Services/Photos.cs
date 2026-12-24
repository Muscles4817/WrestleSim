using WrestlingSim.Models;

namespace WrestlingSim.Web.Services;

/// <summary>One photo: whose, who took it, on what terms, and the page it came from.</summary>
public sealed record Photo(string Slug, string By, string Licence, string File)
{
    public string Src => $"img/people/{Slug}.jpg";
    public string Page => "https://commons.wikimedia.org/wiki/File:" + Uri.EscapeDataString(File);
}

/// <summary>
/// The photos of real wrestlers, every one of them from Wikimedia Commons under a licence that
/// allows it. Each was cropped and turned black and white, which the credits screen says,
/// because the licences ask for changes to be stated.
///
/// Keyed on the real name, which does not change when a gimmick does, and never matched for a
/// generated wrestler: nobody real is to be passed off as somebody the game made up.
/// </summary>
public static class Photos
{
    public static Photo? For(Wrestler w) =>
        !w.IsGenerated && w.RealName is { } name && All.TryGetValue(name, out var photo) ? photo : null;

    public static readonly IReadOnlyDictionary<string, Photo> All = new Dictionary<string, Photo>
    {
        ["Kanako Urai"] = new("asuka", "Diego Serrano", "CC BY 2.0", "Asuka,_WrestleMania_XL.jpg"),
        ["Rebecca Quin"] = new("beckylynch", "PaulLim11", "CC BY 4.0", "Becky_Lynch_at_Vulture_Festival_2024_03_(cropped).jpg"),
        ["Bianca Blair"] = new("biancabelair", "US Air Force / Jason Wilkinson", "Public domain", "Bianca_Belair_Texas_2023.jpg"),
        ["Ashley Fliehr"] = new("charlotteflair", "Diego Serrano", "CC BY 2.0", "Charlotte_Flair_RR25_(cropped2).jpg"),
        ["Phillip Brooks"] = new("cmpunk", "Kevin Paul", "CC BY 4.0", "CM_Punk_at_San_Diego_Comic_Con_2026.jpg"),
        ["Cody Runnels"] = new("codyrhodes", "Sgt. Gianna Elle Sulger", "Public domain", "Cody_Rhodes_Fort_Bragg_Army_250_Birthday_Celebration_(headshot).jpg"),
        ["Luis Martinez"] = new("damianpriest", "TaurusEmerald", "CC BY-SA 4.0", "Damien_Priest_Las_Vegas_Fall_20925.jpg"),
        ["Andrew Galloway"] = new("drewmcintyre", "Diego Serrano", "CC BY 2.0", "Drew_McIntyre,_WrestleMania_XL_(cropped).jpg"),
        ["Walter Hahn"] = new("gunther", "Diego Serrano", "CC BY 2.0", "Gunther_August_2024_(headshot).jpg"),
        ["Kevin Steen"] = new("kevinowens", "Kevin Paul", "CC BY 4.0", "Kevin_Owens_at_IGN_Live_2026.jpg"),
        ["Shaun Ricker"] = new("laknight", "Diego Serrano", "CC BY 2.0", "LA_Knight_RR24_(2)_(headshot).jpg"),
        ["Randal Orton"] = new("randyorton", "Diego Serrano", "CC BY 2.0", "Randy_Orton_RR24_(cropped).jpg"),
        ["Demi Bennett"] = new("rhearipley", "Diego Serrano", "CC BY 2.0", "Rhea_Ripley,_April_2024_(cropped)_(cropped).jpg"),
        ["Joe Anoa'i"] = new("romanreigns", "Diego Serrano", "CC BY 2.0", "Roman_Reigns_RR25_(1)_(headshot).jpg"),
        ["Colby Lopez"] = new("sethrollins", "Diego Serrano", "CC BY 4.0", "Seth_Rollins,_WrestleMania_XL_2.jpg"),
        ["Shayna Baszler"] = new("shaynabaszler", "Goddess of Cats on Flickr", "CC BY-SA 4.0", "SHIMMER_Volume_88_-_Shayna_Baszler_04_(cropped).jpg"),
    };
}
