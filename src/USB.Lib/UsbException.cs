namespace SharpAstro.Usb;

/// <summary>The system refused to list its USB devices or to report their changes.</summary>
public sealed class UsbException : IOException
{
    public UsbException(string message) : base(message)
    {
    }

    public UsbException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
