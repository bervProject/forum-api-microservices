namespace ThreadService.Model;

public class PopularThread
{
    public Threads Thread { get; set; } = default!;
    public long Popularity { get; set; }
}
