using LoginShot.Startup;
using Microsoft.Win32.TaskScheduler;

namespace LoginShot.Tests;

public class TaskSchedulerStartupTaskSchedulerClientTests
{
	[Test]
	public void ConfigureLogonTaskDefinition_SetsUnlimitedExecutionTimeLimit()
	{
		using var taskService = new TaskService();
		using var taskDefinition = taskService.NewTask();

		TaskSchedulerStartupTaskSchedulerClient.ConfigureLogonTaskDefinition(
			taskDefinition,
			"C:\\Tools\\LoginShot\\LoginShot.exe",
			"--startup-trigger=logon",
			"LoginShot start after login");

		Assert.Multiple(() =>
		{
			Assert.That(taskDefinition.RegistrationInfo.Description, Is.EqualTo("LoginShot start after login"));
			Assert.That(taskDefinition.Settings.ExecutionTimeLimit, Is.EqualTo(TimeSpan.Zero));
			Assert.That(taskDefinition.Settings.StartWhenAvailable, Is.True);
			Assert.That(taskDefinition.Settings.DisallowStartIfOnBatteries, Is.False);
			Assert.That(taskDefinition.Settings.StopIfGoingOnBatteries, Is.False);
			Assert.That(taskDefinition.Triggers, Has.Count.EqualTo(1));
			Assert.That(taskDefinition.Triggers[0], Is.InstanceOf<LogonTrigger>());
			Assert.That(taskDefinition.Actions, Has.Count.EqualTo(1));
		});
	}

	[Test]
	public void HasUnlimitedExecutionTimeLimit_WhenElementIsPt0s_ReturnsTrue()
	{
		var taskXml = """
			<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
				<Settings>
					<ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
				</Settings>
			</Task>
			""";

		var result = TaskSchedulerStartupTaskSchedulerClient.HasUnlimitedExecutionTimeLimit(taskXml);

		Assert.That(result, Is.True);
	}

	[Test]
	public void HasUnlimitedExecutionTimeLimit_WhenElementIsPt72h_ReturnsFalse()
	{
		var taskXml = """
			<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
				<Settings>
					<ExecutionTimeLimit>PT72H</ExecutionTimeLimit>
				</Settings>
			</Task>
			""";

		var result = TaskSchedulerStartupTaskSchedulerClient.HasUnlimitedExecutionTimeLimit(taskXml);

		Assert.That(result, Is.False);
	}

	[Test]
	public void SetUnlimitedExecutionTime_WhenTaskExists_UpdatesLimitAndPreservesSettings()
	{
		var taskName = $"LoginShot.Tests.{Guid.NewGuid():N}";
		using var taskService = new TaskService();
		var registered = false;
		try
		{
			using var definition = taskService.NewTask();
			definition.RegistrationInfo.Description = "LoginShot test task";
			definition.Settings.Enabled = false;
			definition.Settings.ExecutionTimeLimit = TimeSpan.FromHours(72);
			definition.Settings.DisallowStartIfOnBatteries = true;
			definition.Settings.StartWhenAvailable = true;
			definition.Actions.Add(new ExecAction("cmd.exe", "/c exit 0"));

			taskService.RootFolder.RegisterTaskDefinition(
				taskName,
				definition,
				TaskCreation.Create,
				userId: null,
				password: null,
				logonType: TaskLogonType.InteractiveToken);
			registered = true;

			var client = new TaskSchedulerStartupTaskSchedulerClient();
			client.SetUnlimitedExecutionTime(taskName);

			using var reloadedTask = taskService.GetTask(taskName);
			Assert.That(reloadedTask, Is.Not.Null);
			Assert.Multiple(() =>
			{
				Assert.That(reloadedTask!.Definition.Settings.ExecutionTimeLimit, Is.EqualTo(TimeSpan.Zero));
				Assert.That(reloadedTask.Enabled, Is.False);
				Assert.That(reloadedTask.Definition.Settings.DisallowStartIfOnBatteries, Is.True);
				Assert.That(reloadedTask.Definition.Settings.StartWhenAvailable, Is.True);
				Assert.That(reloadedTask.Definition.RegistrationInfo.Description, Is.EqualTo("LoginShot test task"));
			});
			Assert.That(client.HasUnlimitedExecutionTime(taskName), Is.True);
		}
		finally
		{
			if (registered)
			{
				taskService.RootFolder.DeleteTask(taskName, false);
			}
		}
	}

	[Test]
	public void HasUnlimitedExecutionTimeLimit_WhenElementMissing_ReturnsFalse()
	{
		var taskXml = """
			<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
				<Settings>
					<StartWhenAvailable>true</StartWhenAvailable>
				</Settings>
			</Task>
			""";

		var result = TaskSchedulerStartupTaskSchedulerClient.HasUnlimitedExecutionTimeLimit(taskXml);

		Assert.That(result, Is.False);
	}
}
