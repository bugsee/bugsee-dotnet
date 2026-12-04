using System.Threading;
using BugseePlugin.Internal.Facade.Exceptions;
using BugseePlugin.Internal.Reports;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        private INativeExceptions? _exceptions;
        private ExceptionService? _exceptionService;
        private IDeadlineScheduler? _exceptionScheduler;

        /// <summary>The exceptions seam: the platform's, or the neutral one on plain net8.0.</summary>
        public INativeExceptions Exceptions => Lazy(ref _exceptions, CreateExceptionsOrNeutral);

        /// <summary>The managed logic over <see cref="Exceptions"/>.</summary>
        public ExceptionService ExceptionService =>
            Lazy(ref _exceptionService, () => new ExceptionService(Exceptions, _exceptionScheduler));

        private ExceptionHandlerInstaller? _exceptionHandlers;

        /// <summary>The state of the installed global hooks.</summary>
        public ExceptionHandlerInstaller ExceptionHandlers =>
            Lazy(ref _exceptionHandlers, () => new ExceptionHandlerInstaller(Exceptions, ExceptionService));

        private INativeExceptions CreateExceptionsOrNeutral()
        {
            INativeExceptions? native = null;
            CreateExceptionsNative(ref native);
            return native ?? NeutralExceptions.Instance;
        }

        partial void CreateExceptionsNative(ref INativeExceptions? native);

        /// <summary>Tests: use <paramref name="fake"/> as the exceptions seam, with a scheduler that controls the deadlines.</summary>
        internal FacadeRuntime UseExceptions(INativeExceptions fake, IDeadlineScheduler? scheduler = null)
        {
            _exceptions = fake;
            _exceptionScheduler = scheduler;
            _exceptionService = null;
            _exceptionHandlers = null;
            return this;
        }
    }
}
