namespace ChildSafety;

public sealed class FilterHolder
{
    private volatile WordFilter current;

    public FilterHolder(WordFilter current) => this.current = current;

    public WordFilter Current => this.current;

    public void Replace(WordFilter next) => this.current = next;
}
