using System.Text.Json;

namespace DSTVER.Infrastructure.Settings
{
    public static class WorkspaceLayoutSerializer
    {
        public static string Serialize(WorkspaceLayoutState state)
        {
            return JsonSerializer.Serialize(state);
        }

        public static WorkspaceLayoutState DeserializeOrDefault(string? serialized)
        {
            if (string.IsNullOrWhiteSpace(serialized))
            {
                return new WorkspaceLayoutState();
            }

            try
            {
                return JsonSerializer.Deserialize<WorkspaceLayoutState>(serialized) ?? new WorkspaceLayoutState();
            }
            catch
            {
                return new WorkspaceLayoutState();
            }
        }
    }
}
