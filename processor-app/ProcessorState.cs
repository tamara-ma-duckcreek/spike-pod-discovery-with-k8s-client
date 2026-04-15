namespace ProcessorApp;

public enum ProcessorStatus { Running, Stopped }

public class ProcessorState
{
    // int backing field for spec-compliant atomic access
    private int _status = (int)ProcessorStatus.Running;

    public ProcessorStatus Status => (ProcessorStatus)Volatile.Read(ref _status);

    public void Stop() => Interlocked.Exchange(ref _status, (int)ProcessorStatus.Stopped);

    public void Start() => Interlocked.Exchange(ref _status, (int)ProcessorStatus.Running);
}

public class MigrationBackgroundService : BackgroundService
{
    private readonly ProcessorState _state;
    private readonly ILogger<MigrationBackgroundService> _logger;
    private readonly string _podName;

    public MigrationBackgroundService(ProcessorState state, ILogger<MigrationBackgroundService> logger)
    {
        _state = state;
        _logger = logger;
        _podName = Environment.GetEnvironmentVariable("HOSTNAME") ?? "unknown";
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (_state.Status == ProcessorStatus.Running)
                _logger.LogInformation("[{PodName}] processing...", _podName);

            try
            {
                await Task.Delay(2000, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
