namespace WakeUp.Core.Exceptions;

public class WakeUpDomainException : Exception
{
    public WakeUpDomainException(string message) : base(message) { }
    public WakeUpDomainException(string message, Exception innerException) : base(message, innerException) { }
}

public class InvalidAlarmException : WakeUpDomainException
{
    public InvalidAlarmException(string message) : base(message) { }
}

public class InvalidYouTubeUrlException : WakeUpDomainException
{
    public InvalidYouTubeUrlException(string message) : base(message) { }
}
