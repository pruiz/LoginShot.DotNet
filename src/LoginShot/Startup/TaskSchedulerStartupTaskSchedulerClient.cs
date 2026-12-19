using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Win32.TaskScheduler;

namespace LoginShot.Startup;

internal sealed class TaskSchedulerStartupTaskSchedulerClient : IStartupTaskSchedulerClient
{
	public bool TaskExists(string taskName)
	{
		using var taskService = new TaskService();
		using var task = taskService.GetTask(taskName);
		return task is not null;
	}

	public bool IsTaskEnabled(string taskName)
	{
		using var taskService = new TaskService();
		using var task = taskService.GetTask(taskName);
		return task?.Enabled == true;
	}

	public bool HasUnlimitedExecutionTime(string taskName)
	{
		using var taskService = new TaskService();
		using var task = taskService.GetTask(taskName);
		if (task is null)
		{
			return false;
		}

		return HasUnlimitedExecutionTimeLimit(task.Xml);
	}

	public void RegisterLogonTask(string taskName, string executablePath, string arguments, string description)
	{
		try
		{
			using var taskService = new TaskService();
			var taskDefinition = taskService.NewTask();
			ConfigureLogonTaskDefinition(taskDefinition, executablePath, arguments, description);

			taskService.RootFolder.RegisterTaskDefinition(
				taskName,
				taskDefinition,
				TaskCreation.CreateOrUpdate,
				userId: null,
				password: null,
				logonType: TaskLogonType.InteractiveToken);
		}
		catch (UnauthorizedAccessException exception)
		{
			throw CreateAccessDeniedException("register", taskName, exception);
		}
		catch (COMException exception) when (IsAccessDenied(exception))
		{
			throw CreateAccessDeniedException("register", taskName, exception);
		}
	}

	public void SetUnlimitedExecutionTime(string taskName)
	{
		try
		{
			using var taskService = new TaskService();
			using var task = taskService.GetTask(taskName);
			if (task is null)
			{
				return;
			}

			var definition = task.Definition;
			definition.Settings.ExecutionTimeLimit = TimeSpan.Zero;
			task.RegisterChanges();
		}
		catch (UnauthorizedAccessException exception)
		{
			throw CreateAccessDeniedException("update", taskName, exception);
		}
		catch (COMException exception) when (IsAccessDenied(exception))
		{
			throw CreateAccessDeniedException("update", taskName, exception);
		}
	}

	public void DeleteTask(string taskName)
	{
		try
		{
			using var taskService = new TaskService();
			using var task = taskService.GetTask(taskName);
			if (task is null)
			{
				return;
			}

			taskService.RootFolder.DeleteTask(taskName, false);
		}
		catch (UnauthorizedAccessException exception)
		{
			throw CreateAccessDeniedException("delete", taskName, exception);
		}
		catch (COMException exception) when (IsAccessDenied(exception))
		{
			throw CreateAccessDeniedException("delete", taskName, exception);
		}
	}

	internal static void ConfigureLogonTaskDefinition(
		TaskDefinition taskDefinition,
		string executablePath,
		string arguments,
		string description)
	{
		taskDefinition.RegistrationInfo.Description = description;
		taskDefinition.Principal.RunLevel = TaskRunLevel.LUA;
		taskDefinition.Principal.LogonType = TaskLogonType.InteractiveToken;
		taskDefinition.Settings.MultipleInstances = TaskInstancesPolicy.IgnoreNew;
		taskDefinition.Settings.StartWhenAvailable = true;
		taskDefinition.Settings.DisallowStartIfOnBatteries = false;
		taskDefinition.Settings.StopIfGoingOnBatteries = false;
		taskDefinition.Settings.ExecutionTimeLimit = TimeSpan.Zero;

		var currentUser = WindowsIdentity.GetCurrent().Name;
		taskDefinition.Triggers.Add(new LogonTrigger
		{
			Enabled = true,
			UserId = currentUser
		});

		taskDefinition.Actions.Add(new ExecAction(executablePath, arguments, Path.GetDirectoryName(executablePath)));
	}

	internal static bool HasUnlimitedExecutionTimeLimit(string taskXml)
	{
		if (string.IsNullOrWhiteSpace(taskXml))
		{
			return false;
		}

		try
		{
			var document = XDocument.Parse(taskXml);
			var settings = document.Root?
				.Elements()
				.FirstOrDefault(element => element.Name.LocalName == "Settings");
			var executionTimeLimit = settings?
				.Elements()
				.FirstOrDefault(element => element.Name.LocalName == "ExecutionTimeLimit");
			if (executionTimeLimit is null)
			{
				return false;
			}

			return XmlConvert.ToTimeSpan(executionTimeLimit.Value.Trim()) == TimeSpan.Zero;
		}
		catch (Exception exception) when (exception is XmlException or FormatException or OverflowException)
		{
			return false;
		}
	}

	private static bool IsAccessDenied(COMException exception)
	{
		const int E_ACCESS_DENIED = unchecked((int)0x80070005);
		return exception.HResult == E_ACCESS_DENIED;
	}

	private static InvalidOperationException CreateAccessDeniedException(string operation, string taskName, Exception innerException)
	{
		return new InvalidOperationException(
			$"Failed to {operation} startup task '{taskName}': Access denied. " +
			"Per-user startup tasks should not require elevation, but local policy may block task registration.",
			innerException);
	}
}
