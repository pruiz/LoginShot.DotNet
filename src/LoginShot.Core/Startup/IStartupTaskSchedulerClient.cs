namespace LoginShot.Startup;

public interface IStartupTaskSchedulerClient
{
	bool TaskExists(string taskName);
	bool IsTaskEnabled(string taskName);
	bool HasUnlimitedExecutionTime(string taskName);
	void RegisterLogonTask(string taskName, string executablePath, string arguments, string description);
	void SetUnlimitedExecutionTime(string taskName);
	void DeleteTask(string taskName);
}
