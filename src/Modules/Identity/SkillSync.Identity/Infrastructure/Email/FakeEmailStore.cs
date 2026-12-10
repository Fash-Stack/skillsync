using SkillSync.Identity.Application.Common;

namespace SkillSync.Identity.Infrastructure.Email;

internal sealed class FakeEmailStore
{
    private readonly object _lock = new();
    private readonly List<EmailMessage> _messages = [];

    public IReadOnlyList<EmailMessage> Messages
    {
        get
        {
            lock (_lock)
            {
                return _messages.ToArray();
            }
        }
    }

    public void Add(EmailMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        lock (_lock)
        {
            _messages.Add(message);
        }
    }
}
