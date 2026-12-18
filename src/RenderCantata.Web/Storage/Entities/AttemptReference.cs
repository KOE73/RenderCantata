using DevExpress.Persistent.BaseImpl;
using DevExpress.Persistent.BaseImpl.PermissionPolicy;
using DevExpress.Xpo;

namespace RenderCantata.Web;

public sealed class AttemptReference(Session session) : BaseObject(session)
{
    private Attempt attempt = null!;
    private string fileName = "";
    private int position;

    [Association("Attempt-References")]
    public Attempt Attempt { get => attempt; set => SetPropertyValue(nameof(Attempt), ref attempt, value); }

    [Size(260)]
    public string FileName { get => fileName; set => SetPropertyValue(nameof(FileName), ref fileName, value); }

    public int Position { get => position; set => SetPropertyValue(nameof(Position), ref position, value); }
}
