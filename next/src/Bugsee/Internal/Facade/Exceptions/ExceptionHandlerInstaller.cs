namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>SKELETON (red): installs nothing.</summary>
    internal sealed class ExceptionHandlerInstaller
    {
        public ExceptionHandlerInstaller(INativeExceptions native, ExceptionService service)
        {
        }

        public BugseeExceptionHandlers Installed => BugseeExceptionHandlers.None;

        public void Install(BugseeExceptionHandlers which)
        {
        }

        public void Uninstall()
        {
        }

        public bool UnobservedTaskInstalled => false;

        public void SetUnobservedTask(bool on)
        {
        }
    }
}
