using BugseePlugin.Internal.Facade.Reports;
using BugseePlugin.Internal.Reports;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        private INativeReports? _reports;
        private ReportService? _reportService;
        private IDeadlineScheduler? _reportScheduler;

        /// <summary>The reports seam: the platform's, or the neutral one on plain net8.0.</summary>
        public INativeReports Reports => Lazy(ref _reports, CreateReportsOrNeutral);

        /// <summary>The managed logic over <see cref="Reports"/>.</summary>
        public ReportService ReportService => Lazy(ref _reportService, () => new ReportService(Reports, _reportScheduler, platform: () => Platform));

        private INativeReports CreateReportsOrNeutral()
        {
            INativeReports? native = null;
            CreateReportsNative(ref native);
            return native ?? NeutralReports.Instance;
        }

        partial void CreateReportsNative(ref INativeReports? native);

        /// <summary>Tests: use <paramref name="fake"/> as the reports seam, with a scheduler that controls the deadlines.</summary>
        internal FacadeRuntime UseReports(INativeReports fake, IDeadlineScheduler? scheduler = null)
        {
            _reports = fake;
            _reportScheduler = scheduler;
            _reportService = null;
            return this;
        }
    }
}
