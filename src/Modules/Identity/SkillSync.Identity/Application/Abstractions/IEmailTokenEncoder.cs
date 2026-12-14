namespace SkillSync.Identity.Application.Abstractions;

internal interface IEmailTokenEncoder
{
    string Encode(string token);

    bool TryDecode(string encodedToken, out string token);
}
