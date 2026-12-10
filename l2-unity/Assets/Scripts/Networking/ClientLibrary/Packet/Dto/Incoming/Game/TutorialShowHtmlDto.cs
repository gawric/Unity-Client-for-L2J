public class TutorialShowHtmlDto : IWireDto
{
    private string _html;
    public string Html => _html;

    public TutorialShowHtmlDto()
    {
    }

    public TutorialShowHtmlDto(string html)
    {
        _html = html;
    }

    

    public void ReadFrom(PacketReader reader)
    {
        _html = reader.ReadOtherS();
    }
}
